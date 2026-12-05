# DigiPhant setup — Team Shokunin

Mizuho Maeda, Rachel Li, Vivienne Lu

How to set this project up, how to run it, what we changed in the starter, and what has actually been verified. The game itself is described in [README.md](README.md), and its rules in [Docs/GameRules_EN.md](Docs/GameRules_EN.md).

## Environment

| Item | Value |
| --- | --- |
| OS | macOS (Darwin 25.6.0), Apple Silicon |
| Unity | 6000.6.10f1 |
| Render pipeline | URP 17.6.0, from the `Universal 3D` template |
| Python | 3.15.2 (python.org installer). The reference environment used 3.14, and both pinned dependencies resolve and import on 3.15, so the pins were kept |
| MediaPipe | 0.10.35 |
| OpenCV | opencv-contrib-python 4.14.0.94 |
| Starter clone | `DigiPhantStarter/`, beside `Assets` (https://github.com/kommanderpi/studentstarter) |
| Python environment | `DigiPhantStarter/Tracking/.venv` |

`DigiPhantStarter/` is a separate repository and is not committed here. The camera launcher resolves `../DigiPhantStarter/Tracking` from `Application.dataPath`, so the folder name and the place it sits matter.

## Setting it up from this repository

This repository leaves out the supplied heavy files, as the assignment asks. Four steps bring it to a state that runs.

**1. Clone this repository, and clone the starter beside `Assets`.**

```sh
git clone https://github.com/mizuhomaeda/Shokunin_Digiphant.git
cd Shokunin_Digiphant
git clone https://github.com/kommanderpi/studentstarter.git DigiPhantStarter
```

**2. Copy the elephant back in.** The model, its textures and its animations are the starter's, not ours.

```sh
cp -R DigiPhantStarter/Elephant Assets/Elephant
```

`Assets/Elephant.meta` is needed as well. Unity writes it on the next import if it is missing, which changes the folder's GUID, so take the one from the starter if it has it.

**3. Make the Python environment and install the dependencies.**

```sh
cd DigiPhantStarter/Tracking
python3 -m venv .venv
.venv/bin/pip install -r ../../TeamTracking/requirements.txt
```

**4. Get the MediaPipe models.** They are not committed either. `bridge.py` downloads them if they are missing:

```sh
.venv/bin/python bridge.py --download-model
```

`hand_landmarker.task` has to sit in both `DigiPhantStarter/Tracking/` and `TeamTracking/`, because the two copies of `bridge.py` each look beside themselves.

**5. Copy our `bridge.py` over the starter's.** Unity runs the copy inside the starter folder, so the two have to be the same file. This has to be done again after every pull.

```sh
cp TeamTracking/bridge.py DigiPhantStarter/Tracking/bridge.py
```

## The scene

**`Assets/StudentWork/Scenes/Shokunin.unity`** is the scene used in the performance, and it is committed in that state.

During the project we did not commit it at all. A Unity scene is written by Unity, not by people, and a conflict in one cannot be resolved by hand, so three people committing one costs the team a day. The pre-commit hook in `.githooks/pre-commit` refuses a commit that contains a `.unity` file. Everything in the scene is instead built by editor commands, so there was nothing in it that had to travel through git. The scene was committed once at the end, deliberately, for this submission.

If the scene is ever lost or has to be rebuilt, these three commands rebuild it in this order:

1. `DigiPhant > Shokunin > Build kitchen stage`
2. `DigiPhant > Shokunin > Face the kitchen to the camera`
3. `DigiPhant > Shokunin > Add game rules`

`Add game rules` only adds what is missing, so running it again on a working scene is safe. It is also how a new component reaches everybody's scene: any component we add is registered in that command.

Turn the hook on once per clone, from the top of the repository:

```sh
git config core.hooksPath .githooks
```

## How to run it

1. Open `Assets/StudentWork/Scenes/Shokunin.unity`.
2. Press **Play**. Unity starts `bridge.py` for the bodies and `props.py` for P3's props, both hidden, from `DigiPhantStarter/Tracking/.venv`. Nothing has to be started in a terminal.
3. In the panel on the left, choose **3 people**, then **Camera**.
4. Stand side by side. The camera view is split into three, and the person in the left third is P1, the middle is P2, the right is P3. Stand near the middle of your own third: there is a gap at each divider, and somebody standing on a divider counts as nobody.
5. Press **SET NEUTRAL POSE** and hold still. A ten second count runs beside the button.
6. Press **START**.

Press **V** to see the camera preview inside the game, which is the quickest way to check that all three people are in their own zones.

### Running the tracking in a terminal instead

Useful when the camera has to be checked without Unity, or when the console output is needed.

```sh
DigiPhantStarter/Tracking/.venv/bin/python DigiPhantStarter/Tracking/bridge.py --people 3
```

```sh
DigiPhantStarter/Tracking/.venv/bin/python TeamTracking/PropTraining/props.py
```

Quit `bridge.py` with **Q** before pressing Play in Unity, or the port is already taken. A bridge started in a terminal takes priority: Unity sees its packets and starts nothing of its own.

### Testing without three people

Every move works from the keyboard, so one person can walk through a whole round. Press **H** in the game for the list.

| Key | What it does |
| --- | --- |
| 1 | Move right, one step |
| 2 | A real finger curl, through the timing bar |
| 3 | A wrong press, which ruins the piece |
| 4 | A near miss, which costs nothing |
| T | Swing the trunk at the mice |
| C | The chair |
| Return | Start the round |
| R | Back to the title screen |
| D | The developer test panel |
| P | The tracking panel |
| V | The camera preview |
| H | This list |

Only key **2** goes through the timing bar, so it is the only one that shows the success and failure effects. Keys 1, 3 and 4 write their result straight into the rules.

## Ports

| Port | What uses it |
| --- | --- |
| 5055 | `bridge.py` sends the body values to Unity |
| 5056 | `bridge.py` listens to Unity, for the performer count |
| 5057 | `bridge.py` sends the camera preview |
| 5060 | `props.py` sends P3's prop label to Unity |

## What we changed in the starter

| File | Change |
| --- | --- |
| `TeamTracking/bridge.py` | Hand Landmarker added beside Pose Landmarker; the camera view split into one zone per performer, with the roles fixed to the zones; the performer count taken from Unity at runtime; P2's labels in blue; the preview cropped to P3's zone for the prop camera |
| `Assets/DigiPhant/Runtime/DigiPhantController.cs` | `Movement` extended with `HandDrive` and `HandShake`; the signal count replaced by `FeatureCount = 8`; P1's finger curl detected and counted; P1 readiness reported after calibration |
| `Assets/DigiPhant/Runtime/DigiPhantCameraPreview.cs` | Three player zones drawn and labelled; the preview box moved to a settable corner so it does not cover the plate count and the clock |
| `Assets/DigiPhant/Runtime/DigiPhantHand.cs` | Finger measurements the curl detector needs |
| `Assets/DigiPhant/Editor/DigiPhantLocomotionValidation.cs`, `DigiPhantSetup.cs` | Test frames extended to eight values |

The Unity controller rejects any packet whose length is not exactly `FeatureCount`, so `bridge.py` and the controller have to be changed together.

Everything under `Assets/StudentWork/` is ours and new: the rules, the kitchen, the display, the sound, and the editor commands that build the scene. `TeamTracking/PropTraining/` is ours too, including the prop classifier we trained.

## Our own Python

| File | What it is |
| --- | --- |
| `TeamTracking/bridge.py` | The body tracking. Our version of the starter's bridge |
| `TeamTracking/PropTraining/props.py` | P3's prop camera. Reads a prop off the webcam and sends the steady label to Unity on port 5060 |
| `TeamTracking/PropTraining/props_classifier.tflite` | The prop model we trained. Ours, so it is committed |
| `TeamTracking/PropTraining/capture_props.py` | Captures training pictures of the props |
| `TeamTracking/PropTraining/train_props_classifier.ipynb` | Trains the model |
| `TeamTracking/PropTraining/pack_props_model.py`, `zip_props.py` | Pack the trained model and the training set |
| `TeamTracking/test_performer_zones.py`, `test_trunk_gesture.py`, `PropTraining/test_props_model.py` | Offline tests, no camera needed |

Install with `TeamTracking/requirements.txt`.

## When something does not work

**The camera stops out of nowhere.** `bridge.py` ends itself when frames stop arriving, with `Camera stopped delivering frames.` Close anything else that uses the webcam and start it again.

**`Another camera bridge is already running`.** An earlier `bridge.py` still holds the port. Quit it with **Q**, or `pkill -f bridge.py`.

**Only two of the three people are picked up.** Somebody is standing on a divider, or two people are in one zone. Press **V** to see the zones, and spread out. Pressing **R** in the preview window reassigns the performers, and then the neutral pose has to be set again in Unity.

**A prop is not recognized.** The Unity console prints what the camera saw and how sure it was, so it is possible to tell a prop that was never recognized from one the rules ignored. The threshold is 0.6; `props.py --threshold` changes it.

**Unity will not compile after pulling.** A new `.cs` file also has to be listed in `Assembly-CSharp.csproj`. That file is written by Unity and is not committed, so pulling does not bring it. Reopening the project in Unity regenerates it.

**The far half of the kitchen is dark.** The kitchen lights are not saved in the scene; they are created by `Build kitchen stage`. Run that command again.

**A scripted Unity run fails with exit code 1.** The editor has the project open. Only one Unity instance can hold a project.

## Verified

- Three people in front of one camera, each in their own zone, all three inputs driving the same elephant.
- P1's finger curl through the timing bar, with the green, yellow and red results.
- P2's open-hand swing knocking a mouse away.
- P3's props recognized by the trained model and handed to the station, and the elephant climbing the chair.
- A full round played to a cleared stage, and a round lost to the clock.
- Both Unity assemblies compile with no errors.
- Offline Python tests: performer zones, the trunk gesture, and the prop model.
- Dependency install, `pip check`, and `import cv2, mediapipe`.

## Not verified

- Whether the three zones hold up with people of noticeably different heights. See [REFLECTION.md](REFLECTION.md); this is the limitation we would work on next.
- The game has not been run on Windows, or on a machine that is not Apple Silicon.
- The repository has not been cloned from scratch and set up on a second machine by following the steps above.
