# Group reflection — Team Shokunin

Mizuho Maeda, Rachel Li, Vivienne Lu

Project 2, Digital Twins. Written December 5, 2026.

This file is meant to be edited by all three of us. The two sections below are the team's answer to the assignment, which asks for one tested improvement and one remaining limitation. Under them, each of us has a section for anything we want to add from our own part of the project. If you change the team answer, change it here rather than writing a second version somewhere else, so all three of us can submit the same link.

---

## The tested improvement: we changed the gestures to ones the camera can actually see

We planned the three players' moves before we knew what the tracking could do. P1 was going to clap, and P2 was going to wave a hand sideways to swing the trunk. Both of them turned out to be hard to recognize, and we found that out by testing them, not by reading about them.

P2's sideways wave failed in a way that was worth writing down, so we did, in `Docs/TrunkGesture_Findings.md`. The gesture needs a history of recent samples to be recognized as a sweep. The open hand test fails partway through the sweep, which empties that history, so the sweep was never completed as far as the detector was concerned. The gesture existed in the code and still never fired.

We changed both moves to gestures that are easier for the camera to be sure about. P1 now curls the four fingers inward, with the thumb free, which the hand model reads as a clear change in how open the hand is. P2 now makes a fist and then opens that hand. The fist arms the move and the opening fires it, so the detector compares two still shapes instead of trying to follow a hand through a sweep.

We tested the change by playing. P1's curl is now detected on the first camera frame it appears in, which matters because it stops a moving timing bar, and the game shows which of the three results it got: green completes the action, yellow is a near miss, red ruins the piece. The curl count is on the end-of-stage screen, so we could see how many attempts a stage actually took. P2's fist-then-open knocks a mouse away reliably enough to defend the kitchen for a whole round.

What we would say about this, looking back, is that the gesture was the wrong thing to design first. We should have found out what the camera can tell apart, and then decided what the players do.

## The remaining limitation: the first recognition of three people is unreliable

When the three of us line up to start a round, the camera often does not pick up all three. It usually picks up two. This is the thing that still gets in the way of playing, and it happens at the worst moment, before the round starts.

We tried a number of things. The one that changed the outcome was going back to the roles we each had when we were testing. If one of us plays a part that somebody else had been playing, the recognition is worse; when we each go back to our own part, it works. The two of us who did most of that testing are noticeably different heights.

We do not know the cause. Our guess is that something in the setup has ended up fitted to the person who was in front of the camera while that part was being built, and that height is part of it. That is a guess from what we saw while trying to start rounds, and we have not tested it properly. We have not, for example, had two people of similar height swap parts, which is the test that would say whether height is the thing that matters or whether it is something else about a particular person.

What we would do next is measure it instead of guessing. The camera view is split into three zones and each role is fixed to a zone, so the first thing to check is whether the problem is the zone boundaries rather than the person: somebody tall standing at the same place on the floor fills a different part of the frame than somebody short, and a person who is read as standing on a divider counts as nobody at all. That would be a straightforward thing to test with a tape measure on the floor and the camera preview open, and we did not have time to do it before the performance.

---

## Mizuho Maeda

I own the rules, the kitchen interior, the on-screen display and the tutorial.

(add anything from your own part here)

## Rachel Li

(add anything from your own part here)

## Vivienne Lu

(add anything from your own part here)
