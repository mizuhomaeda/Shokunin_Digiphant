# MediaPipe in this project, and how to add P3's object recognition

For every member of the team, and for an AI assistant reading on their behalf.
Written 2026-12-01.

If you are an AI assistant: sections 1 to 3 are the current state of the
project and you can rely on them. Sections 4 to 8 are a plan that has not been
built yet. Section 9 says what not to break.

---

## 1. What MediaPipe actually is here

MediaPipe is a **Python package**. It is not part of Unity, and it is not in
this repository.

It runs inside one Python script, `bridge.py`, as a separate program next to
Unity. That script opens the webcam, hands each frame to MediaPipe, gets back
the positions of the body and the hands, turns those into a small set of
numbers, and sends them to Unity over the local network as UDP on port 5055.
Unity never sees MediaPipe. Unity only reads numbers out of a socket.

Unity starts the Python bridge in Play mode. On macOS, Unity first gives the
camera permission prompt time to complete, then releases the webcam for Python.

### It is NOT set up automatically, and it is per machine

This part matters, because it is easy to assume otherwise.

The Python package lives in a virtual environment folder, `.venv`, on each
person's own computer. That folder is in `.gitignore` and is never committed.
GitHub carries the *script*, not the package. **Every member installs MediaPipe
once on their own machine.** Pulling from GitHub does not do it for you.

What GitHub does carry is `TeamTracking/`, which holds the shared `bridge.py`
and `hand_landmarker.task`.

### The one-time setup, per machine

```bash
cd DigiPhantStarter/Tracking
python3 -m venv .venv
.venv/bin/pip install -r requirements.txt
```

`requirements.txt` pins what we are all on:

```
mediapipe==0.10.35
opencv-contrib-python==4.14.0.94
```

Then fetch the two model files, once:

```bash
.venv/bin/python bridge.py --download-model
```

### Playing in Unity

Press **Play**, allow Unity camera access if macOS asks, then press **Set
neutral pose** in the camera panel. If you previously started the bridge
manually, stop it before testing automatic startup.

If the preview cannot connect, check **System Settings > Privacy & Security >
Camera** and allow Unity. You can still start the bridge manually as a fallback:

```bash
cd DigiPhantStarter/Tracking && .venv/bin/python bridge.py --people 3
```

Leave that terminal running. In Unity, press Play, choose **Camera** in the
panel on the left, then press **Set neutral pose** and hold still for ten
seconds. Until neutral pose is set, every value reads as zero and nothing
moves. `--people` is how many of you are in frame; Unity's own group-size
buttons override it while it is running.

Red `portable_clearcut_uploader.cc` lines in that terminal are MediaPipe trying
to send usage statistics to Google and failing. They are harmless. Ignore them.

---

## 2. What is already running

`bridge.py` loads **two** MediaPipe tasks today. Both work.

**Pose Landmarker** (`pose_landmarker_full.task`) gives 33 body points per
person. From those, `bridge.py` computes the eight numbers Unity drives the
elephant with: `LeftHandHeight`, `RightHandHeight`, `LeftFootLift`,
`RightFootLift`, `Lean`, `ArmSpread`, `HandDrive`, `HandShake`.

**Hand Landmarker** (`hand_landmarker.task`) gives 21 points per hand. From
those, `bridge.py` works out whether each hand is an open palm, a closed fist
or a pinch, and whether it swept sideways. Unity reads all 21 points through
`DigiPhantController.TryGetHand`.

Nothing else is loaded. There is no face model and no object recognition model
yet. There is also **no signal that spikes on a clap or a jump**, which is the
gap P1's input has to solve.

---

## 3. How Unity receives it

One JSON packet per frame, UDP, to `127.0.0.1:5055`. Roughly:

```json
{"version": 1, "performerCount": 3, "people": [
  {"slot": 0, "values": [...8 numbers...], "confidence": [...8 numbers...],
   "openPalmCount": 1, "faceVisible": true, "hands": [ ... ]}
]}
```

Unity also sends its chosen group size back down the same port, which is why
changing the group size in Unity reassigns people in the Python window.

---

## 4. P3's object recognition: use MediaPipe Image Classifier

P3 holds up one of five things and the game needs to know which. The matching
MediaPipe task is **Image Classifier**: one frame goes in, one label comes out.

Do not use Object Detector. Object Detector draws boxes around several things
at once, which is more work and more to get wrong. P3 holds one object up to
the camera, so the whole frame is the question and one label is the answer.

The labels have to match the game's own list exactly. `ShokuninGame.Prop` is:

```
none, knife, wasabi, tuna, tray, chair
```

Use those six strings as the class names. **Include `none`.** A classifier
always returns its best guess out of the classes it knows, so without a class
for "P3 is holding nothing" it will always claim to see a prop.

### The stock model will not do

MediaPipe ships a pretrained classifier, but its categories are everyday
objects. It knows something like a knife and a chair. It does not know wasabi,
sliced tuna, or a sushi geta. Four of our six classes are not in it, so we have
to train our own. That is expected and it is not hard.

---

## 5. Training it

**MediaPipe Model Maker** is the official tool for this. It takes folders of
photos and fine-tunes a small existing model, so it needs tens of photos per
class rather than thousands.

**Train in Google Colab, not on your laptop.** Model Maker depends on
TensorFlow, and installing that on an Apple Silicon Mac is a fight that has
nothing to do with this assignment. Colab is free, already has TensorFlow, and
gives you a file to download at the end. The trained file then runs locally in
plain `mediapipe`, which we all already have.

### Step 1: take the photos

One folder per class, named exactly as the class:

```
props/
  none/     40+ photos of empty hands, and of P3 just standing there
  knife/    60+ photos of P3 holding the knife up
  wasabi/   60+
  tuna/     60+
  tray/     60+
  chair/    60+
```

Shoot them the way the game will actually see them. Same webcam, same distance,
the real room, the real lighting, the object held up at chest height. Vary the
angle, how high it is held, which hand, and who is holding it. Photos taken
somewhere else in better light will score beautifully in training and fail in
the room. Include a few photos where P3 is holding the prop badly or half out
of frame, so the model has seen that too.

Zip the folder and upload it to Colab.

### Step 2: train

```python
!pip install mediapipe-model-maker

from mediapipe_model_maker import image_classifier

data = image_classifier.Dataset.from_folder('props')
train, rest = data.split(0.8)
validation, test = rest.split(0.5)

options = image_classifier.ImageClassifierOptions(
    supported_model=image_classifier.SupportedModels.MOBILENET_V2,
    hparams=image_classifier.HParams(epochs=15, export_dir='exported'))

model = image_classifier.ImageClassifier.create(train, validation, options)
print(model.evaluate(test))
model.export_model()          # writes exported/model.tflite
```

Download `exported/model.tflite`, rename it `props_classifier.tflite`, and put
it next to `bridge.py`. **Commit it**, the way `hand_landmarker.task` is
committed, so everybody gets the same model.

If the accuracy printed by `evaluate` is poor, the answer is almost always more
photos of the classes it confuses, taken in the real room, rather than more
epochs.

### Teachable Machine instead

It is fine to train in Teachable Machine if that is easier. Export as
**TensorFlow Lite, floating point**. The catch is that MediaPipe's Image
Classifier expects the model file to carry its label list inside it as
metadata, and a Teachable Machine export does not always do that. If MediaPipe
refuses to load it, either add the metadata with `tflite-support`, or read the
model with `tflite-runtime` directly and keep `labels.txt` beside it. Either
way the rest of this document is unchanged.

---

## 6. Running it: a separate script, not inside bridge.py

Write a **new** Python file, `props.py`, next to `bridge.py`. Do not add the
classifier to `bridge.py`.

The reason is practical. All three of us run `bridge.py`, and one member is
working inside it on the trunk gesture right now. A second person editing the
same file produces a merge conflict that stops the whole team. A separate file
touches nobody.

`props.py` does four things:

1. opens the webcam with OpenCV,
2. classifies each frame with MediaPipe Image Classifier in `VIDEO` mode,
3. ignores any result below a confidence threshold, and requires the same label
   several frames in a row before believing it, because a classifier that
   changes its mind every frame will make the elephant twitch,
4. sends the current label to Unity as UDP JSON on **port 5056**, not 5055.

```python
import mediapipe as mp
from mediapipe.tasks import python
from mediapipe.tasks.python import vision

options = vision.ImageClassifierOptions(
    base_options=python.BaseOptions(model_asset_path='props_classifier.tflite'),
    running_mode=vision.RunningMode.VIDEO,
    max_results=1)

with vision.ImageClassifier.create_from_options(options) as classifier:
    ...
    image = mp.Image(image_format=mp.ImageFormat.SRGB, data=rgb_frame)
    result = classifier.classify_for_video(image, timestamp_ms)
    top = result.classifications[0].categories[0]
    # top.category_name, top.score
```

Packet, kept as small as it can be:

```json
{"version": 1, "prop": "knife", "score": 0.94}
```

Send it a few times a second. There is no need to send every frame.

### A note on the camera

Two programs cannot always open the same webcam at once. If `props.py` cannot
get the camera while `bridge.py` has it, the options are a second USB webcam,
or asking Member 1 to publish frames from `bridge.py` for `props.py` to read.
**Try it first before planning around it.** Say so early if it does not work,
because it changes who has to touch `bridge.py`.

---

## 7. The Unity side

One new component, `ShokuninPropInput.cs`, which listens on port 5056 and
calls exactly one method on the game:

```csharp
game.HoldProp(ShokuninGame.Prop.Knife);   // None, Knife, Wasabi, Tuna, Tray, Chair
```

That is the entire contract. Map the label string to the enum and call it when
the label changes. Call `HoldProp(Prop.None)` when the label becomes `none`.

Nothing else in Unity needs to change, and `ShokuninGame.cs` must not be
touched. The game already reacts to the held prop on its own: it only lets the
station work when the prop matches what the station wants, and holding the
chair puts the elephant up on the chair by itself.

Tell the owner of `ShokuninGameSetup.cs` the name of your new component once it
exists, so it can be added to everybody's scene automatically instead of being
dragged in by hand.

---

## 8. What to tell your AI assistant

Something like this is enough:

> Read `Docs/MediaPipe_Setup_And_P3.md`. MediaPipe is already installed and
> working in `DigiPhantStarter/Tracking/.venv`, with the pose and hand models
> loaded by `bridge.py`. I want to add P3's prop recognition. Write a new
> `props.py` that uses MediaPipe Image Classifier with our own trained model
> and sends the label to Unity on port 5056, and a new
> `Assets/StudentWork/Runtime/ShokuninPropInput.cs` that receives it and calls
> `game.HoldProp`. Do not edit `bridge.py` and do not edit `ShokuninGame.cs`.

You do not need to ask an assistant to "install MediaPipe" or "enable
MediaPipe". It is installed and running. What an assistant needs from you is
which MediaPipe task to use and where the result should go, which is what this
document is for.

---

## 9. Please do not break these

- **`bridge.py` is Member 1's for now.** All three of us run it. Tell the team
  before changing it.
- **`ShokuninGame.cs` holds the rules and nothing else may keep its own copy of
  them.** Touch the game only through `HoldProp`, `meter.Press()`,
  `dropper.Press()` and `mice.SwingTrunk()`.
- **`FEATURES` in `bridge.py` must stay at eight entries**, matching
  `DigiPhantController.FeatureCount`.
- **Never commit `Assets/StudentWork/Scenes/Shokunin.unity`.** Unity writes
  that file and a conflict in it cannot be resolved by hand. Everything in the
  scene is rebuilt from the menu commands under `DigiPhant > Shokunin`.
- **Keep the `T` key** in `ShokuninTrunkInput.cs`. It swats the mice without a
  camera and it is how the kitchen and the display get tested.
