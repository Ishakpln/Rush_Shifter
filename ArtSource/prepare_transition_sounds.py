"""Build heavy mechanical fragment effects from Kenney's CC0 metal impacts.

Run: python ArtSource/prepare_transition_sounds.py
Requires NumPy and SciPy. Source WAVs and provenance are in
ArtSource/TransitionSounds. Existing Unity .meta files are preserved.
"""
from pathlib import Path
import wave

import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, resample_poly, sosfilt

RATE = 44100
ROOT = Path(__file__).resolve().parents[1]
OUTPUT = ROOT / "Assets" / "AudioFX"
SOURCES = ROOT / "ArtSource" / "TransitionSounds" / "Sources"


def band(samples, low=55, high=6500):
    return sosfilt(butter(2, [low, high], btype="bandpass", fs=RATE, output="sos"), samples)


def recording(name, speed=1):
    rate, pcm = wavfile.read(SOURCES / f"impactMetal_{name}.wav")
    if rate != RATE:
        raise ValueError(f"Expected {RATE}Hz source WAV, got {rate}")
    pcm = pcm.astype(np.float64) / 32768
    onset = np.flatnonzero(np.abs(pcm) > np.max(np.abs(pcm)) * .035)
    pcm = pcm[max(0, onset[0] - 44):] if len(onset) else pcm
    # Constant pitch shifts add the weight of larger metal parts; no tonal sweeps.
    pcm = resample_poly(pcm, 100, round(speed * 100))
    return pcm / max(np.max(np.abs(pcm)), 1e-9)


def layer(mix, samples, delay, gain):
    start = round(delay * RATE)
    count = min(len(samples), len(mix) - start)
    if count > 0:
        mix[start:start + count] += samples[:count] * gain


def finish(mix):
    # Small room reflections, rather than a long ringing / musical tail.
    dry = mix.copy()
    for delay, gain in [(.019, .12), (.037, .08), (.061, .035)]:
        layer(mix, dry, delay, gain)
    mix = band(mix)
    mix = np.tanh(mix * 1.1)
    mix[:22] *= np.linspace(0, 1, 22)
    tail = min(round(.12 * RATE), len(mix))
    mix[-tail:] *= np.linspace(1, 0, tail) ** 1.5
    mix *= .82 / max(np.max(np.abs(mix)), 1e-9)
    return mix


def departure():
    mix = np.zeros(round(RATE * .48))
    # Heavy contacts and dragged metal, rather than a synthesizer note.
    layer(mix, recording("heavy_001", .70), 0, .75)
    layer(mix, recording("heavy_002", .62), .024, .44)
    layer(mix, recording("heavy_000", .82), .061, .25)
    drag = recording("medium_003", .62)
    t = np.arange(len(drag)) / RATE
    drag = band(drag, 450, 4600) * np.exp(-t * 9)
    layer(mix, drag, .055, .31)
    body = band(recording("heavy_001", .58), 50, 260)
    body /= max(np.max(np.abs(body)), 1e-9)
    body *= np.exp(-np.arange(len(body)) / RATE * 22)
    layer(mix, body, 0, .34)
    mix *= np.exp(-np.arange(len(mix)) / RATE * 2.6)
    return finish(mix)


def arrival():
    mix = np.zeros(round(RATE * .40))
    # Plate-on-plate slam followed by a hard, close mechanical lock.
    layer(mix, recording("heavy_000", .64), 0, .92)
    layer(mix, recording("heavy_001", .77), .007, .72)
    layer(mix, recording("heavy_002", .66), .031, .52)
    layer(mix, recording("medium_002", 1.04), 0, .25)
    layer(mix, recording("medium_003", .85), .045, .17)
    body = band(recording("heavy_002", .55), 55, 240)
    body /= max(np.max(np.abs(body)), 1e-9)
    body *= np.exp(-np.arange(len(body)) / RATE * 28)
    layer(mix, body, 0, .3)
    mix *= np.exp(-np.arange(len(mix)) / RATE * 3.5)
    return finish(mix)


def write(path, samples):
    path.parent.mkdir(parents=True, exist_ok=True)
    if np.max(np.abs(samples)) >= 1 or not np.isfinite(samples).all():
        raise ValueError("Audio must be finite and below full scale")
    with wave.open(str(path), "wb") as wav:
        wav.setnchannels(1)
        wav.setsampwidth(2)
        wav.setframerate(RATE)
        wav.writeframes(np.round(samples * 32767).astype("<i2").tobytes())
    print(f"{path.name}: {len(samples) / RATE:.3f}s, peak {np.max(np.abs(samples)):.2f}")


def preview(leaving, arriving):
    # Test the busy end of twelve pieces at the authored game volumes.
    mix = np.zeros(round(4.5 * RATE))
    rng = np.random.default_rng(1741)
    for rank in range(12):
        leave = .25 + np.sqrt(rank / 11) * .55 * 3.5
        arrive = leave + (.04 + rng.random() * .03 + .22 + rng.random() * .1) * 3.5
        layer(mix, leaving, leave, .22)
        layer(mix, arriving, arrive, .28)
    # Preserve actual mix levels; do not mask overlapping peaks by normalizing.
    write(ROOT / "Library" / "CodexChecks" / "MetalTransformationPreview.wav", mix)


if __name__ == "__main__":
    leaving, arriving = departure(), arrival()
    write(OUTPUT / "piece_departure.wav", leaving)
    write(OUTPUT / "piece_arrival.wav", arriving)
    preview(leaving, arriving)
