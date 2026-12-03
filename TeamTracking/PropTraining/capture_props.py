"""Take training photos for P3's prop classifier from the webcam the game uses.

Photos are saved as one folder per class, which is the layout MediaPipe Model
Maker reads directly. They are saved unmirrored and at full camera resolution,
because that is what bridge.py and the classifier will see during play; the
preview window alone is mirrored so the person holding the prop can aim it.

Run with the tracking venv, from the project root:
    DigiPhantStarter/Tracking/.venv/bin/python TeamTracking/PropTraining/capture_props.py

Stop bridge.py first: on macOS two programs usually cannot share one webcam.
"""

import argparse
import time
from pathlib import Path

import cv2

# These strings must match ShokuninGame.Prop, lower case. "none" is required:
# a classifier always picks one of the classes it knows, so without it the
# model would claim to see a prop when P3 is holding nothing.
CLASSES = ['none', 'knife', 'wasabi', 'tuna', 'tray', 'chair']

# A short delay before a burst starts, so the person pressing the key has time
# to step back into position with the prop.
COUNTDOWN = 3.0


def count_photos(folder):
    return sum(1 for p in folder.glob('*.jpg'))


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('--out', type=Path, default=Path(__file__).parent / 'props',
                        help='dataset folder, one subfolder per class (default: props/ next to this script)')
    parser.add_argument('--camera', type=int, default=0, help='same index you pass to bridge.py')
    parser.add_argument('--interval', type=float, default=0.3,
                        help='seconds between photos during a burst; consecutive frames that are almost '
                             'identical teach the model nothing, so do not set this too low')
    parser.add_argument('--burst', type=int, default=20, help='photos per burst')
    args = parser.parse_args()

    for name in CLASSES:
        (args.out / name).mkdir(parents=True, exist_ok=True)

    camera = cv2.VideoCapture(args.camera)
    if not camera.isOpened():
        raise SystemExit('Camera could not open. Is bridge.py still running? Otherwise try --camera 1.')

    current = 1
    burst_left = 0
    burst_starts_at = 0.0
    next_shot = 0.0
    session = time.strftime('%Y%m%d-%H%M%S')

    print('Keys: 0-5 pick the class, SPACE starts a burst, S takes one photo, Q quits.')
    try:
        while True:
            ok, frame = camera.read()
            if not ok:
                raise SystemExit('Camera stopped sending frames.')
            now = time.time()

            take = False
            if burst_left > 0 and now >= burst_starts_at and now >= next_shot:
                take = True
                burst_left -= 1
                next_shot = now + args.interval

            if take:
                folder = args.out / CLASSES[current]
                path = folder / f'{session}_{int(now * 1000)}.jpg'
                cv2.imwrite(str(path), frame, [cv2.IMWRITE_JPEG_QUALITY, 92])

            preview = cv2.flip(frame, 1)
            h, w = preview.shape[:2]
            if burst_left > 0 and now < burst_starts_at:
                status = f'GET READY {burst_starts_at - now:.1f}'
                colour = (0, 200, 255)
            elif burst_left > 0:
                status = f'CAPTURING  {burst_left} left'
                colour = (0, 0, 255)
            else:
                status = 'idle - SPACE to start a burst'
                colour = (200, 200, 200)

            cv2.rectangle(preview, (0, 0), (w, 90), (0, 0, 0), -1)
            cv2.putText(preview, f'class: {CLASSES[current].upper()}', (16, 36),
                        cv2.FONT_HERSHEY_SIMPLEX, 1.0, (255, 255, 255), 2)
            cv2.putText(preview, status, (16, 74), cv2.FONT_HERSHEY_SIMPLEX, 0.8, colour, 2)
            counts = '  '.join(f'{i}:{n} {count_photos(args.out / n)}' for i, n in enumerate(CLASSES))
            cv2.putText(preview, counts, (16, h - 16), cv2.FONT_HERSHEY_SIMPLEX, 0.55, (255, 255, 255), 2)
            if take:
                cv2.rectangle(preview, (0, 0), (w - 1, h - 1), (255, 255, 255), 8)

            cv2.imshow('Prop capture (preview mirrored, photos are not)', preview)
            key = cv2.waitKey(1) & 0xFF
            if key in (ord('q'), 27):
                break
            if ord('0') <= key <= ord('5'):
                current = key - ord('0')
                burst_left = 0
            elif key == ord(' '):
                if burst_left > 0:
                    burst_left = 0
                else:
                    burst_left = args.burst
                    burst_starts_at = now + COUNTDOWN
                    next_shot = burst_starts_at
            elif key == ord('s'):
                burst_left, burst_starts_at, next_shot = 1, now, now
    finally:
        camera.release()
        cv2.destroyAllWindows()

    print('\nPhotos per class:')
    for name in CLASSES:
        print(f'  {name:7s} {count_photos(args.out / name)}')


if __name__ == '__main__':
    main()
