# Why the open-palm swipe does not swat the mice

Written for whoever works on the trunk gesture next, and for an AI assistant
reading on their behalf. Nothing described here has been changed. Every file
named below belongs to Member 1, and the owner of this document has deliberately
left all of them untouched to avoid a merge conflict.

Date: 2026-12-01
Tested on: macOS, Apple silicon, one person in frame, `bridge.py --people 1`,
mediapipe 0.10.35, opencv 4.14.0.

---

## What was observed

The `T` key swats the mice correctly. The trunk reaches out, sweeps sideways,
the eyelids open, and the mice in range are cleared. So everything from
`ShokuninMice.SwingTrunk` onward works.

Opening a palm to the camera and sweeping it sideways does nothing, every time.
Two people on the team have now seen the same thing on two different machines.

The camera itself is fine. `bridge.py` starts, loads both the pose landmarker
and the hand landmarker, assigns the performer, and Unity is receiving on UDP
5055. The `portable_clearcut_uploader.cc` errors in the terminal are MediaPipe's
own usage-statistics uploader failing to reach Google. They are harmless and
unrelated.

---

## The chain a webcam swipe has to travel

Five gates, in order. The `T` key skips the first four and calls the fifth
directly, which is why it always works.

**Gate 1 — the hand must be recognised as open.**
`open_palm(hand)` in `bridge.py`. It demands all of:

- all 21 landmarks strictly inside the frame (`0.005 < x,y < 0.995`),
- each of the five finger chains nearly straight:
  `dist(base, tip) >= 0.74 * sum of that chain's segment lengths`,
- for index, middle, ring and pinky: `dist(wrist, tip) >= 1.15 * palm`,
  where `palm = dist(landmark 0, landmark 9)`,
- the thumb spread away from the index base: `dist(p4, p5) > 0.24 * palm`.

**Gate 2 — the hand must be matched to a body.**
`PalmSwipes.update`. The hand's wrist must land within `HAND_MATCH_DISTANCE`
(0.18 in image units) of a pose wrist, or fall through the low-visibility
fallback that accepts a hand within 0.35 of the shoulder centre on the correct
side.

**Gate 3 — two open-palm frames must survive in a 0.32 second window.**
Still in `PalmSwipes.update`. Only frames that passed gate 1 are appended to
`self.samples[key]`. Frames older than 0.32 s are dropped. The delta is measured
against `history[0]`, the oldest surviving sample, and the code does
`if not history: continue` when only one sample is left.

**Gate 4 — the sideways travel must be large enough.**
At least 4 of the 5 fingertips must move 0.14 shoulder widths in the same
direction, measured as `(shoulder_centre_x - fingertip.x) / shoulder_width`.
A successful event then sets a 0.4 s cooldown and is published in the UDP
packet for 0.22 s as `palmSwipeId` and `palmSwipeDirection`.

**Gate 5 — Unity must accept it.**
`DigiPhantController.TryConsumePalmSwipe` requires `inputMode == Camera`,
`IsCalibrated`, and the performer currently tracked.
`ShokuninTrunkInput.ReadWebcamSwipe` additionally requires
`game.CurrentPhase == Cooking` and `!game.OnChair`.
Note also that `CalibrateAt` with `RequirePalmCalibration == true` will refuse
to set the neutral pose unless the face and at least one open palm are visible
at that moment, so a hand that cannot pass gate 1 also blocks calibration.

---

## The most likely cause

**Gates 1 and 3 fight each other during the gesture itself.**

A person sweeping a hand sideways rolls the palm as they go, the way you brush
something off a table. The hand ends up edge-on to the camera partway through
the sweep. Seen from the camera, that foreshortens every fingertip-to-wrist
distance, so `dist(wrist, tip) >= 1.15 * palm` stops holding and `open_palm`
returns `False` for those frames.

Because gate 3 only stores frames that passed gate 1, the sample history is
emptied as soon as that happens. Within 0.32 s there is one sample or none,
`if not history: continue` fires, and gate 4 is never reached. The faster and
more naturally the hand is swept, the more reliably the gesture is destroyed.

A borderline hand is enough on its own. `open_palm` is a hard boolean with no
hysteresis, so a hand hovering near the threshold flickers between `True` and
`False`, and the history is rebuilt from a single frame over and over.

There is a second, structural tension worth knowing about. `open_palm` works
best with the hand close to the camera, where the landmarks are large and
stable. Full-body calibration needs the performer far enough back for the feet
to be in frame. The two cannot both be satisfied easily unless
`upperBodyOnly` is on.

---

## How to confirm it in 30 seconds, without changing any code

The diagnostic already exists on screen. Press Play with `inputMode == Camera`
and `RequirePalmCalibration` set, which `ShokuninTrunkInput.OnEnable` does, and
read this line in the black panel on the left:

```
Trunk swat · P1 · face visible · open palms 0/2
```

`open palms` is the live result of gate 1, before any motion test.

- Hold a still open palm to the camera. If it stays `0/2`, gate 1 is the
  problem and the diagnosis above is confirmed.
- If a still hand reads `1/2` but drops to `0/2` the moment you sweep, that is
  gate 1 failing mid-gesture, which is the same diagnosis.
- If it holds `1/2` all the way through the sweep and the trunk still does not
  move, the problem is gate 4 or gate 5 instead, and the thresholds below are
  the wrong thing to change.

Do this before editing anything. It separates the three possibilities and costs
nothing.

---

## Things that could be changed, roughly easiest first

These are suggestions from outside Member 1's work, not decisions. Pick whatever
fits what the diagnostic actually shows.

1. **Give `open_palm` hysteresis.** Once a hand has been accepted, keep
   accepting it for a short grace period (0.3 s or so) on looser thresholds.
   This directly addresses the failure above and leaves the strict first
   acceptance intact, so calibration stays as safe as it is now.

2. **Keep the sample history across closed frames.** Let gate 3 hold samples
   through a brief gap instead of discarding them, so a roll mid-sweep no
   longer wipes the gesture.

3. **Loosen the constants.** `1.15 * palm` is the one most affected by
   foreshortening; `0.74` straightness and `0.24 * palm` thumb spread are the
   next candidates. Cheapest to try, least precise, and it weakens the
   calibration gate as a side effect.

4. **Lengthen the window.** 0.32 s is short for a deliberate arm sweep by
   somebody standing back from the camera.

5. **Change the gesture.** A sideways sweep is the specific motion that breaks
   the open-palm test, so it may be the wrong gesture for this detector. A
   gesture that keeps the palm square to the camera throughout, or one that
   does not depend on `open_palm` at all, may be a better fit. `hand_frame`
   already publishes `closedFist` and `pinching` per hand, and
   `DigiPhantController.TryGetHand` already exposes all 21 landmarks to Unity,
   so an alternative is reachable without new plumbing.

---

## Please do not change these

- **Keep the `T` key.** `ShokuninTrunkInput.Update` reads it, and the test panel
  depends on it. It is the only way to test the kitchen, the UI and the mice
  without a camera, and it is used constantly for that.
- **`FEATURES` in `bridge.py` must stay 8 entries**, matching
  `DigiPhantController.FeatureCount`.
- **Keep the packet field names** `palmSwipeId` and `palmSwipeDirection`, and
  keep ids monotonically increasing. `TryConsumePalmSwipe` compares the incoming
  id against the last consumed one, so an id that repeats or goes backwards is
  silently dropped.
- **Say so clearly when `bridge.py` changes.** All three members run it and a
  change there breaks everyone at once.
