# Training P3's prop recogniser

P3 holds up a printed picture of a knife, wasabi, tuna, a tray or a chair, and
the game needs to know which one. These tools teach a small MediaPipe model to
tell them apart, and `props.py` feeds its answer into the game.

Every command below is typed into the **Terminal** app (Cmd+Space, type
"Terminal"), starting from the Unity project folder. Run this first in every
new Terminal window:

```bash
cd "/Users/viviennelu/Projects/tdf2/Digital Twin/Shokunin_Digiphant"
```

## Retraining, step by step

Your earlier photos are never deleted. Each round adds to them, and the model
is retrained from all of them.

### 1. Take more photos

Stop `props.py` and `bridge.py` first (click their Terminal window and press
Ctrl+C), because only one program can open the camera to take photos.

```bash
DigiPhantStarter/Tracking/.venv/bin/python TeamTracking/PropTraining/capture_props.py
```

- Press `0` to `5` to pick the prop: `0 none, 1 knife, 2 wasabi, 3 tuna, 4 tray, 5 chair`.
- Press `SPACE` for a burst: 3 seconds to get into place, then 20 photos.
  Move the printout slowly while it shoots. `SPACE` again stops early.
- `S` takes a single photo. `Q` quits and prints how many photos each prop has.

Add photos only where the model went wrong. If it confuses two props, add
photos of both. If it sees a prop when nobody holds one, add `none` photos.
Shoot in the room you will play in, at the playing distance, with other
people in the frame.

A wrong photo hurts. If you photographed the tuna while `2` was selected, open
`TeamTracking/PropTraining/props/wasabi` in Finder and delete it.

### 2. Zip the photos

```bash
DigiPhantStarter/Tracking/.venv/bin/python TeamTracking/PropTraining/zip_props.py
```

This writes `TeamTracking/PropTraining/props.zip`, replacing the old one, and
warns if any prop has too few photos.

### 3. Train in Google Colab

1. Go to colab.research.google.com.
2. **File > Upload notebook**, and pick
   `TeamTracking/PropTraining/train_props_classifier.ipynb`.
3. **Runtime > Run all**. If it says no GPU is available, click **Connect**
   anyway; it is just slower.
4. Under step 1, click **Choose Files** and pick `props.zip`. The notebook
   waits there until you do.
5. Wait. Training prints one `Epoch` line per round, up to 15.
6. Step 3 prints a table: each row is what a photo really was, each column is
   what the model said. Large numbers off the diagonal are the props it
   confuses, which is where the next photos should go.
7. `props_unpacked.tflite` downloads into your Downloads folder.

### 4. Pack the model

```bash
DigiPhantStarter/Tracking/.venv/bin/python TeamTracking/PropTraining/pack_props_model.py
```

It finds the newest download by itself, writes `props_classifier.tflite` into
this folder, and keeps the one it replaced as `props_classifier.previous.tflite`.

### 5. Try it, and play

Check it on its own first:

```bash
DigiPhantStarter/Tracking/.venv/bin/python TeamTracking/PropTraining/test_props_model.py
```

Then press Play in Unity. Unity starts `bridge.py` and `props.py` by itself,
hidden, and stops them again when Play stops. This needs Unity to have camera
permission: System Settings > Privacy & Security > Camera > Unity, then
restart Unity. The Console shows `[Shokunin] Prop camera connected`.

If Unity cannot get the camera, start both from Terminal instead, each in its
own window, before pressing Play. Unity sees they are already running and
leaves them alone.

```bash
cd DigiPhantStarter/Tracking && .venv/bin/python bridge.py --people 3
```

```bash
DigiPhantStarter/Tracking/.venv/bin/python TeamTracking/PropTraining/props.py
```

Nothing in Unity changes when the model changes. Stopping and starting Play
picks up the new one.

If the new model is worse, put the old one back:

```bash
cp TeamTracking/PropTraining/props_classifier.previous.tflite TeamTracking/PropTraining/props_classifier.tflite
```

## Tuning without retraining

`props.py` and `test_props_model.py` take two settings:

- `--threshold 0.8` makes it more careful: anything less than 80% sure counts
  as `none`. The default is 0.7.
- `--frames 10` waits for 10 matching frames in a row before telling the game.
  The default is 6. Steadier, but slower to react.

If the model is mostly right but flickers, try these before taking more photos.

## Why it is done this way

- **Colab does the training** because installing TensorFlow on a Mac is a
  fight. The notebook only uses TensorFlow, which Colab already has.
  `mediapipe-model-maker` is not used, because it no longer installs on
  Colab's Python.
- **Packing happens on the Mac** because the MediaPipe that installs on
  Colab is missing the piece that writes the class names into the file.
- **Port 5060.** `bridge.py` already uses 5055, 5056 and 5057.
- **Photos stay on your computer.** They show people's faces, so `props/` and
  `props.zip` are never pushed to GitHub. Only the trained model is shared.

## In Unity

`ShokuninPropInput` attaches itself to the game when Play starts, listens on
port 5060, and calls `game.HoldProp`. `ShokuninPropCamera` starts `props.py`
hidden when Play starts, unless it is already running, and stops it after. The Console shows
`[Shokunin] Prop camera connected` once `props.py` is running. When `props.py`
is not running, the test panel holds the right prop up by itself, as before.

`ShokuninChairClimb` draws the elephant climbing onto a red wooden chair
whenever the rules put it on the chair, whether from the chair printout or the
`C` key.
