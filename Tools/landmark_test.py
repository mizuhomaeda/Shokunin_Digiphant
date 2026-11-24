"""Inspect what MediaPipe Pose Landmarker can actually read from the webcam.

This is a learning/diagnostic tool, not part of the DigiPhant runtime.
It shows all 33 pose landmarks with their coordinates and visibility so we can
decide which signals are reliable enough to drive the elephant.

Usage (from the Unity project root):
    DigiPhantStarter/Tracking/.venv/bin/python Tools/landmark_test.py

Keys: Q = quit, S = write the current frame's values to Tools/landmark_sample.csv
"""

import argparse
import csv
import sys
import time
from pathlib import Path

import cv2
import mediapipe as mp
from mediapipe.tasks import python
from mediapipe.tasks.python import vision

# The 33 pose landmarks, in MediaPipe's own index order.
# Japanese labels are here so the live table is readable at a glance.
LANDMARKS = [
    ("nose", "鼻"),
    ("left_eye_inner", "左目（内側）"),
    ("left_eye", "左目"),
    ("left_eye_outer", "左目（外側）"),
    ("right_eye_inner", "右目（内側）"),
    ("right_eye", "右目"),
    ("right_eye_outer", "右目（外側）"),
    ("left_ear", "左耳"),
    ("right_ear", "右耳"),
    ("mouth_left", "口（左）"),
    ("mouth_right", "口（右）"),
    ("left_shoulder", "左肩"),
    ("right_shoulder", "右肩"),
    ("left_elbow", "左ひじ"),
    ("right_elbow", "右ひじ"),
    ("left_wrist", "左手首"),
    ("right_wrist", "右手首"),
    ("left_pinky", "左小指"),
    ("right_pinky", "右小指"),
    ("left_index", "左人差し指"),
    ("right_index", "右人差し指"),
    ("left_thumb", "左親指"),
    ("right_thumb", "右親指"),
    ("left_hip", "左腰"),
    ("right_hip", "右腰"),
    ("left_knee", "左ひざ"),
    ("right_knee", "右ひざ"),
    ("left_ankle", "左足首"),
    ("right_ankle", "右足首"),
    ("left_heel", "左かかと"),
    ("right_heel", "右かかと"),
    ("left_foot_index", "左つま先"),
    ("right_foot_index", "右つま先"),
]

# Groups used for the summary line at the bottom of the table.
GROUPS = {
    "顔": range(0, 11),
    "腕と手": list(range(11, 23)),
    "胴": [11, 12, 23, 24],
    "脚と足": range(23, 33),
}

VISIBLE_THRESHOLD = 0.5


def parse_args() -> argparse.Namespace:
    here = Path(__file__).resolve().parent
    default_model = here.parent / "DigiPhantStarter" / "Tracking" / "pose_landmarker_full.task"
    parser = argparse.ArgumentParser(description="Show all 33 MediaPipe pose landmarks live.")
    parser.add_argument("--camera", type=int, default=0, help="Camera index (try 1 if the wrong camera opens)")
    parser.add_argument("--model", type=Path, default=default_model, help="Path to pose_landmarker_full.task")
    parser.add_argument("--refresh", type=float, default=1.0, help="Seconds between console table redraws")
    return parser.parse_args()


def bar(value: float, width: int = 10) -> str:
    """Draw a small text bar for a 0..1 value."""
    filled = max(0, min(width, round(value * width)))
    return "#" * filled + "." * (width - filled)


def draw_table(landmarks, fps: float) -> None:
    """Redraw the console table in place."""
    lines = []
    lines.append("\033[H\033[J")  # move cursor home and clear screen
    lines.append(f"MediaPipe Pose Landmarker — 33点のライブ表示   ({fps:4.1f} fps)")
    lines.append("")
    if landmarks is None:
        lines.append("  体が検出されていません。カメラの前に立ってください。")
        print("\n".join(lines), flush=True)
        return

    lines.append("  #  部位                 x      y      z      見えやすさ")
    lines.append("  " + "-" * 62)
    for index, (name_en, name_ja) in enumerate(LANDMARKS):
        point = landmarks[index]
        visibility = getattr(point, "visibility", 0.0)
        mark = "*" if visibility >= VISIBLE_THRESHOLD else " "
        lines.append(
            f" {mark}{index:2d} {name_ja:<12s} {point.x:6.2f} {point.y:6.2f} {point.z:6.2f}  "
            f"{visibility:4.2f} {bar(visibility)}"
        )

    lines.append("  " + "-" * 62)
    summary = []
    for label, indices in GROUPS.items():
        values = [getattr(landmarks[i], "visibility", 0.0) for i in indices]
        average = sum(values) / len(values)
        summary.append(f"{label} {average:4.2f}")
    lines.append("  グループ別の平均: " + "   ".join(summary))
    reliable = sum(
        1 for i in range(len(LANDMARKS)) if getattr(landmarks[i], "visibility", 0.0) >= VISIBLE_THRESHOLD
    )
    lines.append(f"  信頼できる点: {reliable} / {len(LANDMARKS)}    （* の付いた行が信頼できる点）")
    lines.append("")
    lines.append("  Q = 終了   S = いまの値をCSVに保存")
    print("\n".join(lines), flush=True)


def save_sample(landmarks, path: Path) -> None:
    """Write one frame's landmarks to a CSV file for later inspection."""
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("w", newline="", encoding="utf-8") as handle:
        writer = csv.writer(handle)
        writer.writerow(["index", "name_en", "name_ja", "x", "y", "z", "visibility"])
        for index, (name_en, name_ja) in enumerate(LANDMARKS):
            point = landmarks[index]
            writer.writerow(
                [
                    index,
                    name_en,
                    name_ja,
                    f"{point.x:.4f}",
                    f"{point.y:.4f}",
                    f"{point.z:.4f}",
                    f"{getattr(point, 'visibility', 0.0):.4f}",
                ]
            )


def draw_overlay(frame, landmarks) -> None:
    """Draw numbered dots on the preview so each index is identifiable."""
    height, width = frame.shape[:2]
    for index, point in enumerate(landmarks):
        visibility = getattr(point, "visibility", 0.0)
        x = int(point.x * width)
        y = int(point.y * height)
        colour = (0, 220, 0) if visibility >= VISIBLE_THRESHOLD else (0, 0, 220)
        cv2.circle(frame, (x, y), 4, colour, -1)
        cv2.putText(frame, str(index), (x + 6, y - 6), cv2.FONT_HERSHEY_SIMPLEX, 0.35, colour, 1, cv2.LINE_AA)


def main() -> int:
    args = parse_args()
    if not args.model.exists():
        print(f"モデルが見つかりません: {args.model}", file=sys.stderr)
        return 1

    options = vision.PoseLandmarkerOptions(
        base_options=python.BaseOptions(model_asset_path=str(args.model)),
        running_mode=vision.RunningMode.VIDEO,
        num_poses=1,
        min_pose_detection_confidence=0.5,
        min_pose_presence_confidence=0.5,
    )

    camera = cv2.VideoCapture(args.camera)
    if not camera.isOpened():
        print("カメラを開けませんでした。許可を確認するか --camera 1 を試してください。", file=sys.stderr)
        return 1

    sample_path = Path(__file__).resolve().parent / "landmark_sample.csv"
    previous_timestamp = -1
    last_draw = 0.0
    frame_times: list[float] = []

    try:
        with vision.PoseLandmarker.create_from_options(options) as detector:
            while True:
                ok, frame = camera.read()
                if not ok:
                    print("カメラからの読み取りに失敗しました。", file=sys.stderr)
                    break

                now = time.monotonic()
                frame_times.append(now)
                frame_times = [t for t in frame_times if now - t < 1.0]

                rgb = cv2.cvtColor(frame, cv2.COLOR_BGR2RGB)
                timestamp = max(previous_timestamp + 1, time.monotonic_ns() // 1_000_000)
                previous_timestamp = timestamp
                result = detector.detect_for_video(
                    mp.Image(image_format=mp.ImageFormat.SRGB, data=rgb), timestamp
                )

                landmarks = result.pose_landmarks[0] if result.pose_landmarks else None
                if landmarks is not None:
                    draw_overlay(frame, landmarks)

                if now - last_draw >= args.refresh:
                    draw_table(landmarks, len(frame_times))
                    last_draw = now

                cv2.imshow("landmark test (Q to quit)", frame)
                key = cv2.waitKey(1) & 0xFF
                if key in (ord("q"), ord("Q"), 27):
                    break
                if key in (ord("s"), ord("S")) and landmarks is not None:
                    save_sample(landmarks, sample_path)
    finally:
        camera.release()
        cv2.destroyAllWindows()

    print(f"\n終了しました。保存した場合のCSV: {sample_path}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
