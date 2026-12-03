"""Try a trained prop classifier live on the webcam, before it goes near Unity.

Shows the model's best guess and its confidence on every frame, and the label
the game would actually act on after the same smoothing props.py is meant to
use. If the raw guess flickers but the steady label holds, the model is usable.

Run with the tracking venv, from the project root:
    DigiPhantStarter/Tracking/.venv/bin/python TeamTracking/PropTraining/test_props_model.py

Stop bridge.py first: on macOS two programs usually cannot share one webcam.
"""

import argparse
import time
from pathlib import Path

import cv2
import mediapipe as mp
from mediapipe.tasks import python
from mediapipe.tasks.python import vision


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('--model', type=Path, default=Path(__file__).parent / 'props_classifier.tflite')
    parser.add_argument('--camera', type=int, default=0)
    parser.add_argument('--threshold', type=float, default=0.6,
                        help='guesses below this confidence are treated as none')
    parser.add_argument('--frames', type=int, default=6,
                        help='how many frames in a row a label must win before it counts; '
                             'without this the elephant would twitch whenever the model hesitates')
    args = parser.parse_args()

    if not args.model.exists():
        raise SystemExit(f'No model at {args.model}. Download it from the Colab notebook first.')

    options = vision.ImageClassifierOptions(
        base_options=python.BaseOptions(model_asset_path=str(args.model)),
        running_mode=vision.RunningMode.VIDEO,
        max_results=3)

    camera = cv2.VideoCapture(args.camera)
    if not camera.isOpened():
        raise SystemExit('Camera could not open. Is bridge.py still running? Otherwise try --camera 1.')

    steady = 'none'
    candidate, streak = 'none', 0
    start = time.monotonic()
    last_ms = -1

    with vision.ImageClassifier.create_from_options(options) as classifier:
        try:
            while True:
                ok, frame = camera.read()
                if not ok:
                    raise SystemExit('Camera stopped sending frames.')

                # VIDEO mode rejects a timestamp that does not increase.
                ms = max(int((time.monotonic() - start) * 1000), last_ms + 1)
                last_ms = ms
                rgb = cv2.cvtColor(frame, cv2.COLOR_BGR2RGB)
                result = classifier.classify_for_video(mp.Image(image_format=mp.ImageFormat.SRGB, data=rgb), ms)
                top = result.classifications[0].categories

                guess = top[0].category_name if top and top[0].score >= args.threshold else 'none'
                if guess == candidate:
                    streak += 1
                else:
                    candidate, streak = guess, 1
                if streak >= args.frames and candidate != steady:
                    steady = candidate
                    print(f'{time.strftime("%H:%M:%S")}  now holding: {steady}')

                preview = cv2.flip(frame, 1)
                cv2.rectangle(preview, (0, 0), (preview.shape[1], 40 + 30 * len(top)), (0, 0, 0), -1)
                cv2.putText(preview, f'GAME SEES: {steady.upper()}', (16, 32),
                            cv2.FONT_HERSHEY_SIMPLEX, 1.0, (0, 255, 0), 2)
                for i, c in enumerate(top):
                    cv2.putText(preview, f'{c.category_name:7s} {c.score:.2f}', (16, 64 + 30 * i),
                                cv2.FONT_HERSHEY_SIMPLEX, 0.7, (255, 255, 255), 2)
                cv2.imshow('Prop model test (mirrored)', preview)
                if cv2.waitKey(1) & 0xFF in (ord('q'), 27):
                    break
        finally:
            camera.release()
            cv2.destroyAllWindows()


if __name__ == '__main__':
    main()
