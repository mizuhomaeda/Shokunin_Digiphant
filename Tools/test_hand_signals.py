"""Offline checks for the one-handed drive signal and the eight-signal packet.

Fabricated landmarks only, so no camera is needed.

    DigiPhantStarter/Tracking/.venv/bin/python -m unittest discover -s Tools -p 'test_*.py' -v
"""

import math
import sys
import unittest
from pathlib import Path
from types import SimpleNamespace

sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "DigiPhantStarter" / "Tracking"))

import bridge  # noqa: E402

PALM = 0.05


def point(x, y, visibility=1.0, presence=1.0):
    return SimpleNamespace(x=x, y=y, z=0.0, visibility=visibility, presence=presence)


def make_hand(spread, x=0.5, y=0.5):
    """21 hand landmarks whose fingertips sit `spread` palm lengths from the wrist."""
    hand = [point(x, y) for _ in range(21)]
    hand[bridge.HAND_WRIST] = point(x, y)
    hand[bridge.HAND_MIDDLE_BASE] = point(x, y - PALM)
    for tip in bridge.HAND_FINGERTIPS:
        hand[tip] = point(x, y - PALM * spread)
    return hand


def hand_tuple(openness, x=0.5, y=0.5, score=0.9):
    """The shape detect_hands produces: (wrist, openness, score, palm length)."""
    return ((x, y), openness, score, PALM)


def make_body():
    """Upper-body pose landmarks with both wrists raised above the shoulders."""
    body = [point(0.5, 0.5) for _ in range(33)]
    body[11] = point(0.60, 0.50)   # left shoulder
    body[12] = point(0.40, 0.50)   # right shoulder
    body[15] = point(0.62, 0.30)   # left wrist
    body[16] = point(0.38, 0.30)   # right wrist
    body[23] = point(0.58, 0.80)   # left hip
    body[24] = point(0.42, 0.80)   # right hip
    body[27] = point(0.58, 0.95)   # left ankle
    body[28] = point(0.42, 0.95)   # right ankle
    return body


class HandOpenness(unittest.TestCase):
    def test_fist_is_zero(self):
        self.assertAlmostEqual(bridge.hand_openness(make_hand(bridge.FIST_RATIO)), 0.0, places=5)

    def test_open_hand_is_one(self):
        self.assertAlmostEqual(bridge.hand_openness(make_hand(bridge.OPEN_RATIO)), 1.0, places=5)

    def test_half_open_is_in_between(self):
        middle = (bridge.FIST_RATIO + bridge.OPEN_RATIO) / 2
        self.assertAlmostEqual(bridge.hand_openness(make_hand(middle)), 0.5, places=5)

    def test_result_is_always_within_range(self):
        for spread in (0.1, 0.5, 1.0, 3.0, 10.0):
            value = bridge.hand_openness(make_hand(spread))
            self.assertGreaterEqual(value, 0.0)
            self.assertLessEqual(value, 1.0)

    def test_distance_from_camera_does_not_matter(self):
        """Normalising by palm length must cancel the apparent hand size."""
        near = make_hand(bridge.OPEN_RATIO)
        far = [point(p.x * 0.4 + 0.3, p.y * 0.4 + 0.3) for p in near]
        self.assertAlmostEqual(bridge.hand_openness(near), bridge.hand_openness(far), places=5)

    def test_degenerate_palm_does_not_crash(self):
        hand = make_hand(2.0)
        hand[bridge.HAND_MIDDLE_BASE] = point(0.5, 0.5)
        self.assertEqual(bridge.hand_openness(hand), 0.0)


class HandDetection(unittest.TestCase):
    def test_detect_hands_reports_wrist_openness_score_and_palm(self):
        result = SimpleNamespace(
            hand_landmarks=[make_hand(bridge.OPEN_RATIO, x=0.4, y=0.6)],
            handedness=[[SimpleNamespace(score=0.87)]],
        )
        hands = bridge.detect_hands(result)
        self.assertEqual(len(hands), 1)
        wrist, openness, score, palm = hands[0]
        self.assertAlmostEqual(wrist[0], 0.4)
        self.assertAlmostEqual(openness, 1.0, places=5)
        self.assertAlmostEqual(score, 0.87)
        self.assertAlmostEqual(palm, PALM, places=5)

    def test_no_result_gives_no_hands(self):
        self.assertEqual(bridge.detect_hands(None), [])

    def test_missing_handedness_falls_back_to_full_score(self):
        result = SimpleNamespace(hand_landmarks=[make_hand(2.0)], handedness=[])
        self.assertAlmostEqual(bridge.detect_hands(result)[0][2], 1.0)


class HandMatching(unittest.TestCase):
    def test_nearest_hand_is_chosen(self):
        hands = [hand_tuple(0.9, x=0.62, y=0.30), hand_tuple(0.1, x=0.38, y=0.30)]
        match = bridge.nearest_hand(hands, (0.62, 0.31))
        self.assertIsNotNone(match)
        self.assertAlmostEqual(match[1], 0.9)

    def test_distant_hand_is_rejected(self):
        self.assertIsNone(bridge.nearest_hand([hand_tuple(0.9, x=0.05, y=0.05)], (0.62, 0.31)))

    def test_no_hands_gives_no_match(self):
        self.assertIsNone(bridge.nearest_hand([], (0.5, 0.5)))

    def test_more_open_hand_wins(self):
        hands = [hand_tuple(0.2, x=0.62, y=0.30), hand_tuple(0.95, x=0.38, y=0.30)]
        chosen = bridge.assign_hands(hands, [make_body()])
        self.assertIsNotNone(chosen[0])
        self.assertAlmostEqual(chosen[0][1], 0.95)

    def test_one_hand_is_enough(self):
        chosen = bridge.assign_hands([hand_tuple(0.8, x=0.38, y=0.30)], [make_body()])
        self.assertIsNotNone(chosen[0])
        self.assertAlmostEqual(chosen[0][1], 0.8)

    def test_hand_is_used_even_when_the_pose_wrist_is_out_of_frame(self):
        """The wrists sit below the frame; the hand must still be accepted."""
        body = make_body()
        body[15] = point(0.62, 1.55, visibility=0.02, presence=0.0)
        body[16] = point(0.38, 1.55, visibility=0.02, presence=0.0)
        chosen = bridge.assign_hands([hand_tuple(1.0, x=0.50, y=0.40)], [body])
        self.assertIsNotNone(chosen[0])
        self.assertAlmostEqual(chosen[0][1], 1.0)

    def test_hands_go_to_the_nearest_body(self):
        left_body = make_body()
        right_body = [point(p.x + 0.35, p.y) for p in make_body()]
        chosen = bridge.assign_hands(
            [hand_tuple(1.0, x=0.50), hand_tuple(0.3, x=0.85)], [left_body, right_body])
        self.assertAlmostEqual(chosen[0][1], 1.0)
        self.assertAlmostEqual(chosen[1][1], 0.3)

    def test_no_hands_gives_nothing(self):
        self.assertEqual(bridge.assign_hands([], [make_body()]), [None])


class Drive(unittest.TestCase):
    def setUp(self):
        self.histories = {}

    def steady(self, openness, frames=8, moment=0.0):
        """Hold a hand still for a while and return the last drive reading."""
        drive = shake = score = 0.0
        for index in range(frames):
            drive, shake, score = bridge.hand_drive(
                self.histories, 1, hand_tuple(openness), moment + index * 0.03)
        return drive, shake, score

    def shaken(self, openness, frames=16, amplitude=PALM * 1.2):
        """Move a hand back and forth and return the last drive reading."""
        drive = shake = score = 0.0
        for index in range(frames):
            x = 0.5 + (amplitude if index % 2 else -amplitude)
            drive, shake, score = bridge.hand_drive(
                self.histories, 1, hand_tuple(openness, x=x), index * 0.03)
        return drive, shake, score

    def test_closed_hand_stops(self):
        drive, _, _ = self.steady(0.0)
        self.assertAlmostEqual(drive, 0.0)

    def test_steady_open_hand_walks(self):
        drive, shake, _ = self.steady(1.0)
        self.assertAlmostEqual(shake, 0.0, places=5)
        self.assertAlmostEqual(drive, bridge.WALK_LEVEL, places=5)

    def test_shaken_open_hand_runs(self):
        drive, shake, _ = self.shaken(1.0)
        self.assertGreater(shake, 0.5)
        self.assertGreater(drive, bridge.WALK_LEVEL)

    def test_shake_is_held_between_strokes(self):
        """A gap between strokes must not drop the elephant back to a walk."""
        self.shaken(1.0)
        drive, shake, _ = bridge.hand_drive(self.histories, 1, hand_tuple(1.0), 0.6)
        self.assertGreater(shake, 0.3)
        self.assertGreater(drive, bridge.WALK_LEVEL)

    def test_a_held_shake_eventually_fades(self):
        self.shaken(1.0)
        drive = shake = 0.0
        for index in range(40):
            drive, shake, _ = bridge.hand_drive(self.histories, 1, hand_tuple(1.0), 1.0 + index * 0.1)
        self.assertLess(shake, 0.05)
        self.assertAlmostEqual(drive, bridge.WALK_LEVEL, places=2)

    def test_shaking_a_closed_hand_still_stops(self):
        drive, _, _ = self.shaken(0.0)
        self.assertAlmostEqual(drive, 0.0)

    def test_drive_and_shake_stay_within_range(self):
        for openness in (0.0, 0.3, 1.0):
            for method in (self.steady, self.shaken):
                self.histories = {}
                drive, shake, _ = method(openness)
                self.assertGreaterEqual(drive, 0.0)
                self.assertLessEqual(drive, 1.0)
                self.assertGreaterEqual(shake, 0.0)
                self.assertLessEqual(shake, 1.0)

    def test_losing_the_hand_stops_and_clears_history(self):
        self.steady(1.0)
        self.assertIn(1, self.histories)
        drive, shake, score = bridge.hand_drive(self.histories, 1, None, 1.0)
        self.assertEqual((drive, shake, score), (0.0, 0.0, 0.0))
        self.assertNotIn(1, self.histories)

    def test_history_is_trimmed_to_the_window(self):
        for index in range(100):
            bridge.hand_drive(self.histories, 1, hand_tuple(1.0), index * 0.03)
        points = self.histories[1]["points"]
        span = points[-1][0] - points[0][0]
        self.assertLessEqual(span, bridge.WAVE_WINDOW + 0.031)

    def test_performers_do_not_share_history(self):
        self.shaken(1.0)
        drive_other, shake_other, _ = bridge.hand_drive(
            self.histories, 2, hand_tuple(1.0), 0.5)
        self.assertAlmostEqual(shake_other, 0.0, places=5)
        self.assertAlmostEqual(drive_other, bridge.WALK_LEVEL, places=5)

    def test_score_is_passed_through(self):
        _, _, score = self.steady(1.0)
        self.assertAlmostEqual(score, 0.9)


class PacketShape(unittest.TestCase):
    """The Unity controller rejects any packet that is not exactly eight long."""

    def test_feature_names_match_unity(self):
        self.assertEqual(len(bridge.FEATURES), 8)
        self.assertEqual(bridge.FEATURES[6], "HandDrive")
        self.assertEqual(bridge.FEATURES[7], "HandShake")

    def build_person(self, hands, upper_body_only):
        body = make_body()
        _, values, confidence = bridge.extract_features(body, upper_body_only)
        drive, shake, score = bridge.hand_drive({}, 1, bridge.assign_hands(hands, [body])[0], 0.0)
        values.extend((drive, shake))
        confidence.extend((score, score))
        return values, confidence

    def test_eight_values_with_a_hand(self):
        hands = [hand_tuple(1.0, x=0.62, y=0.30)]
        for upper_body_only in (True, False):
            values, confidence = self.build_person(hands, upper_body_only)
            self.assertEqual(len(values), 8)
            self.assertEqual(len(confidence), 8)
            self.assertAlmostEqual(values[6], bridge.WALK_LEVEL, places=5)
            self.assertAlmostEqual(confidence[6], 0.9)

    def test_eight_values_without_a_hand(self):
        for upper_body_only in (True, False):
            values, confidence = self.build_person([], upper_body_only)
            self.assertEqual(len(values), 8)
            self.assertEqual(len(confidence), 8)
            self.assertEqual(values[6], 0.0)
            self.assertEqual(confidence[7], 0.0)

    def test_all_values_are_finite_and_clamped(self):
        values, _ = self.build_person([hand_tuple(1.0, x=0.62, y=0.30)], True)
        for value in values:
            self.assertTrue(math.isfinite(value))
            self.assertGreaterEqual(value, -3)
            self.assertLessEqual(value, 3)


if __name__ == "__main__":
    unittest.main()
