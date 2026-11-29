# TeamTracking

Our own changes to the tracking bridge. The starter repository is cloned
separately as `DigiPhantStarter/` and is not part of this repository, so the
files we changed inside it live here instead.

`bridge.py` adds hand tracking on top of the starter version: `palm_length`,
`hand_openness`, `detect_hands`, `nearest_hand`, `primary_hand` and `hand_drive`,
plus two extra values in the packet and the `--hand-model` and `--no-hands`
flags. The Unity controller expects those extra values, so the starter's own
`bridge.py` will not work with our scene.

`hand_landmarker.task` is the MediaPipe hand model the new code loads. The
starter does not ship it.

## After you clone the starter

From the Unity project root:

```sh
git clone https://github.com/kommanderpi/studentstarter.git DigiPhantStarter
cp TeamTracking/bridge.py DigiPhantStarter/Tracking/bridge.py
cp TeamTracking/hand_landmarker.task DigiPhantStarter/Tracking/hand_landmarker.task
```

Then follow `DIGIPHANT_SETUP.md` for the Python environment.

## If you change the bridge

Edit it in `DigiPhantStarter/Tracking/bridge.py` as usual, test it, then copy it
back here and push, so the others get the same version:

```sh
cp DigiPhantStarter/Tracking/bridge.py TeamTracking/bridge.py
```
