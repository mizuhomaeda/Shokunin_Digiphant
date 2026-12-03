"""P3's prop camera: tell Unity which prop P3 is holding up.

Runs next to bridge.py, as its own program, so nobody's tracking changes when
the prop model does. Reads the webcam, classifies each frame with the trained
props_classifier.tflite, and sends the steady label to Unity on port 5060,
where ShokuninPropInput picks it up.

Run with the tracking venv, from the project root:
    DigiPhantStarter/Tracking/.venv/bin/python TeamTracking/PropTraining/props.py

To use a newly trained model, replace props_classifier.tflite and restart
this program. Nothing in Unity has to change.
"""

import argparse
import json
import select
import socket
import time
from pathlib import Path

import cv2
import mediapipe as mp
import numpy as np
from mediapipe.tasks import python
from mediapipe.tasks.python import vision

# Must match ShokuninGame.Prop. Anything else the model says is ignored.
CLASSES = {'none', 'knife', 'wasabi', 'tuna', 'tray', 'chair'}

# Unity treats one second of silence as props.py being closed, so keep well
# inside that even when the label has not changed.
SEND_EVERY = 0.1


def right_zone(frame):
    # Unity mirrors the preview. P3's right zone is the left third in camera
    # coordinates, minus the same divider margin used by the body bridge.
    return frame[:, :max(1, int(frame.shape[1] * (1 / 3 - .03)))]


def receive_frame(receiver):
    ready, _, _ = select.select([receiver], [], [], .25)
    if not ready:
        return None
    latest = None
    for _ in range(16):
        try:
            latest, _ = receiver.recvfrom(65507)
        except BlockingIOError:
            break
    return cv2.imdecode(np.frombuffer(latest, dtype=np.uint8), cv2.IMREAD_COLOR) if latest else None


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('--model', type=Path, default=Path(__file__).parent / 'props_classifier.tflite')
    parser.add_argument('--camera', type=int, default=0, help='same index you pass to bridge.py')
    # bridge.py already uses 5055 to 5057.
    parser.add_argument('--port', type=int, default=5060)
    parser.add_argument('--threshold', type=float, default=0.6,
                        help='guesses below this confidence count as none')
    parser.add_argument('--frames', type=int, default=6,
                        help='how many frames in a row a label must win before the game is told; '
                             'without this the elephant would twitch whenever the model hesitates')
    parser.add_argument('--no-preview', action='store_true', help='do not open the camera window')
    parser.add_argument('--right-zone', action='store_true', help="classify only P3's zone in the mirrored frame")
    parser.add_argument('--frame-port', type=int, help='read JPEG frames from bridge.py instead of opening the webcam')
    args = parser.parse_args()

    if not args.model.exists():
        raise SystemExit(f'No model at {args.model}. Train one and pack it first; see README.md.')

    options = vision.ImageClassifierOptions(
        base_options=python.BaseOptions(model_asset_path=str(args.model)),
        running_mode=vision.RunningMode.VIDEO,
        max_results=1)

    camera = None
    receiver = None
    if args.frame_port is not None:
        receiver = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        receiver.bind(('127.0.0.1', args.frame_port))
        receiver.setblocking(False)
    else:
        camera = cv2.VideoCapture(args.camera)
        if not camera.isOpened():
            raise SystemExit('Camera could not open. Check camera permission for this app, or try --camera 1.')

    sender = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    steady, steady_score = 'none', 0.0
    candidate, streak = 'none', 0
    start = time.monotonic()
    last_ms = -1
    last_sent = 0.0

    print(f'Sending props to Unity on port {args.port}. Press Q in the window, or Ctrl+C here, to stop.')
    with vision.ImageClassifier.create_from_options(options) as classifier:
        try:
            while True:
                if receiver is not None:
                    frame = receive_frame(receiver)
                    if frame is None:
                        continue
                else:
                    ok, frame = camera.read()
                    if not ok:
                        raise SystemExit('Camera stopped sending frames.')

                # VIDEO mode rejects a timestamp that does not increase.
                ms = max(int((time.monotonic() - start) * 1000), last_ms + 1)
                last_ms = ms
                prop_frame = right_zone(frame) if args.right_zone else frame
                rgb = cv2.cvtColor(prop_frame, cv2.COLOR_BGR2RGB)
                result = classifier.classify_for_video(mp.Image(image_format=mp.ImageFormat.SRGB, data=rgb), ms)
                top = result.classifications[0].categories[0] if result.classifications[0].categories else None

                guess = top.category_name if top and top.score >= args.threshold and top.category_name in CLASSES else 'none'
                if guess == candidate:
                    streak += 1
                else:
                    candidate, streak = guess, 1
                if streak >= args.frames:
                    if candidate != steady:
                        print(f'{time.strftime("%H:%M:%S")}  P3 is holding: {candidate}')
                    steady = candidate
                    steady_score = top.score if top and top.category_name == candidate else 0.0

                now = time.monotonic()
                if now - last_sent >= SEND_EVERY:
                    packet = {'version': 1, 'prop': steady, 'score': round(steady_score, 3)}
                    sender.sendto(json.dumps(packet).encode(), ('127.0.0.1', args.port))
                    last_sent = now

                if not args.no_preview:
                    preview = cv2.flip(frame, 1)
                    cv2.rectangle(preview, (0, 0), (preview.shape[1], 76), (0, 0, 0), -1)
                    cv2.putText(preview, f'P3 HOLDING: {steady.upper()}', (16, 32),
                                cv2.FONT_HERSHEY_SIMPLEX, 1.0, (0, 255, 0), 2)
                    if top:
                        cv2.putText(preview, f'model: {top.category_name} {top.score:.2f}', (16, 64),
                                    cv2.FONT_HERSHEY_SIMPLEX, 0.7, (255, 255, 255), 2)
                    cv2.imshow('P3 props (mirrored)', preview)
                    if cv2.waitKey(1) & 0xFF in (ord('q'), 27):
                        break
        except KeyboardInterrupt:
            pass
        finally:
            if camera is not None:
                camera.release()
            if receiver is not None:
                receiver.close()
            sender.close()
            cv2.destroyAllWindows()


if __name__ == '__main__':
    main()
