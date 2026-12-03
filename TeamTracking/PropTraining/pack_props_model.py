"""Pack the class names into the model Colab trained, so MediaPipe will load it.

This step runs here rather than in Colab because the MediaPipe that installs on
Colab's Python is missing the compiled piece its packing tool needs, while the
one in the tracking venv has it.

With no file named, it uses the newest props_unpacked*.tflite in Downloads, so
a second download that the browser renamed "props_unpacked (1).tflite" is
still the one picked up. The model it replaces is kept as
props_classifier.previous.tflite, in case the new one turns out worse.

Run with the tracking venv, from the project root:
    DigiPhantStarter/Tracking/.venv/bin/python TeamTracking/PropTraining/pack_props_model.py
"""

import argparse
import shutil
from pathlib import Path

from mediapipe.tasks.python.metadata.metadata_writers import image_classifier, metadata_writer

# Must match ShokuninGame.Prop and the order the notebook trained in.
CLASSES = ['none', 'knife', 'wasabi', 'tuna', 'tray', 'chair']
HERE = Path(__file__).parent


def newest_download():
    found = sorted((Path.home() / 'Downloads').glob('props_unpacked*.tflite'), key=lambda p: p.stat().st_mtime)
    if not found:
        raise SystemExit('No props_unpacked*.tflite in Downloads. Run the last cell of the Colab notebook first.')
    return found[-1]


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('model', type=Path, nargs='?', help='default: the newest props_unpacked*.tflite in Downloads')
    parser.add_argument('--out', type=Path, default=HERE / 'props_classifier.tflite')
    args = parser.parse_args()
    source = args.model or newest_download()
    print(f'Packing {source}')

    # Mean 0 and std 1 because the trained model rescales the pixels itself.
    writer = image_classifier.MetadataWriter.create(
        bytearray(source.read_bytes()), input_norm_mean=[0.0], input_norm_std=[1.0],
        labels=metadata_writer.Labels().add(CLASSES))
    packed, _ = writer.populate()

    if args.out.exists():
        backup = args.out.with_name(args.out.stem + '.previous.tflite')
        shutil.copy2(args.out, backup)
        print(f'Kept the old model as {backup.name}')
    args.out.write_bytes(packed)
    print(f'Wrote {args.out} ({len(packed) / 1e6:.1f} MB) with classes: {", ".join(CLASSES)}')
    print('Restart props.py so the game uses it.')


if __name__ == '__main__':
    main()
