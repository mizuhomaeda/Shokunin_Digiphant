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
        pose[9].visibility = pose[10].visibility = .2
        pose[11].visibility = pose[12].visibility = .2
        center = split_zone_center(pose)
        self.assertEqual(self.tracker.assign([(.75, .5), center]), {1: 0, 2: 1})
        pose[0].visibility = .2
        self.assertIsNone(split_zone_center(pose))

    def test_three_zones_keep_p3_assigned_without_hand_landmarks(self):
        tracker = PerformerTracker(3, split_roles=True)
        poses = [[point(x, .45) for _ in range(33)] for x in (.15, .5, .85)]
        assignments = tracker.assign([split_zone_center(pose) for pose in poses])
        self.assertEqual(assignments, {1: 2, 2: 1, 3: 0})
        packets = PalmSwipes().update(poses, assignments, [], 1.)
        self.assertTrue(packets[3]['faceVisible'])
        self.assertEqual(packets[3]['hands'], [])
        self.assertEqual(tracker.assign([(.33, .5), (.67, .5)]), {})

    def test_each_pair_keeps_role_numbers_when_the_third_zone_is_empty(self):
        tracker = PerformerTracker(3, split_roles=True)
        positions = {1: .85, 2: .5, 3: .15}
        for present in ((1, 2), (1, 3), (2, 3)):
            with self.subTest(present=present):
                poses = [[point(positions[slot], .45) for _ in range(33)] for slot in reversed(present)]
                assignments = tracker.assign([split_zone_center(pose) for pose in poses])
                self.assertEqual(assignments, {present[0]: 1, present[1]: 0})
                packets = PalmSwipes().update(poses, assignments, [], 1.)
                self.assertEqual(set(packets), set(present))
                self.assertTrue(all(packet['faceVisible'] for packet in packets.values()))

    def test_two_raised_wrists_are_reported_when_no_palm_is_classified(self):
        pose = [point(.8, .55) for _ in range(33)]
        pose[15], pose[16] = point(.72, .4), point(.89, .4)
        detector = PalmSwipes()
        packet = detector.update([pose], {1: 0}, [], 1.)[1]
        self.assertTrue(packet['bothWristsRaised'])
        self.assertEqual(packet['openPalmCount'], 0)

        pose[16].y = .7
        self.assertFalse(detector.update([pose], {1: 0}, [], 1.1)[1]['bothWristsRaised'])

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
