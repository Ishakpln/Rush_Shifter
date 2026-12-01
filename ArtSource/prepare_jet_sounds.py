"""Build a layered afterburner and two independent, seamless jet idle loops.

Run: python ArtSource/prepare_jet_sounds.py
Requires NumPy and SciPy. Original WAVs and their Unity GUIDs stay untouched.
Outputs stereo 44.1 kHz, 16-bit PCM WAVs with lossless Unity import settings.
"""
from pathlib import Path
import hashlib
import json
import uuid
import warnings

import numpy as np
from scipy.io import wavfile
from scipy.ndimage import gaussian_filter1d
from scipy.signal import butter, resample_poly, sosfiltfilt

ROOT = Path(__file__).resolve().parents[1]
FOLDER = ROOT / "Assets/AudioFX/Jet"
RATE = 44100
CEILING = 10 ** (-1.5 / 20)
# Sustained parts selected from the recordings' RMS envelopes. Excludes the
# attack, long dying tails and padded silence, rather than looping those fades.
AFTERBURNER = [
    ("1.wav", .15, 3.50, .38),
    ("2.wav", .65, 3.25, .30),
    ("3.wav", 1.80, 6.15, .32),
]
IDLE = [("1.wav", .15, 12.00), ("2.wav", .15, 12.15)]


def rms(x):
    return float(np.sqrt(np.mean(x * x)))


def read(path):
    with warnings.catch_warnings():
        warnings.simplefilter("ignore", wavfile.WavFileWarning)
        rate, pcm = wavfile.read(path)
    if rate != RATE or pcm.ndim != 2 or pcm.shape[1] != 2 or pcm.dtype != np.int16:
        raise ValueError(f"Expected stereo 16-bit {RATE} Hz WAV: {path}")
    return pcm.astype(np.float64) / 32768


def clean(x):
    # Remove DC and subsonic energy; preserve the turbine whine and high end.
    return sosfiltfilt(butter(2, 18, btype="highpass", fs=RATE, output="sos"), x, axis=0)


def smooth_level(x, target=.10):
    # Follow broad fades with linked stereo gain. Keep the fast roar/texture.
    window = round(RATE * .025)
    blocks = np.array_split(x, max(1, len(x) // window))
    envelope = np.array([rms(block) for block in blocks])
    envelope = gaussian_filter1d(envelope, 5, mode="nearest")
    gain = np.clip(target / np.maximum(envelope, 1e-6), .5, 2.5)
    positions = (np.arange(len(blocks)) + .5) * len(x) / len(blocks)
    return x * np.interp(np.arange(len(x)), positions, gain)[:, None]


def close_loop(x, seconds):
    n = min(round(seconds * RATE), len(x) // 4)
    t = np.linspace(0, 1, n)[:, None]
    # Flat tangents at the ends keep both value and slope joins natural.
    blend = t * t * (3 - 2 * t)
    a, b = np.cos(blend * np.pi / 2), np.sin(blend * np.pi / 2)
    tail, head = x[-n:], x[:n]
    correlation = float(np.sum(tail * head) / max(1e-12, np.linalg.norm(tail) * np.linalg.norm(head)))
    # Constant power for noise, with a correction when turbine tones correlate.
    compensation = np.sqrt(np.maximum(.25, a * a + b * b + 2 * correlation * a * b))
    seam = (tail * a + head * b) / compensation
    return np.concatenate((seam, x[n:-n]))


def repeat(x, samples, offset):
    # An offset decorrelates the three layers' local patterns and crossfades.
    return x[(np.arange(samples) + offset) % len(x)]


def write_meta(path, audio=False):
    meta = Path(str(path) + ".meta")
    if meta.exists():
        return
    header = f"fileFormatVersion: 2\nguid: {uuid.uuid4().hex}\n"
    if audio:
        header += """AudioImporter:
  externalObjects: {}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: 0
    sampleRateSetting: 0
    sampleRateOverride: 44100
    compressionFormat: 0
    quality: 1
    conversionMode: 0
    preloadAudioData: 1
  platformSettingOverrides: {}
  forceToMono: 0
  normalize: 0
  loadInBackground: 0
  ambisonic: 0
  3D: 0
  userData:
  assetBundleName:
  assetBundleVariant:
"""
    else:
        header += "folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n"
    meta.write_text(header, encoding="utf-8")


def save(path, x, target, seed):
    x -= x.mean(axis=0)
    gain = target / max(1e-8, rms(x))
    true_peak = float(np.max(np.abs(resample_poly(x, 4, 1, axis=0))))
    x *= min(gain, CEILING / max(1e-8, true_peak))
    # Put the file boundary at a quiet sample transition inside the continuous
    # loop, without zeroing endpoints or inserting a fade to silence.
    delta = np.max(np.abs(x - np.roll(x, 1, axis=0)), axis=1)
    envelope = np.sqrt(np.mean(x * x, axis=1))
    candidates = np.flatnonzero(envelope < np.quantile(envelope, .35))
    start = candidates[np.argmin(delta[candidates])]
    x = np.roll(x, -int(start), axis=0)
    random = np.random.default_rng(seed)
    dither = (random.random(x.shape) - random.random(x.shape)) / 65536
    pcm = np.rint((x + dither) * 32768).astype("<i2")
    path.parent.mkdir(exist_ok=True)
    write_meta(path.parent)
    wavfile.write(path, RATE, pcm)
    write_meta(path, audio=True)
    # Check the actual quantized output, including repeated wrap boundaries.
    check = pcm.astype(np.float64) / 32768
    jump = float(np.max(np.abs(check[0] - check[-1])))
    steps = np.max(np.abs(np.diff(check, axis=0)), axis=1)
    n = round(.05 * RATE)
    windows = check[:len(check) // n * n].reshape(-1, n, 2)
    levels = np.sqrt(np.mean(windows * windows, axis=(1, 2)))
    wrap = np.concatenate((check[-n // 2:], check[:n // 2]))
    peak = float(np.max(np.abs(resample_poly(check, 4, 1, axis=0))))
    result = {
        "path": str(path.relative_to(ROOT)).replace("\\", "/"),
        "seconds": len(check) / RATE,
        "frames": len(check), "sample_rate": RATE, "channels": 2,
        "rms_dbfs": 20 * np.log10(max(1e-12, rms(check))),
        "true_peak_dbtp": 20 * np.log10(max(1e-12, peak)),
        "loop_sample_jump": jump,
        "ordinary_step_99_9": float(np.quantile(steps, .999)),
        "quietest_50ms_relative_to_median": float(np.min(levels) / np.median(levels)),
        "wrap_50ms_relative_to_median": rms(wrap) / float(np.median(levels)),
        "max_dc": float(np.max(np.abs(check.mean(axis=0)))),
        "sha256": hashlib.sha256(path.read_bytes()).hexdigest(),
    }
    if jump > .001 or jump > result["ordinary_step_99_9"]:
        raise ValueError(f"Loop discontinuity: {result}")
    if peak > CEILING + .001 or result["max_dc"] > .0001:
        raise ValueError(f"Unexpected peak or DC: {result}")
    if np.min(levels) < np.median(levels) * .45 or not .6 < result["wrap_50ms_relative_to_median"] < 1.5:
        raise ValueError(f"Unexpected volume gap: {result}")
    print(f"{path.relative_to(ROOT)}: {result['seconds']:.2f}s, {result['rms_dbfs']:.1f} dBFS RMS, {result['true_peak_dbtp']:.1f} dBTP, wrap jump {jump:.6f}")
    return result


def main():
    sources = [FOLDER / "Afterburner" / name for name, *_ in AFTERBURNER]
    sources += [FOLDER / "Idle" / name for name, *_ in IDLE]
    before = {str(p.relative_to(ROOT)): hashlib.sha256(p.read_bytes()).hexdigest()
              for source in sources for p in (source, Path(str(source) + ".meta"))}
    layers = []
    length = RATE * 13
    for i, (name, start, end, weight) in enumerate(AFTERBURNER):
        raw = read(FOLDER / "Afterburner" / name)
        body = clean(raw[round(start * RATE):round(end * RATE)])
        loop = close_loop(smooth_level(body), .65)
        layers.append(repeat(loop, length, round((.37 + i * .61) * RATE)) * weight)
    mixed = close_loop(np.sum(layers, axis=0), 1.0)
    report = {
        "method": "simultaneous stereo afterburner layers; independent idle loops; smooth constant-power wrap crossfades; 18 Hz DC/subsonic cleanup; PCM import",
        "afterburner_layers": [{"file": name, "start_seconds": start, "end_seconds": end, "mix_weight": weight}
                               for name, start, end, weight in AFTERBURNER],
        "source_hashes_unchanged": before,
        "outputs": [save(FOLDER / "Afterburner/Loops/Afterburner.wav", mixed, .13, 941)],
    }
    for i, (name, start, end) in enumerate(IDLE):
        raw = read(FOLDER / "Idle" / name)
        loop = close_loop(clean(raw[round(start * RATE):round(end * RATE)]), .75)
        item = save(FOLDER / f"Idle/Loops/Idle{i + 1}.wav", loop, rms(raw), 942 + i)
        item["source"] = f"Idle/{name}"
        item["input_rms_dbfs"] = 20 * np.log10(rms(raw))
        report["outputs"].append(item)
    for relative, digest in before.items():
        if hashlib.sha256((ROOT / relative).read_bytes()).hexdigest() != digest:
            raise ValueError(f"Original changed: {relative}")
    (ROOT / "ArtSource/jet-sound-loops.json").write_text(json.dumps(report, indent=2) + "\n")
    print("Verified loop boundaries, headroom, absence of silent gaps, and unchanged originals.")


if __name__ == "__main__":
    main()
