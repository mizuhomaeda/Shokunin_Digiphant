import unittest
from types import SimpleNamespace

from bridge import PalmSwipes, open_palm


def point(x, y):
    return SimpleNamespace(x=x, y=y, z=0, visibility=1, presence=1)


def hand(x, tilted=False):
    points = [point(x, .7)]
    points += [point(x - .012 * n, .68 - .012 * n) for n in range(1, 5)]
    points += [point(x + offset, .64 - .017 * n)
               for offset in (-.026, 0, .023, .044) for n in range(4)]
    if tilted:
        for finger in (8, 12, 16, 20):
            points[finger].y = .65
    return points


def swipe_frame(detector, x, moment, tilted=False, detected=True):
    pose = [point(.5, .5) for _ in range(33)]
    pose[11], pose[12] = point(.6, .5), point(.4, .5)
    pose[15], pose[16] = point(.7, .7), point(x, .7)
    hands = [hand(x, tilted)] if detected else []
    return detector.update([pose], {1: 0}, hands, moment)[1]


class TrunkSwipeTests(unittest.TestCase):
    def test_open_palm_can_finish_edge_on_in_either_direction(self):
        self.assertTrue(open_palm(hand(.4)))
        self.assertFalse(open_palm(hand(.4, tilted=True)))
        for time, shift, direction in ((1., -.055, 1), (2., .055, -1)):
            detector = PalmSwipes()
            self.assertEqual(swipe_frame(detector, .4, time)['openPalmCount'], 1)
            swipe_frame(detector, .4, time + .08, detected=False)
            packet = swipe_frame(detector, .4 + shift, time + .19, tilted=True)
            self.assertEqual(packet['openPalmCount'], 0)
            self.assertEqual(packet['palmSwipeDirection'], direction)
            self.assertEqual(packet['hands'][0]['swipeId'], packet['palmSwipeId'])
            if direction == 1:
                first_id = packet['palmSwipeId']
            else:
                self.assertGreater(packet['palmSwipeId'], first_id)

    def test_rotation_in_place_and_unarmed_motion_do_not_swipe(self):
        detector = PalmSwipes()
        swipe_frame(detector, .4, 1., tilted=True)
        self.assertNotIn('palmSwipeId', swipe_frame(detector, .34, 1.1, tilted=True))
        swipe_frame(detector, .4, 2.)
        self.assertNotIn('palmSwipeId', swipe_frame(detector, .4, 2.2, tilted=True))

    def test_tilted_frames_do_not_extend_the_open_palm_window(self):
        detector = PalmSwipes()
        swipe_frame(detector, .4, 1.)
        swipe_frame(detector, .39, 1.3, tilted=True)
        self.assertNotIn('palmSwipeId', swipe_frame(detector, .34, 1.45, tilted=True))

    def test_return_motion_does_not_swipe_until_the_hand_settles(self):
        detector = PalmSwipes()
        swipe_frame(detector, .4, 1.0)
        first = swipe_frame(detector, .36, 1.1)['palmSwipeId']
        swipe_frame(detector, .33, 1.34)
        self.assertNotIn('palmSwipeId', swipe_frame(detector, .37, 1.53))
        self.assertNotIn('palmSwipeId', swipe_frame(detector, .4, 1.68))
        swipe_frame(detector, .4, 1.94)
        next_swipe = swipe_frame(detector, .44, 2.04)
        self.assertEqual(next_swipe['palmSwipeDirection'], -1)
        self.assertGreater(next_swipe['palmSwipeId'], first)


if __name__ == '__main__':
    unittest.main()
