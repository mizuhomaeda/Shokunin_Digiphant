"""DigiPhant camera -> local Unity UDP bridge. Run with --help for setup options."""
import argparse
import errno
import itertools
import json
import math
from pathlib import Path
import socket
import time

FEATURES = ('LeftHandHeight', 'RightHandHeight', 'LeftFootLift', 'RightFootLift', 'Lean', 'ArmSpread',
            'HandDrive', 'HandShake')
MODEL_URL = 'https://storage.googleapis.com/mediapipe-models/pose_landmarker/pose_landmarker_full/float16/latest/pose_landmarker_full.task'
HAND_MODEL_URL = 'https://storage.googleapis.com/mediapipe-models/hand_landmarker/hand_landmarker/float16/latest/hand_landmarker.task'

# Hand landmark indices used for the open/closed measurement.
HAND_WRIST = 0
HAND_MIDDLE_BASE = 9
HAND_FINGERTIPS = (8, 12, 16, 20)
# Fingertip-to-wrist distance divided by palm length: about 1.2 for a fist,
# about 2.2 for a flat open hand. These bounds map that ratio onto 0..1.
FIST_RATIO = 1.2
OPEN_RATIO = 1.7
# Maximum image-space distance between a detected hand's wrist and a pose wrist
# for the two to be treated as the same hand.
HAND_MATCH_DISTANCE = .18
# One open hand walks; shaking that hand runs. Seconds of hand movement kept for
# the shake measurement, and the total travel (in palm lengths) that counts as a
# full shake.
WAVE_WINDOW = .5
WAVE_FULL = 1.5
# Seconds for a held shake reading to fade, so strokes do not leave gaps.
SHAKE_HOLD = .7
# Drive level for a steady open hand. Unity's run threshold sits above it, so a
# steady hand walks and a shaken hand reaches a run.
WALK_LEVEL = .6
# Seconds of "usable body but nobody matched" before performers are reassigned.
RECOVER_AFTER = 1.5


def extract_features(landmarks, upper_body_only=False):
    """Body-relative image measurements; Unity subtracts the calibrated neutral pose."""
    def xy(i):
        p = landmarks[i]
        return p.x, p.y
    def quality(indices):
        return min(min(landmarks[i].visibility, landmarks[i].presence) for i in indices)
    if upper_body_only:
        ls, rs = xy(11), xy(12)
        shoulder = ((ls[0] + rs[0]) / 2, (ls[1] + rs[1]) / 2)
        scale = max(math.dist(ls, rs), .03)
        left = (shoulder[1] - xy(15)[1]) / scale
        right = (shoulder[1] - xy(16)[1]) / scale
        # Shoulder tilt replaces hip-relative lean; leg channels use hand heights.
        raw = [left, right, left, right, (ls[1] - rs[1]) / scale,
               abs(xy(15)[0] - xy(16)[0]) / (2 * scale)]
        groups = [[11, 12, 15], [11, 12, 16], [11, 12, 15],
                  [11, 12, 16], [11, 12], [11, 12, 15, 16]]
        return shoulder, [max(-3, min(3, v)) for v in raw], [quality(g) for g in groups]
    ls, rs, lh, rh = (xy(i) for i in (11, 12, 23, 24))
    shoulder = ((ls[0] + rs[0]) / 2, (ls[1] + rs[1]) / 2)
    hip = ((lh[0] + rh[0]) / 2, (lh[1] + rh[1]) / 2)
    scale = max(math.dist(shoulder, hip), .03)
    base = [11, 12, 23, 24]
    groups = [base + [15], base + [16], base + [27], base + [28], base, base + [15, 16]]
    raw = [(shoulder[1] - xy(15)[1]) / scale,
           (shoulder[1] - xy(16)[1]) / scale,
           (hip[1] - xy(27)[1]) / scale,
           (hip[1] - xy(28)[1]) / scale,
           (shoulder[0] - hip[0]) / scale,
           abs(xy(15)[0] - xy(16)[0]) / (2 * scale)]
    return hip, [max(-3, min(3, v)) for v in raw], [quality(g) for g in groups]


def hand_openness(hand):
    """Return 0 for a closed fist and 1 for a flat open hand.

    Normalising by palm length keeps the measurement usable at different
    distances from the camera.
    """
    wrist = (hand[HAND_WRIST].x, hand[HAND_WRIST].y)
    palm = math.dist(wrist, (hand[HAND_MIDDLE_BASE].x, hand[HAND_MIDDLE_BASE].y))
    if palm < 1e-6:
        return 0.0
    reach = sum(math.dist(wrist, (hand[t].x, hand[t].y)) for t in HAND_FINGERTIPS) / len(HAND_FINGERTIPS)
    ratio = reach / palm
    return max(0.0, min(1.0, (ratio - FIST_RATIO) / (OPEN_RATIO - FIST_RATIO)))


def palm_length(hand):
    """Wrist to middle-finger base: the scale everything else is measured against."""
    return math.dist((hand[HAND_WRIST].x, hand[HAND_WRIST].y),
                     (hand[HAND_MIDDLE_BASE].x, hand[HAND_MIDDLE_BASE].y))


def open_palm(hand):
    # A clipped fingertip can still have a guessed landmark outside the image.
    if len(hand) != 21 or any(not (.005 < p.x < .995 and .005 < p.y < .995) for p in hand):
        return False
    points = [(p.x, p.y, p.z) for p in hand]
    palm = math.dist(points[0], points[9])
    if palm < 1e-6:
        return False

    for base in (1, 5, 9, 13, 17):
        joints = points[base:base + 4]
        length = sum(math.dist(a, b) for a, b in zip(joints, joints[1:]))
        if length < 1e-6 or math.dist(joints[0], joints[-1]) < .74 * length:
            return False
        if base != 1 and math.dist(points[0], joints[-1]) < 1.15 * palm:
            return False
    return math.dist(points[4], points[5]) > .24 * palm


def face_visible(pose):
    # The nose and both eyes are enough to locate a face. Mouth corners can
    # flicker when a raised hand passes near the chin during neutral.
    return all(min(pose[i].visibility, pose[i].presence) >= .5 and
               0 < pose[i].x < 1 and 0 < pose[i].y < 1
               for i in (0, 2, 5))


def split_zone_center(pose):
    shoulders = (pose[11], pose[12])
    if all(min(p.visibility, p.presence) >= .5 and 0 < p.x < 1 and 0 < p.y < 1 for p in shoulders):
        left, right = shoulders
        return (left.x + right.x) / 2, (left.y + right.y) / 2
    if face_visible(pose):
        return pose[0].x, pose[0].y
    return None


def both_wrists_raised(pose, hands):
    for side in (0, 1):
        hand = next((frame for frame in hands if frame['side'] == side), None)
        wrist = pose[15 + side]
        if hand is not None:
            wrist_x, wrist_y = hand['image'][:2]
        elif min(wrist.visibility, wrist.presence) >= .5:
            wrist_x, wrist_y = wrist.x, wrist.y
        else:
            return False
        if not (0 < wrist_x < 1 and 0 < wrist_y <= pose[11 + side].y + .04):
            return False
    return True


def hand_frame(hand, world_hand, wrist, is_open):
    """Build a compact landmark and gesture payload for one anatomical hand."""
    image = [(point.x, point.y, point.z) for point in hand]
    world = [(point.x, point.y, point.z) for point in world_hand]
    if len(image) != 21 or not all(math.isfinite(v) for point in image for v in point):
        return None
    if len(world) != 21 or not all(math.isfinite(v) for point in world for v in point):
        world = []
    geometry = world or image
    palm = math.dist(geometry[0], geometry[9])
    fist = pinch = False
    if palm > 1e-6:
        reaches = [math.dist(geometry[0], geometry[i]) / palm for i in HAND_FINGERTIPS]
        fist = not is_open and sum(reach < 1.22 for reach in reaches) >= 3 and max(reaches) < 1.50
        pinch = not fist and math.dist(geometry[4], geometry[8]) < .27 * palm

    return {
        'side': 0 if wrist == 15 else 1,
        'image': [round(v, 5) for point in image for v in point],
        'world': [round(v, 5) for point in world for v in point],
        'openPalm': is_open,
        'closedFist': fist,
        'pinching': pinch,
    }


class PalmSwipes:
    """Track each visible palm separately and publish short-lived swipe events."""

    OPEN_SAMPLE_WINDOW = .42
    SWIPE_DISTANCE = .14
    SETTLE_DISTANCE = .06
    SETTLE_TIME = .22

    def __init__(self):
        self.samples = {}
        self.settling = {}
        self.events = {}
        self.preview_hands = {}

    def reset(self):
        self.samples.clear()
        self.settling.clear()
        self.events.clear()
        self.preview_hands.clear()

    def update(self, poses, assignments, hands, moment, world_hands=()):
        candidates = []
        for slot, index in assignments.items():
            pose = poses[index]
            for wrist in (15, 16):
                point = pose[wrist]
                for hand_index, hand in enumerate(hands):
                    distance = math.hypot(point.x - hand[0].x, point.y - hand[0].y)
                    if distance < HAND_MATCH_DISTANCE:
                        penalty = .12 if min(point.visibility, point.presence) < .5 else 0
                        candidates.append((distance + penalty, slot, wrist, hand_index))
                    elif min(point.visibility, point.presence) < .5:
                        # A close-up hand can be clear to the hand model even
                        # when the pose model cannot place its wrist.
                        body = split_zone_center(pose)
                        centre = body[0] if body is not None else shoulder_centre_x(pose)
                        offset = hand[0].x - centre
                        if abs(offset) < .35 and (offset >= 0) == (wrist == 15):
                            candidates.append((.35 + abs(offset), slot, wrist, hand_index))

        # A matching hand can roll edge-on or briefly drop out of detection.
        # Only a recognized open palm refreshes the time limit.
        current = {}
        self.settling = {key: sample for key, sample in self.settling.items() if key[0] in assignments}
        for key, samples in self.samples.items():
            if key[0] in assignments:
                recent = [sample for sample in samples if moment - sample[0] <= self.OPEN_SAMPLE_WINDOW]
                if recent:
                    current[key] = recent
        self.preview_hands.clear()
        used_hands = set()
        matched_wrists = set()
        counts = dict.fromkeys(assignments, 0)
        frames = {slot: [] for slot in assignments}
        for _, slot, wrist, hand_index in sorted(candidates):
            key = (slot, wrist)
            if key in matched_wrists or hand_index in used_hands:
                continue
            matched_wrists.add(key)
            used_hands.add(hand_index)
            hand = hands[hand_index]
            is_open = open_palm(hand)
            world_hand = world_hands[hand_index] if hand_index < len(world_hands) else ()
            frame = hand_frame(hand, world_hand, wrist, is_open)
            if frame is None:
                continue
            frames[slot].append(frame)
            self.preview_hands[hand_index] = (slot, frame)
            counts[slot] += int(is_open)
            history = current.get(key, [])
            if not is_open and not history and key not in self.settling:
                continue

            pose = poses[assignments[slot]]
            width = max(math.hypot(pose[11].x - pose[12].x, pose[11].y - pose[12].y), .03)
            centre = shoulder_centre_x(pose)
            # The preview is unmirrored. Map motion to the performer's own left and right.
            wrist_x = (centre - hand[0].x) / width
            palm_x = (centre - sum(hand[i].x for i in (0, 5, 9, 13, 17)) / 5) / width
            fingertips = tuple((centre - hand[i].x) / width for i in (4, 8, 12, 16, 20))
            sample = (moment, wrist_x, palm_x, fingertips)
            settled_from = self.settling.get(key)
            if settled_from is not None:
                travel = max(abs(wrist_x - settled_from[1]), abs(palm_x - settled_from[2]),
                             *(abs(a - b) for a, b in zip(fingertips, settled_from[3])))
                if travel >= self.SETTLE_DISTANCE:
                    self.settling[key] = sample
                    continue
                if moment - settled_from[0] < self.SETTLE_TIME:
                    continue
                del self.settling[key]

            side = self.swipe_direction(history[0], sample, is_open) if history else 0
            previous_event = self.events.get(slot)
            if side and (previous_event is None or moment - previous_event[0] >= .4):
                self.events[slot] = (moment, round(moment * 1000), side, wrist)
                current.pop(key, None)
                self.settling[key] = sample
                continue
            if is_open:
                current[key] = history + [sample]

        self.samples = current
        return {slot: self.packet_fields(slot, count, poses[assignments[slot]], frames[slot], moment)
                for slot, count in counts.items()}

    def swipe_direction(self, start, end, is_open):
        wrist_delta = end[1] - start[1]
        palm_delta = end[2] - start[2]
        for side in (1, -1):
            # Both must translate together so a stationary wrist roll does
            # not count as a swipe even if it shifts the projected fingertips.
            if min(side * wrist_delta, side * palm_delta) >= self.SWIPE_DISTANCE:
                return side
            if is_open and sum(side * (b - a) >= self.SWIPE_DISTANCE for a, b in zip(start[3], end[3])) >= 4:
                return side
        return 0

    def packet_fields(self, slot, count, pose, hands, moment):
        fields = {'openPalmCount': count, 'faceVisible': face_visible(pose), 'hands': hands,
                  'bothWristsRaised': both_wrists_raised(pose, hands)}
        event = self.events.get(slot)
        if event and moment - event[0] <= .22:
            fields.update(palmSwipeId=event[1], palmSwipeDirection=event[2])
            for hand in hands:
                if hand['side'] == (0 if event[3] == 15 else 1):
                    hand.update(swipeId=event[1], swipeDirection=event[2])
        return fields


def detect_hands(hand_result):
    """Collect (wrist position, openness, score, palm length) for every detected hand."""
    hands = []
    if hand_result is None:
        return hands
    for index, hand in enumerate(hand_result.hand_landmarks):
        score = 1.0
        if index < len(hand_result.handedness) and hand_result.handedness[index]:
            score = hand_result.handedness[index][0].score
        hands.append(((hand[HAND_WRIST].x, hand[HAND_WRIST].y), hand_openness(hand), score,
                      palm_length(hand)))
    return hands


def nearest_hand(hands, target):
    """Match the hand whose wrist is closest to a pose wrist, if close enough."""
    best = None
    best_distance = HAND_MATCH_DISTANCE
    for hand in hands:
        distance = math.dist(hand[0], target)
        if distance < best_distance:
            best = hand
            best_distance = distance
    return best


def shoulder_centre_x(landmarks):
    """Horizontal centre between the shoulders, which stay reliable while seated."""
    return (landmarks[11].x + landmarks[12].x) / 2


def assign_hands(hands, bodies):
    """Give every body the one hand it is driving with.

    Each detected hand goes to the body whose shoulder centre is horizontally
    closest, and each body keeps the most open of the hands it received. Matching
    on shoulders rather than on pose wrists matters: a seated performer's wrists
    are often outside the frame, where the pose model still reports a guessed
    position with near-zero confidence, and matching against that guess would
    reject a hand the hand model can see perfectly well.
    """
    chosen = [None] * len(bodies)
    if not bodies:
        return chosen
    centres = [shoulder_centre_x(landmarks) for landmarks in bodies]
    for hand in hands:
        index = min(range(len(centres)), key=lambda i: abs(hand[0][0] - centres[i]))
        if chosen[index] is None or hand[1] > chosen[index][1]:
            chosen[index] = hand
    return chosen


def hand_drive(histories, slot, hand, moment):
    """Turn one hand into (drive, shake, score).

    A closed hand gives 0, a steady open hand gives WALK_LEVEL, and shaking that
    open hand raises the drive towards 1 so Unity's run threshold is crossed.

    The shake reading is held and allowed to decay rather than used raw: a shake is
    made of strokes, and the raw measurement dips to nothing between them, which
    Unity's input smoothing then flattens into a walk.
    """
    if hand is None:
        histories.pop(slot, None)
        return 0.0, 0.0, 0.0
    wrist, openness, score, palm = hand
    state = histories.setdefault(slot, {"points": [], "level": 0.0, "moment": moment})
    points = state["points"]
    points.append((moment, wrist))
    while len(points) > 1 and moment - points[0][0] > WAVE_WINDOW:
        points.pop(0)
    travel = sum(math.dist(points[i - 1][1], points[i][1]) for i in range(1, len(points)))
    shake = min(1.0, travel / max(palm, 1e-6) / WAVE_FULL)
    decay = math.exp(-max(0.0, moment - state["moment"]) / SHAKE_HOLD)
    level = max(shake, state["level"] * decay)
    state["level"] = level
    state["moment"] = moment
    drive = openness * (WALK_LEVEL + (1 - WALK_LEVEL) * level)
    return drive, level, score


class PerformerTracker:
    """Small-group nearest-position assignment with ambiguity rejection.

    This is not biometric identity. Crossings/long occlusions may need manual reset.
    """
    def __init__(self, count, max_distance=.20, split_roles=False):
        if count not in (1, 2, 3, 4):
            raise ValueError("Choose 1, 2, 3, or 4 people")
        self.count = count
        self.max_distance = max_distance
        self.split_roles = split_roles and count in (2, 3)
        self.positions = None

    def reset(self):
        self.positions = None

    def assign(self, centers):
        if self.split_roles:
            # Assign by the mirrored preview, leaving a buffer at each divider.
            zones = [[] for _ in range(self.count)]
            for index, center in enumerate(centers):
                position = 1 - center[0]
                for zone, matches in enumerate(zones):
                    left = zone / self.count + (.03 if zone else 0)
                    right = (zone + 1) / self.count - (.03 if zone + 1 < self.count else 0)
                    if left < position < right:
                        matches.append(index)
                        break
            return {zone + 1: matches[0] for zone, matches in enumerate(zones) if len(matches) == 1}

        if self.positions is None:
            if len(centers) < self.count:
                return {}
            order = sorted(range(len(centers)), key=lambda i: centers[i][0])[:self.count]
            self.positions = [centers[i] for i in order]
            return {slot + 1: index for slot, index in enumerate(order)}
        candidates = []
        for assignment in itertools.product(range(-1, len(centers)), repeat=self.count):
            used = [i for i in assignment if i >= 0]
            if len(set(used)) != len(used):
                continue
            distances = [math.dist(self.positions[s], centers[i]) for s, i in enumerate(assignment) if i >= 0]
            if any(d > self.max_distance for d in distances):
                continue
            candidates.append((-len(used), sum(distances), assignment))
        candidates.sort()
        best = candidates[0]
        # Avoid arbitrary role swaps when two assignments are almost equally plausible.
        if len(candidates) > 1 and candidates[1][0] == best[0] and candidates[1][1] - best[1] < .015:
            return {}
        result = {s + 1: i for s, i in enumerate(best[2]) if i >= 0}
        for slot, index in result.items():
            self.positions[slot - 1] = centers[index]
        return result


def requested_count(data):
    """Validate Unity's local count request without changing tracking on bad input."""
    try:
        value = json.loads(data)
        if isinstance(value, dict) and value.get('version') == 1:
            count = value.get('performerCount')
            if type(count) is int and 1 <= count <= 4:
                return count
    except (ValueError, UnicodeError):
        pass
    return None


def prop_camera_frame(frame, performer_count):
    if performer_count == 3:
        # P3's right-hand zone is on the left of the raw camera frame.
        return frame[:, :max(1, int(frame.shape[1] * (1 / 3 - .03)))]
    return frame


def encode_preview(frame, cv2):
    """Fit one low-latency JPEG into a local UDP datagram, preserving aspect ratio."""
    height, width = frame.shape[:2]
    scale = min(320 / width, 240 / height)
    preview = cv2.resize(frame, (max(1, round(width * scale)), max(1, round(height * scale))))
    # Stay below macOS's commonly configured 9216-byte UDP send limit.
    # JPEG size depends on scene detail, so reduce quality and then dimensions.
    for _ in range(4):
        for quality in (65, 45, 25):
            ok, encoded = cv2.imencode('.jpg', preview, [cv2.IMWRITE_JPEG_QUALITY, quality])
            if ok and len(encoded) <= 8000:
                return encoded.tobytes()
        h, w = preview.shape[:2]
        preview = cv2.resize(preview, (max(1, w // 2), max(1, h // 2)))
    return None


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--people', type=int, choices=(1, 2, 3, 4), default=3)
    parser.add_argument('--no-window', action='store_true', help='Preview is displayed inside Unity instead')
    parser.add_argument('--upper-body-only', action='store_true', help='Use shoulders and hands; feet and hips may be out of frame')
    parser.add_argument('--camera', type=int, default=0)
    parser.add_argument('--port', type=int, default=5055)
    parser.add_argument('--model', type=Path, default=Path(__file__).parent / 'pose_landmarker_full.task')
    parser.add_argument('--hand-model', type=Path, default=Path(__file__).parent / 'hand_landmarker.task')
    parser.add_argument('--no-hands', action='store_true', help='Skip hand detection; open/closed channels stay at zero')
    parser.add_argument('--print-values', action='store_true', help='Print the signals being sent, for diagnosis')
    parser.add_argument('--download-model', action='store_true', help='Download the official model if missing')
    args = parser.parse_args()
    if not 1024 <= args.port <= 65533:
        parser.error('--port must be between 1024 and 65533')
    if not args.model.exists():
        if not args.download_model:
            parser.error('Model missing. Run again with --download-model (internet required).')
        import urllib.request
        args.model.parent.mkdir(parents=True, exist_ok=True)
        temporary = args.model.with_suffix('.download')
        print('Downloading the official MediaPipe pose model...')
        urllib.request.urlretrieve(MODEL_URL, temporary)
        temporary.replace(args.model)
    use_hands = not args.no_hands
    if use_hands and not args.hand_model.exists():
        if not args.download_model:
            print('Hand model missing; running without the open/closed channels. '
                  'Run again with --download-model to fetch it.')
            use_hands = False
        else:
            import urllib.request
            args.hand_model.parent.mkdir(parents=True, exist_ok=True)
            temporary = args.hand_model.with_suffix('.download')
            print('Downloading the official MediaPipe hand model...')
            urllib.request.urlretrieve(HAND_MODEL_URL, temporary)
            temporary.replace(args.hand_model)
    import contextlib
    import cv2
    import mediapipe as mp
    from mediapipe.tasks import python
    from mediapipe.tasks.python import vision

    options = vision.PoseLandmarkerOptions(
        base_options=python.BaseOptions(model_asset_path=str(args.model)),
        running_mode=vision.RunningMode.VIDEO, num_poses=4,
        min_pose_detection_confidence=.5, min_pose_presence_confidence=.5,
        min_tracking_confidence=.5)
    hand_options = vision.HandLandmarkerOptions(
        base_options=python.BaseOptions(model_asset_path=str(args.hand_model)),
        running_mode=vision.RunningMode.VIDEO, num_hands=8,
        min_hand_detection_confidence=.4, min_hand_presence_confidence=.4,
        min_tracking_confidence=.5) if use_hands else None
    tracker = PerformerTracker(args.people, split_roles=True)
    camera = cv2.VideoCapture(args.camera)
    if not camera.isOpened():
        raise SystemExit('Camera could not open. Check permissions or try --camera 1.')
    sender = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    try:
        sender.bind(('127.0.0.1', args.port + 1))
        sender.setblocking(False)
    except OSError:
        camera.release()
        sender.close()
        raise SystemExit('Another camera bridge is already running. Close its preview with Q first.')
    edges = [(11, 12), (11, 23), (12, 24), (23, 24), (11, 13), (13, 15),
             (12, 14), (14, 16), (23, 25), (25, 27), (24, 26), (26, 28),
             (27, 29), (29, 31), (27, 31), (28, 30), (30, 32), (28, 32),
             (0, 7), (0, 8), (7, 11), (8, 12)]
    finger_edges = [(0, base) for base in (1, 5, 9, 13, 17)]
    finger_edges += [(i, i + 1) for base in (1, 5, 9, 13, 17) for i in range(base, base + 3)]
    colors = [(100, 230, 100), (255, 180, 80), (100, 160, 255), (220, 100, 230)]
    previous_timestamp = -1
    last_preview = 0.0
    last_prop_frame = 0.0
    histories = {}
    palm_swipes = PalmSwipes()
    last_print = 0.0
    lost_since = None
    show_solo_p2 = False
    p1_slot = 0
    print('Stand side by side, all visible. IDs start left-to-right in the unmirrored preview.')
    print('R: reset identities (then recalibrate in Unity). Q: quit.')
    try:
        with contextlib.ExitStack() as stack:
            detector = stack.enter_context(vision.PoseLandmarker.create_from_options(options))
            hand_detector = (stack.enter_context(vision.HandLandmarker.create_from_options(hand_options))
                             if hand_options is not None else None)
            while True:
                for _ in range(32):
                    try:
                        data, address = sender.recvfrom(1024)
                    except BlockingIOError:
                        break
                    if address == ('127.0.0.1', args.port):
                        try:
                            command = json.loads(data)
                            if isinstance(command, dict) and command.get('version') == 1:
                                if type(command.get('showSoloP2')) is bool:
                                    show_solo_p2 = command['showSoloP2']
                                if type(command.get('p1Slot')) is int:
                                    p1_slot = command['p1Slot']
                                upper = command.get('upperBodyOnly')
                                if type(upper) is bool and upper != args.upper_body_only:
                                    args.upper_body_only = upper
                                    tracker.reset()
                                    palm_swipes.reset()
                                    print('Movement mode changed. Set neutral pose in Unity.')
                                if command.get('reset') is True:
                                    tracker.reset()
                                    palm_swipes.reset()
                                    show_solo_p2 = False
                                    p1_slot = 0
                        except (ValueError, UnicodeError):
                            pass
                    count = requested_count(data) if address == ('127.0.0.1', args.port) else None
                    if count is not None and count != args.people:
                        args.people = count
                        tracker = PerformerTracker(count, split_roles=True)
                        palm_swipes.reset()
                        print(f'Unity selected {count} people. Reassigning; set neutral pose in Unity.')
                ok, frame = camera.read()
                if not ok:
                    raise RuntimeError('Camera stopped delivering frames.')
                rgb = cv2.cvtColor(frame, cv2.COLOR_BGR2RGB)
                timestamp = max(previous_timestamp + 1, time.monotonic_ns() // 1_000_000)
                previous_timestamp = timestamp
                image = mp.Image(image_format=mp.ImageFormat.SRGB, data=rgb)
                result = detector.detect_for_video(image, timestamp)
                hand_result = hand_detector.detect_for_video(image, timestamp) if hand_detector else None
                hands = detect_hands(hand_result)
                observations = []
                rejected = []
                for landmarks in result.pose_landmarks:
                    center, values, confidence = extract_features(landmarks, args.upper_body_only)
                    if tracker.split_roles:
                        center = split_zone_center(landmarks)
                    elif confidence[4] < .5:
                        center = None
                    if center is None:
                        rejected.append(confidence[4])
                    else:
                        observations.append((center, values, confidence, landmarks, None))
                # Hands go to bodies by shoulder position, so one hand is enough and
                # an out-of-frame wrist cannot block the match.
                chosen_hands = assign_hands(hands, [o[3] for o in observations])
                observations = [o[:4] + (chosen_hands[i],) for i, o in enumerate(observations)]
                assignments = tracker.assign([o[0] for o in observations])
                # The supplied tracker latches a performer's position and refuses to
                # re-match once the body has moved further than its threshold, which
                # leaves a solo performer stuck at "waiting / lost" for good. Recover
                # by reassigning when enough usable bodies are visible but none has
                # been matched for a while.
                if not tracker.split_roles and not assignments and len(observations) >= args.people:
                    if lost_since is None:
                        lost_since = time.monotonic()
                    elif time.monotonic() - lost_since > RECOVER_AFTER:
                        tracker.reset()
                        palm_swipes.reset()
                        lost_since = None
                        print('tracking recovered: performers reassigned. '
                              'Set neutral pose again in Unity.', flush=True)
                else:
                    lost_since = None
                # The shake measurement needs frame history, which only means
                # anything once a body has a stable performer slot.
                for slot, index in assignments.items():
                    drive, shake, score = hand_drive(histories, slot, observations[index][4],
                                                     timestamp / 1000)
                    observations[index][1].extend((drive, shake))
                    observations[index][2].extend((score, score))
                for slot in [s for s in histories if s not in assignments]:
                    histories.pop(slot, None)
                palm_fields = palm_swipes.update([o[3] for o in observations], assignments,
                                                 hand_result.hand_landmarks if hand_result else [],
                                                 timestamp / 1000,
                                                 hand_result.hand_world_landmarks if hand_result else [])
                packet = {'version': 1, 'performerCount': args.people, 'upperBodyOnly': args.upper_body_only, 'people': [dict(slot=slot, values=observations[i][1], confidence=observations[i][2],
                                                      **palm_fields[slot])
                                                 for slot, i in assignments.items()]}
                sender.sendto(json.dumps(packet, allow_nan=False, separators=(',', ':')).encode(),
                              ('127.0.0.1', args.port))
                now = time.monotonic()
                if now - last_prop_frame >= 0.08:
                    # Feed the prop classifier clean frames before drawing landmarks.
                    prop_jpeg = encode_preview(prop_camera_frame(frame, args.people), cv2)
                    if prop_jpeg is not None:
                        try:
                            sender.sendto(prop_jpeg, ('127.0.0.1', args.port + 3))
                        except OSError as error:
                            if error.errno not in (errno.EMSGSIZE, errno.EAGAIN, errno.EWOULDBLOCK, errno.ENOBUFS):
                                raise
                    last_prop_frame = now
                if args.print_values and time.monotonic() - last_print >= .25:
                    last_print = time.monotonic()
                    if packet['people']:
                        person = packet['people'][0]
                        print(f'hands={len(hands)}  ' + '  '.join(
                            f'{name}={value:+.2f}/{quality:.2f}' for name, value, quality
                            in zip(FEATURES, person['values'], person['confidence'])), flush=True)
                    else:
                        detail = (' shoulder quality ' + ', '.join(f'{v:.2f}' for v in rejected) + ' (needs 0.50)'
                                  if rejected else '')
                        print(f'no performer assigned (Unity asks for {args.people} people; '
                              f'{len(result.pose_landmarks)} bodies, {len(observations)} usable, '
                              f'{len(hands)} hands){detail}', flush=True)
                h, w = frame.shape[:2]
                # Draw every detection, even while waiting for the full group or
                # rejecting an ambiguous identity. Only assigned bodies drive Unity.
                slots = {id(observations[i][3]): slot for slot, i in assignments.items()}
                solo_p2 = args.people == 1 and show_solo_p2
                p1_role_slot = 1 if tracker.split_roles else p1_slot if 1 <= p1_slot <= args.people else 0
                purple = (255, 90, 220)
                p2_label_blue = (255, 145, 45)
                p3_green = (80, 240, 85)

                def display_role(slot):
                    if solo_p2:
                        return 2
                    if slot == p1_role_slot:
                        return 1
                    return p1_role_slot if slot == 1 and p1_role_slot else slot

                thickness = max(2, round(max(w / 320, h / 240) * 2))
                radius = max(3, round(thickness * 1.5))
                for landmarks in result.pose_landmarks:
                    slot = slots.get(id(landmarks))
                    role = display_role(slot) if slot is not None else None
                    color = (purple if slot == p1_role_slot else colors[slot - 1]) if slot is not None else (180, 180, 180)
                    if role == 3 and args.people == 3:
                        color = p3_green
                    points = {}
                    for index, landmark in enumerate(landmarks):
                        if (min(landmark.visibility, landmark.presence) >= .5
                                and math.isfinite(landmark.x) and math.isfinite(landmark.y)
                                and 0 <= landmark.x <= 1 and 0 <= landmark.y <= 1):
                            points[index] = (min(w - 1, int(landmark.x * w)),
                                             min(h - 1, int(landmark.y * h)))
                    for a, b in edges:
                        if a in points and b in points:
                            cv2.line(frame, points[a], points[b], (20, 20, 20), thickness + 2, cv2.LINE_AA)
                            cv2.line(frame, points[a], points[b], color, thickness, cv2.LINE_AA)
                    for point in points.values():
                        cv2.circle(frame, point, radius + 1, (20, 20, 20), -1, cv2.LINE_AA)
                        cv2.circle(frame, point, radius, color, -1, cv2.LINE_AA)
                    anchor = points.get(11, next(iter(points.values()), None))
                    if anchor is not None:
                        label = f'P{role}' if role is not None else 'Unassigned'
                        font_scale = max(.6, thickness * .3)
                        cv2.putText(frame, label, anchor, cv2.FONT_HERSHEY_SIMPLEX, font_scale,
                                    (20, 20, 20), thickness + 2, cv2.LINE_AA)
                        cv2.putText(frame, label, anchor, cv2.FONT_HERSHEY_SIMPLEX, font_scale,
                                    p2_label_blue if role == 2 else color, thickness, cv2.LINE_AA)
                for index, hand in enumerate(hand_result.hand_landmarks if hand_result else ()):
                    assigned = palm_swipes.preview_hands.get(index)
                    tracked = assigned[1] if assigned else {}
                    if assigned and assigned[0] == p1_role_slot:
                        color = purple
                    elif open_palm(hand):
                        color = (58, 145, 48)
                    elif tracked.get('pinching'):
                        color = (230, 110, 255)
                    elif assigned:
                        # Match the pose overlay even during frames when the
                        # fist classification flickers or fingers are curling.
                        color = colors[assigned[0] - 1]
                    else:
                        color = (40, 175, 255)
                    points = {i: (min(w - 1, int(p.x * w)), min(h - 1, int(p.y * h)))
                              for i, p in enumerate(hand) if 0 <= p.x <= 1 and 0 <= p.y <= 1}
                    for a, b in finger_edges:
                        if a in points and b in points:
                            cv2.line(frame, points[a], points[b], color, thickness, cv2.LINE_AA)
                    for i in (4, 8, 12, 16, 20):
                        if i in points:
                            cv2.circle(frame, points[i], radius + 1, color, -1, cv2.LINE_AA)
                    if assigned and 0 in points:
                        side = 'L' if tracked['side'] == 0 else 'R'
                        performer = display_role(assigned[0])
                        cv2.putText(frame, f'P{performer} {side}', points[0],
                                    cv2.FONT_HERSHEY_SIMPLEX, .55,
                                    p2_label_blue if performer == 2 else
                                    p3_green if performer == 3 and args.people == 3 else color, 2, cv2.LINE_AA)
                message = f'{len(assignments)}/{args.people} assigned' if args.no_window else f'{len(assignments)}/{args.people} assigned | R: reassign | Q: quit'
                if not tracker.split_roles and tracker.positions is None:
                    message = f'Waiting for {args.people} visible people' if args.no_window else f'Stand side by side: waiting for {args.people} visible people | Q: quit'
                cv2.putText(frame, message, (12, 26), cv2.FONT_HERSHEY_SIMPLEX, .55, (255, 255, 255), 2)
                now = time.monotonic()
                if now - last_preview >= .1:
                    jpeg = encode_preview(frame, cv2)
                    if jpeg is not None:
                        try:
                            sender.sendto(jpeg, ('127.0.0.1', args.port + 2))
                        except OSError as error:
                            # A dropped preview must not stop performer tracking.
                            if error.errno not in (errno.EMSGSIZE, errno.EAGAIN, errno.EWOULDBLOCK, errno.ENOBUFS):
                                raise
                    last_preview = now
                if not args.no_window:
                    cv2.imshow('DigiPhant tracking (unmirrored)', frame)
                key = (cv2.waitKey(1) & 0xff) if not args.no_window else -1
                if key == ord('q'):
                    break
                if key == ord('r'):
                    tracker.reset()
                    palm_swipes.reset()
    finally:
        sender.sendto(b'{"version":1,"people":[]}', ('127.0.0.1', args.port))
        sender.close()
        camera.release()
        cv2.destroyAllWindows()


if __name__ == '__main__':
    main()
