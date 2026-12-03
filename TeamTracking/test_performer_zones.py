import unittest
from types import SimpleNamespace

from bridge import PalmSwipes, PerformerTracker, split_zone_center
from test_trunk_gesture import hand, point


class PerformerZoneTests(unittest.TestCase):
    def setUp(self):
        self.tracker = PerformerTracker(2, split_roles=True)

    def test_p1_can_stand_in_the_mirrored_left_zone_alone(self):
        self.assertEqual(self.tracker.assign([(.75, .5)]), {1: 0})

    def test_p2_can_join_and_detection_order_does_not_change_roles(self):
        self.assertEqual(self.tracker.assign([(.25, .5), (.75, .5)]), {1: 1, 2: 0})
        self.assertEqual(self.tracker.assign([(.75, .5), (.25, .5)]), {1: 0, 2: 1})
        self.assertEqual(self.tracker.assign([(.25, .5)]), {2: 0})

    def test_divider_and_crowded_zones_cannot_take_a_role(self):
        self.assertEqual(self.tracker.assign([(.5, .5), (.75, .5)]), {1: 1})
        self.assertEqual(self.tracker.assign([(.6, .5), (.8, .5), (.25, .5)]), {2: 2})

    def test_p2_face_keeps_its_zone_when_shoulders_are_uncertain(self):
        pose = [SimpleNamespace(x=.25, y=.4, visibility=1, presence=1) for _ in range(33)]
        pose[11].visibility = pose[12].visibility = .2
        center = split_zone_center(pose)
        self.assertEqual(self.tracker.assign([(.75, .5), center]), {1: 0, 2: 1})
        pose[0].visibility = .2
        self.assertIsNone(split_zone_center(pose))

    def test_both_players_have_separate_hand_data_in_the_same_packet(self):
        def pose(x):
            landmarks = [point(x, .5) for _ in range(33)]
            landmarks[11], landmarks[12] = point(x + .06, .5), point(x - .06, .5)
            landmarks[15], landmarks[16] = point(x + .06, .6), point(x, .7)
            return landmarks

        def fist(x):
            landmarks = hand(x)
            for tip in (8, 12, 16, 20):
                landmarks[tip] = point(x, .67)
            return landmarks

        poses = [pose(.25), pose(.75)]
        assignments = self.tracker.assign([split_zone_center(p) for p in poses])
        detector = PalmSwipes()
        neutral = detector.update(poses, assignments, [fist(.25), hand(.75)], 1.)
        self.assertTrue(neutral[1]['hands'][0]['openPalm'])
        self.assertTrue(neutral[2]['hands'][0]['closedFist'])

        gestures = detector.update(poses, assignments, [fist(.75), hand(.25)], 1.1)
        self.assertTrue(gestures[1]['hands'][0]['closedFist'])
        self.assertTrue(gestures[2]['hands'][0]['openPalm'])


if __name__ == '__main__':
    unittest.main()
