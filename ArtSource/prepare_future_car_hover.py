"""Extract the supplied hover GIF into consistently cropped transparent sprites."""
import argparse
import json
import shutil
from pathlib import Path
from PIL import Image


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--source', type=Path, required=True)
    parser.add_argument('--original', type=Path, required=True)
    parser.add_argument('--frames', type=Path, required=True)
    args = parser.parse_args()
    args.original.parent.mkdir(parents=True, exist_ok=True)
    args.frames.mkdir(parents=True, exist_ok=True)
    if args.source.resolve() != args.original.resolve():
        shutil.copy2(args.source, args.original)
    frames, durations = [], []
    with Image.open(args.source) as animation:
        for i in range(animation.n_frames):
            animation.seek(i)
            frames.append(animation.convert('RGBA'))
            durations.append(animation.info.get('duration', 40) / 1000)
    visible = [frame.getbbox() for frame in frames if frame.getbbox() is not None]
    crop = (min(b[0] for b in visible), min(b[1] for b in visible), max(b[2] for b in visible), max(b[3] for b in visible))
    for i, frame in enumerate(frames):
        frame.crop(crop).save(args.frames / f'Hover_{i:02d}.png')
    report = dict(frames=len(frames), crop=crop, frame_durations=durations,
                  playback='Frames remain in source order; Reverse Playback is enabled on FutureCarHoverVisuals.')
    (args.original.parent / 'preparation.json').write_text(json.dumps(report, indent=2))
    print(f'Prepared {len(frames)} transparent frames at {crop[2] - crop[0]} x {crop[3] - crop[1]}.')


if __name__ == '__main__':
    main()
