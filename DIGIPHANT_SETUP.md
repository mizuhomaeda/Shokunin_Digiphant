# DigiPhant setup — Team Shokunin

How this machine is set up, what was changed, and what has actually been verified.

## Environment

| Item | Value |
| --- | --- |
| OS | macOS (Darwin 25.6.0), Apple Silicon |
| Unity | 6000.6.10f1 |
| Render pipeline | URP 17.6.0 (project created from the `Universal 3D` / `urp-blank` template) |
| Python | 3.15.2 (python.org installer, `/Library/Frameworks/Python.framework`) |
| MediaPipe | 0.10.35 |
| OpenCV | opencv-contrib-python 4.14.0.94 |
| Unity project root | `~/Projects/Shokunin` |
| Starter clone | `DigiPhantStarter/` beside `Assets` (https://github.com/kommanderpi/studentstarter) |
| Python environment | `DigiPhantStarter/Tracking/.venv` |

The reference environment used Python 3.14. Python 3.15 was installed instead, and
both pinned dependencies resolve and import on it, so the pins were kept unchanged.

## Imported assets

Copied with their metadata, sources left in place:

- `DigiPhantStarter/Elephant` → `Assets/Elephant` (+ `Assets/Elephant.meta`)
- `DigiPhantStarter/DigiPhant` → `Assets/DigiPhant` (+ `Assets/DigiPhant.meta`)
- `DigiPhantStarter/SavannahCourse` → `Assets/SavannahCourse` (+ `Assets/SavannahCourse.meta`)

`Tracking/` stays outside `Assets`, as the camera launcher resolves
`../DigiPhantStarter/Tracking` relative to `Application.dataPath`.

## Scene to open

**`Assets/StudentWork/Scenes/Shokunin.unity`**

This is a copy of the reference scene `Assets/DigiPhant/Scenes/DigiPhant.unity`,
which is left unmodified. The copy is created and configured by the editor command
`DigiPhant > Shokunin > Apply hand driving`
(`Assets/StudentWork/Editor/ShokuninSetup.cs`), which can be re-run at any time.

The elephant sits under the `Elephant Travel` object, with `DigiPhant Controls`,
`Main Camera` and `Key Light` beside it. Select `Elephant Travel` and press **F** to
frame it; the scene view opens framed on the course, where the elephant looks small.

## The obstacle course

`SavannahCourse` was injected into the team scene with
`DigiPhant > Savannah > Inject Course into Open Scene`.

| Item | Value |
| --- | --- |
| Layout / seed | layout 4, seed 20261005 (same for every student) |
| Course length | 144.28 units — 28.45 elephant lengths — inside a 60 × 60 stage |
| Contents | 18 acacia trees, 4 landmarks: feeding bush, water basin, fallen log, finish marker |
| Backup | `Assets/StudentWork/Scenes/Shokunin_BeforeSavannah.unity` |
| Validation | `SAVANNAH_VALIDATION_OK` — deterministic layout, 130 renderers, 4852 triangles, no generated colliders, audio or behaviours |

The injection reported that the elephant's travel radius of 15 cannot reach the
whole course, which needs about 30, and left the setting alone. `ShokuninSetup`
raises `stageRadius` to 32 so the finish marker is reachable. This is a deliberate
change to a movement setting, not a side effect of the import.

## Added MediaPipe vision task: Hand Landmarker

The starter ships only Pose Landmarker. Hand Landmarker was added so the elephant
can be driven with one hand instead of a raised arm.

- Model: `DigiPhantStarter/Tracking/hand_landmarker.task` (7.5 MB, float16, from
  `storage.googleapis.com/mediapipe-models`, the same host the starter uses for the
  pose model). `bridge.py --download-model` fetches it if it is missing.
- Mode: `RunningMode.VIDEO`, `num_hands = 2 × performer count`, detection and
  tracking confidence 0.5. It runs on the same `mp.Image` as pose detection, so
  there is one camera read and one timestamp per frame.

### Why this model

Pose Landmarker reports finger landmarks, but not reliably enough to tell an open
hand from a fist, and it cannot separate a deliberate gesture from drift. An
open/closed reading is what makes a dependable **stop** possible, which is the
control that matters most when driving through an obstacle course. The starter's
default mapping — hold the left arm up to go forward, higher to run — is tiring
within seconds and makes stopping imprecise.

### Signals

The packet grew from six values to eight:

| Index | Name | Meaning |
| --- | --- | --- |
| 6 | `HandDrive` | 0 = stop, ~0.45 = walk, up to 1 = run |
| 7 | `HandShake` | 0..1, how much the driving hand is being shaken |

`HandDrive` is `openness × (WALK_LEVEL + (1 − WALK_LEVEL) × shake)`, with
`WALK_LEVEL = 0.45`. Openness is the mean fingertip-to-wrist distance divided by
palm length (wrist → middle-finger base), mapped from 1.2 (fist) to 2.2 (open) onto
0..1. Shake is the total distance the wrist travelled over the last 0.5 s, divided
by palm length and by `WAVE_FULL = 4` palm lengths. Dividing by palm length keeps
both measurements stable at different distances from the camera.

Only one hand drives: the more open of the two hands matched to that body. Each
detected hand is matched to the nearest pose wrist (landmark 15 or 16) within 0.18
in normalised image space, so a hand is never borrowed from another performer, and
MediaPipe's handedness label is not relied on. Shake history is kept per performer
slot and dropped when that slot loses tracking. When no hand is matched, the values
and their confidence are 0, so the Unity controller ignores the channel instead of
reading a stale number.

`HandShake` is not wired to anything yet; it is exposed for a later output.

## Control scheme

| Performer | Elephant |
| --- | --- |
| One hand closed into a fist | Stop |
| One hand open and steady | Walk |
| One hand open and shaken | Run |

One hand in frame is enough. The forward driver has a single source (`HandDrive`),
so nothing depends on the other hand being visible.

**Calibrate with the hand closed.** The controller subtracts the calibrated neutral
pose from every channel, so a closed fist has to be the zero point for opening the
hand to read as forward.

With `deadZone = 0.12` and `runThreshold = 0.65`, a steady open hand lands at about
0.38 after the dead-zone remap, which walks, and a shaken open hand reaches 1.0,
which runs.

## Changed files

| File | Change |
| --- | --- |
| `DigiPhantStarter/Tracking/bridge.py` | Hand Landmarker; `palm_length`, `hand_openness`, `detect_hands`, `nearest_hand`, `primary_hand`, `hand_drive`; two extra packet values; per-slot shake history; `--hand-model` and `--no-hands` flags |
| `Assets/DigiPhant/Runtime/DigiPhantController.cs` | `Movement` enum extended with `HandDrive` / `HandShake`; the hardcoded signal count replaced by `DigiPhantController.FeatureCount = 8` |
| `Assets/DigiPhant/Editor/DigiPhantLocomotionValidation.cs` | Test frames extended to eight values |
| `Assets/DigiPhant/Editor/DigiPhantSetup.cs` | Test frames extended to eight values |
| `Assets/StudentWork/Editor/ShokuninSetup.cs` | New: creates the team scene, sets the hand mapping, raises the travel radius to 32 |
| `Tools/landmark_test.py` | New: diagnostic view of all 33 pose landmarks with visibility |
| `Tools/test_hand_signals.py` | New: offline tests for openness, hand matching, drive and packet shape |

The Unity controller rejects any packet whose length is not exactly `FeatureCount`,
so `bridge.py` and the controller must be changed together.

## How to run

1. Open `Assets/StudentWork/Scenes/Shokunin.unity`.
2. Press **Play**. Unity starts the bridge from `DigiPhantStarter/Tracking/.venv`
   with `--no-window` and shows the camera preview in the Game view.
3. Choose the performer count and **Seated / upper body**, then **Camera**.
4. Close one hand into a fist, click **Set neutral pose (10 seconds)**, hold still.
5. Open the hand to walk, shake it to run, close it to stop.
6. Stop Play to stop the bridge Unity started.

Camera test without Unity:

```sh
DigiPhantStarter/Tracking/.venv/bin/python DigiPhantStarter/Tracking/bridge.py --people 1 --upper-body-only
```

Quit it with **Q** before pressing Play in Unity, or the port will already be taken.

Landmark diagnostics:

```sh
DigiPhantStarter/Tracking/.venv/bin/python Tools/landmark_test.py
```

## Recovery

- Tracking lost: the channels drop to zero confidence and the elephant stops.
  Return to frame; press **R** in the preview window to reassign performers, then
  recalibrate in Unity.
- `Another camera bridge is already running`: an earlier `bridge.py` still holds the
  port. Quit it with **Q**, or `pkill -f Tracking/bridge.py`.
- Re-apply the mapping after pulling starter updates, or to restore it after
  experimenting: `DigiPhant > Shokunin > Apply hand driving`.
- Scripted Unity runs fail with exit code 1 while the editor has the project open.
  Close the editor first; only one Unity instance may hold a project.

## Verified

Checks run on this machine:

- Dependency install, `pip check`, and `import cv2, mediapipe` — pass.
- Starter Python tests, 11 of 11 — pass.
- Offline tests in `Tools/test_hand_signals.py`, 28 of 28 — pass. They cover
  openness at fist / half / open, scale invariance with distance, a degenerate palm,
  `detect_hands` output shape and missing handedness, nearest-hand matching and
  rejection, one-handed and two-handed primary-hand choice, refusing another
  performer's hand, stop on a closed hand, walk on a steady open hand, run on a
  shaken hand, no movement when a closed hand is shaken, range clamping, history
  trimming to the 0.5 s window, per-performer history isolation, and eight-value
  packet shape in both movement modes.
- Unity asset import and script compilation in batch mode — no errors.
- Camera capture and live pose tracking at 31 fps with the bundled pose model, via
  `bridge.py` and `Tools/landmark_test.py`.
- Course injection and `SAVANNAH_VALIDATION_OK`, with the backup scene present.
- Mapping saved into the team scene: `forward` reads `HandDrive` only, `stageRadius`
  is 32, and the course root is still in the scene.

- Live hand-gesture control in Unity, driven by a performer: a closed hand stops,
  an open hand walks, and shaking the open hand runs.

## Not yet verified

- Whether the course can actually be completed end to end, and whether the shake
  gesture is comfortable to hold for the length of a run.
- Three-person assignment with real performers.
- Recording (`RECORDING.md`) and the lightweight student repository
  (`STUDENT_GIT.md`) are not set up.
