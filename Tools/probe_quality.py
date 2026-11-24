"""Print visibility and presence for the shoulders, which gate performer assignment.

bridge.py accepts a body only when min(visibility, presence) of landmarks 11 and 12
reaches 0.50. This prints both numbers separately to show which one is the limit.
"""
import sys
import time
from pathlib import Path

import cv2
import mediapipe as mp
from mediapipe.tasks import python
from mediapipe.tasks.python import vision

model = Path(__file__).resolve().parent.parent / "DigiPhantStarter" / "Tracking" / "pose_landmarker_full.task"
options = vision.PoseLandmarkerOptions(
    base_options=python.BaseOptions(model_asset_path=str(model)),
    running_mode=vision.RunningMode.VIDEO, num_poses=4,
    min_pose_detection_confidence=.5, min_pose_presence_confidence=.5,
    min_tracking_confidence=.5)

camera = cv2.VideoCapture(0)
if not camera.isOpened():
    sys.exit("camera could not open")

previous = -1
deadline = time.monotonic() + float(sys.argv[1] if len(sys.argv) > 1 else 12)
last = 0.0
with vision.PoseLandmarker.create_from_options(options) as detector:
    while time.monotonic() < deadline:
        ok, frame = camera.read()
        if not ok:
            break
        rgb = cv2.cvtColor(frame, cv2.COLOR_BGR2RGB)
        stamp = max(previous + 1, time.monotonic_ns() // 1_000_000)
        previous = stamp
        result = detector.detect_for_video(mp.Image(image_format=mp.ImageFormat.SRGB, data=rgb), stamp)
        if time.monotonic() - last < .4:
            continue
        last = time.monotonic()
        if not result.pose_landmarks:
            print("no body", flush=True)
            continue
        lm = result.pose_landmarks[0]
        parts = []
        for index, name in ((11, "L shoulder"), (12, "R shoulder"), (15, "L wrist"), (16, "R wrist")):
            p = lm[index]
            parts.append(f"{name}: vis={p.visibility:.2f} pres={p.presence:.2f} y={p.y:+.2f}")
        print(" | ".join(parts), flush=True)
camera.release()
