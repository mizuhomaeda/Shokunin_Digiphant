# TeamTracking

Our own changes to the tracking bridge. The starter repository is cloned
separately as `DigiPhantStarter/` and is not part of this repository, so the
files we changed inside it live here instead.

`bridge.py` runs the body and hand models from the same webcam frames. It
sends the existing eight movement values plus optional hand data for each
performer. Each matched left or right hand carries 21 image landmarks,
hand-local landmarks in metres when available, and open-palm, fist, pinch,
and swipe readings. The webcam preview draws the fingers and labels hands
with their performer slot and side.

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

## Read hands in Unity

With `using DigiPhant;`, read from the scene's `DigiPhantController`:

```csharp
if (controller.TryGetHand(1, HandSide.Right, out var hand))
{
    Vector3 tip = hand.GetImageLandmark(HandLandmark.IndexTip);
    Vector3 bend = hand.GetFingerBendDegrees(HandFinger.Index);
    bool pinching = hand.IsPinching;
}
```

Performer slots start at one. Left and right refer to the performer. Image
coordinates are unmirrored, with X to the right and Y down.
`TryGetWorldLandmark` returns MediaPipe's hand-local coordinates when present.
`IsOpenPalm`, `IsClosedFist`, and `IsPinching` describe the current frame.
For a one-time swipe action, track the last `SwipeId` you handled for that
performer and hand. The same short-lived event appears in multiple frames.

Raw hand data is available during neutral calibration. The existing kitchen
swat still uses the calibrated performer-level swipe event.

## If you change the bridge

Edit it in `DigiPhantStarter/Tracking/bridge.py` as usual, test it, then copy it
back here and push, so the others get the same version:

```sh
cp DigiPhantStarter/Tracking/bridge.py TeamTracking/bridge.py
```
