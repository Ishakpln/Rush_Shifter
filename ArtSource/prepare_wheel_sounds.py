"""Prepare the supplied tire recordings for continuous playback.

Run: python ArtSource/prepare_wheel_sounds.py
Requires NumPy and SciPy. Raw recordings and existing Unity metadata stay intact.
Outputs mono, 44.1 kHz PCM loops without codec padding at the loop boundary.
"""
from pathlib import Path
import json
import warnings

import numpy as np
from scipy.io import wavfile
from scipy.ndimage import gaussian_filter1d
from scipy.signal import butter, sosfiltfilt

ROOT = Path(__file__).resolve().parents[1]
SOURCES = ROOT / "Assets/AudioFX/Surfaces"
OUTPUT = SOURCES / "Loops"
RATE = 44100


def read(path):
    with warnings.catch_warnings():
        warnings.simplefilter("ignore", wavfile.WavFileWarning)
        rate, pcm = wavfile.read(path)
    if rate != RATE:
        raise ValueError(f"Expected {RATE} Hz: {path}")
    x = pcm.astype(np.float64) / (np.iinfo(pcm.dtype).max if pcm.dtype.kind == "i" else 1)
    if x.ndim == 2:
        x = x.mean(axis=1)
    # Remove DC, low rumble and excessive top-end hiss, preserving tire texture.
    return sosfiltfilt(butter(2, [65, 10500], fs=RATE, btype="bandpass", output="sos"), x)


def level(x, target=.09):
    envelope = np.sqrt(gaussian_filter1d(x * x, RATE * .12) + 1e-10)
    # Gentle gain riding, not aggressive flattening of individual crunches.
    return x * np.clip(target / envelope, .5, 3)


def join(a, b, seconds=.16):
    n = min(round(seconds * RATE), len(a) // 3, len(b) // 3)
    t = np.linspace(0, np.pi / 2, n)
    return np.concatenate((a[:-n], a[-n:] * np.cos(t) + b[:n] * np.sin(t), b[n:]))


def close_loop(x, seconds=.3):
    n = min(round(seconds * RATE), len(x) // 4)
    t = np.linspace(0, np.pi / 2, n)
    # Wrap the tail into the head; the new seam lies inside uninterrupted audio.
    return np.concatenate((x[-n:] * np.cos(t) + x[:n] * np.sin(t), x[n:-n]))


def screech():
    result = None
    for index in range(1, 5):
        x = read(SOURCES / f"Asphalt/screech{index}.wav")
        envelope = np.sqrt(gaussian_filter1d(x * x, RATE * .025))
        active = np.flatnonzero(envelope > envelope.max() * .32)
        # Strip silence, attack and fading tails before blending all four takes.
        x = level(x[active[0]:active[-1] + 1])
        result = x if result is None else join(result, x)
    return close_loop(result, .2)


def write(name, x):
    x *= .09 / np.sqrt(np.mean(x * x))
    x *= min(1, .85 / max(abs(x)))
    pcm = np.round(x * 32767).astype("<i2")
    wavfile.write(OUTPUT / f"{name}.wav", RATE, pcm)
    # Compare the seam with ordinary sample-to-sample variation (not silence).
    seam = abs(int(pcm[0]) - int(pcm[-1])) / 32767
    difference = np.sqrt(np.mean(np.diff(pcm.astype(float)) ** 2)) / 32767
    rms = np.sqrt(np.mean((pcm.astype(float) / 32767) ** 2))
    report = dict(seconds=round(len(x) / RATE, 4), rms=round(float(rms), 5),
                  peak=round(float(max(abs(x))), 5), seam_jump=round(seam, 6),
                  ordinary_sample_difference_rms=round(float(difference), 6))
    if seam > max(difference * 3, .02):
        raise ValueError(f"Unexpected discontinuity in {name}: {report}")
    print(name, report)
    return report


def main():
    OUTPUT.mkdir(parents=True, exist_ok=True)
    report = {"AsphaltSkid": write("AsphaltSkid", screech())}
    for name, source in [("GrassRoll", "Grass/grasssound.wav"), ("SnowRoll", "Snow/snowwy.wav")]:
        # Avoid abrupt recording starts/ends, then overlap the wrap point.
        x = read(SOURCES / source)[round(.15 * RATE):-round(.15 * RATE)]
        report[name] = write(name, close_loop(level(x), .45))
    (ROOT / "ArtSource/wheel_sound_loops.json").write_text(json.dumps(report, indent=2) + "\n")


if __name__ == "__main__":
    main()
