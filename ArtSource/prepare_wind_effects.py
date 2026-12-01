"""Extract the supplied GIF losslessly and prepare three separate wind loops."""
import argparse
import json
import wave
from pathlib import Path

import numpy as np
from PIL import Image


def prepare_loop(source, destination, seconds=.25):
    with wave.open(str(source), 'rb') as audio:
        if audio.getsampwidth() != 2:
            raise ValueError('Wind recordings must use 16-bit PCM WAV.')
        rate, channels = audio.getframerate(), audio.getnchannels()
        samples = np.frombuffer(audio.readframes(audio.getnframes()), dtype='<i2').reshape(-1, channels).astype(np.float64) / 32768
    count = min(round(rate * seconds), len(samples) // 4)
    if count < 2:
        raise ValueError('Wind recording is too short to loop.')
    phase = np.linspace(0, np.pi / 2, count)[:, None]
    join = samples[-count:] * np.cos(phase) + samples[:count] * np.sin(phase)
    output = np.concatenate((samples[count:-count], join))
    output *= min(1, .98 / max(.000001, np.max(np.abs(output))))
    with wave.open(str(destination), 'wb') as audio:
        audio.setnchannels(channels); audio.setsampwidth(2); audio.setframerate(rate)
        audio.writeframes(np.rint(np.clip(output, -1, 1) * 32767).astype('<i2').tobytes())
    return dict(file=destination.name, duration=len(output) / rate,
                seam_jump=float(np.max(np.abs(output[-1] - output[0]))))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--gif', required=True, type=Path)
    for name in ('low', 'mid', 'high'):
        parser.add_argument('--' + name, required=True, type=Path)
    parser.add_argument('--frames', required=True, type=Path)
    parser.add_argument('--loops', required=True, type=Path)
    args = parser.parse_args()
    args.frames.mkdir(parents=True, exist_ok=True); args.loops.mkdir(parents=True, exist_ok=True)
    durations = []
    with Image.open(args.gif) as animation:
        for i in range(animation.n_frames):
            animation.seek(i)
            animation.convert('RGBA').save(args.frames / f'Wind_{i:02d}.png')
            durations.append(animation.info.get('duration', 50) / 1000)
    report = dict(frame_durations=durations,
                  audio=[prepare_loop(getattr(args, name), args.loops / (name + '.wav')) for name in ('low', 'mid', 'high')])
    (args.loops / 'preparation.json').write_text(json.dumps(report, indent=2))
    print(f'Prepared {len(durations)} transparent animation frames and three separate audio loops.')


if __name__ == '__main__':
    main()
