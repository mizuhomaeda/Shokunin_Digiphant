[ENTRY 2026-11-21]

[TITLE]
Making the elephant stop, walk and run with one hand

[GOAL] Goal
[BODY]
Take the hand input for our team's elephant, and make it good enough to drive the supplied obstacle course, where stopping in front of a tree matters more than anything else.

[HEADING 1]
What I was given

[BODY]
The starter repository supplied a rigged elephant, a pose tracking script, and a procedurally generated savannah obstacle course. I followed the given instructions to create the Unity project, clone the starter beside Assets, import the elephant and the course, and set up a Python environment with MediaPipe and OpenCV. This part worked as documented, so I am not writing it up in detail.

[PICTURE]

[HEADING 2]
Iteration 1, choosing my part

[BODY]
Our team listed possible inputs (hands, arms, face, objects, 3D prints) and outputs (trunk, forward and backward, turning, speed, ears, jump, spin). I took hands to speed: stop, walk and run.

[BODY]
I chose this because the starter's default mapping cannot really drive a course. By default you hold your left arm in the air to go forward, and the higher you raise it the faster you go. Your arm gets tired in seconds, and "stop" is whatever height counts as low enough, so it is never precise. On an obstacle course, stopping in front of a tree is the control that matters most.

[MINOR HEADING]
The extra vision task

[BODY]
The pose model reports finger landmarks, but not reliably enough to tell an open hand from a fist. So I added a second MediaPipe model, Hand Landmarker, on top of the pose model. This is also our team's additional vision task for the assignment.

[HEADING 3]
Iteration 2, the mapping was too complicated

[BODY]
My first mapping used both hands: both fists to stop, one open hand to walk, both open hands to run. When I wrote it out, it was already too much to remember, and it forces both hands to stay in the camera. I changed it to one hand.

[LIST]
Close the hand, the elephant stops.
Open the hand, the elephant walks.
Shake the open hand, the elephant runs.

[BODY]
Three things to remember, one hand, and the other hand can be out of frame. I also dropped an earlier idea of mapping the hand to the trunk. The trunk looks interesting, but it does nothing for getting through the course, so it was out of scope.

[PICTURE]

[HEADING 4]
Iteration 3, making room for the new signals

[BODY]
The bridge sent six values per performer and the Unity controller rejected any packet that was not exactly six long. The number six was written directly into eight places in the controller. I replaced those with one constant, FeatureCount = 8, and added two channels: HandDrive, where 0 is stop, about 0.6 is walk and 1 is run, and HandShake, which is how much the hand is being shaken.

[BODY]
Openness is measured as the mean fingertip-to-wrist distance divided by palm length. Dividing by palm length means the reading does not change when I sit closer to or further from the camera.

[PICTURE]

[HEADING 5]
Iteration 4, it did not move, five times over

[BODY]
This is where most of the time went. The elephant did not move at all, and I found five separate causes.

[MINOR HEADING]
1. Every detected hand was being thrown away

[BODY]
I was matching each detected hand to the wrist position that the pose model reports, and only accepting it if the two were close. Sitting at a laptop, my wrists are below the bottom edge of the frame, and the pose model still returns a guessed position for them, with a confidence of about 0.00. So the hand model could see my hand perfectly, but the match failed every time. I changed the matching to use the shoulder centre instead, which stays at about 0.98 confidence while seated.

[MINOR HEADING]
2. Tracking never recovered once it was lost

[BODY]
The supplied performer tracker stores where it first saw you and stops matching if you move further than its threshold. It never updates that stored position, so once it lets go it stays at "waiting / lost" for good. Shifting slightly in the chair is enough. I made the bridge reassign performers automatically when a usable body is visible but nobody has been matched for 1.5 seconds.

[MINOR HEADING]
3. Calibration was failing every single time, and this was the real blocker

[BODY]
The controller refuses to finish calibration unless every mapped bone control is visible at that moment. The reference scene maps both wrists, both feet and arm spread, and some of its controls belong to performer 2 and performer 3, because it was built for three people. Sitting alone, those can never all be visible. So IsCalibrated stayed false, every movement read returned false, and the throttle was pinned at zero. No gesture could ever have worked. I removed the bone controls this setup cannot feed, and saved the scene with camera input and one performer so it starts ready to drive.

[MINOR HEADING]
4. The elephant did move, but too slowly to see

[BODY]
Once calibration passed, I logged what was actually being sent. The drive value averaged 0.17, and Unity ignores anything under 0.12, so about 0.05 was left. That came out as roughly 0.1 units per second, on a course that is 144 units long. I had assumed a fully open hand would measure 2.2 on my ratio, but the real measurement was about 1.84, so the scale never reached the top. I re-based the scale and raised the walk level.

[MINOR HEADING]
5. Shaking did not make it run

[BODY]
The log showed the shake value was 0.0 in 339 of 503 frames and reached 1.0 only once. Two reasons: I was asking for too much movement, and a shake is made of strokes, so the raw value drops to zero at every turning point and Unity's input smoothing flattens it into a walk. I lowered the required movement and now hold the shake value with a 0.7 second decay, so the gaps between strokes do not reset it.

[PICTURE]

[HEADING 6]
Iteration 5, the course was bigger than the fence

[BODY]
The course injection tool reported that the elephant's travel radius of 15 cannot reach the whole course, which needs about 30, and deliberately left the setting alone. I raised it to 32.

[PICTURE]

[HEADING 7]
What I would do differently

[BODY]
I spent a lot of time reading single-moment values and deciding the cause from them. That was wrong, because the body moves between the moment I look and the moment anything is happening. Partway through I started logging the whole stream to a file and taking the maximum and the mean over the period instead. Every cause above that I actually found, I found that way. The three I guessed at from snapshots were all wrong.

[HEADING 8]
Tested, and not verified yet

[BODY]
Starter Python tests: 11 of 11 pass. My own offline tests: 32 of 32 pass, covering openness at fist, half open and open, the reading not changing with distance from the camera, a degenerate hand, hand-to-body assignment including the case where the pose wrist is outside the frame, stop on a closed hand, walk on a steady open hand, run on a shaken hand, no movement when a closed hand is shaken, the shake being held between strokes and fading when shaking stops, and the packet always being exactly eight values long. Unity compiles with no errors, and the elephant responds to the hand live.

[BODY]
Not verified yet: whether the course can be completed from start to finish, whether shaking is comfortable to hold for a whole run, and three people at once.
