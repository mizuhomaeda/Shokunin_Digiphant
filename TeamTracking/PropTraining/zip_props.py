"""Zip the training photos into props.zip, ready to upload to the Colab notebook.

Used instead of Finder's Compress because Finder names a second zip
"props 2.zip", which is easy to miss when uploading the old one by mistake,
and adds hidden Mac files the notebook would otherwise have to skip.

Run with the tracking venv, from the project root:
    DigiPhantStarter/Tracking/.venv/bin/python TeamTracking/PropTraining/zip_props.py
"""

import zipfile
from pathlib import Path

CLASSES = ['none', 'knife', 'wasabi', 'tuna', 'tray', 'chair']
HERE = Path(__file__).parent


def main():
    source = HERE / 'props'
    target = HERE / 'props.zip'
    counts = {}
    with zipfile.ZipFile(target, 'w', zipfile.ZIP_STORED) as z:
        for name in CLASSES:
            photos = sorted(p for p in (source / name).glob('*') if p.suffix.lower() in ('.jpg', '.jpeg', '.png'))
            counts[name] = len(photos)
            for photo in photos:
                z.write(photo, f'props/{name}/{photo.name}')

    print(f'Wrote {target}')
    for name, n in counts.items():
        note = '  <- fewer than 40, the model will be weak on this one' if n < 40 else ''
        print(f'  {name:7s} {n:4d} photos{note}')
    biggest, smallest = max(counts.values()), min(counts.values())
    if smallest and biggest > 2 * smallest:
        print('Some props have more than twice as many photos as others. '
              'The model will start guessing the big ones too often; try to even them out.')


if __name__ == '__main__':
    main()
