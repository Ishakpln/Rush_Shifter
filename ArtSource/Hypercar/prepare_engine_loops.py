"""Prepare the supplied steady FL renders as phase-aligned, whole-cycle loops.

Usage: python ArtSource/Hypercar/prepare_engine_loops.py [source directory]
Requires numpy and scipy. Originals are retained in EngineRecordings; Unity uses RecordedV10 copies.
"""
from pathlib import Path
import hashlib
import json
import shutil
import sys
import uuid
import wave

import numpy as np
from scipy.optimize import minimize_scalar
from scipy.signal import fftconvolve, find_peaks

ROOT = Path(__file__).resolve().parents[2]
assert (ROOT / 'Assets').is_dir(), 'Run from the Unity project ArtSource/Hypercar folder'
ORIGINALS = ROOT / 'ArtSource/Hypercar/EngineRecordings'
DEST = ROOT / 'Assets/Car/Engines/RecordedV10'
SOURCE = Path(sys.argv[1]) if len(sys.argv) > 1 else ORIGINALS
NAMES = ['idle', '2', '3', '4', '5', '6', '7', '8', 'max']


def meta(path, audio=False):
    target = Path(str(path) + '.meta')
    if target.exists():
        return
    header = f'fileFormatVersion: 2\nguid: {uuid.uuid4().hex}\n'
    if audio:
        header += '''AudioImporter:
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
'''
    else:
        header += 'folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n'
    target.write_text(header, encoding='utf-8', newline='\n')


def estimate_period(signal, rate):
    stable = signal[int(rate * .4):-int(rate * .3)].copy()
    stable -= stable.mean()
    ac = fftconvolve(stable, stable[::-1], mode='full')[len(stable)-1:]
    energy = np.concatenate(([0.], np.cumsum(stable * stable)))
    lags = np.arange(200, min(10000, len(stable)//3))
    score = ac[lags] / np.sqrt((energy[-1] - energy[lags]) * energy[len(stable)-lags])
    peaks, _ = find_peaks(score)
    candidates = [i for i in peaks if score[i] > .97]
    if not candidates:
        raise ValueError('No stable repeating cycle found')
    lag = int(lags[candidates[0]])
    repeats = max(2, min(64, int(rate * .8 / lag)))
    positions = np.arange(int(rate * .5), len(signal)-int(rate * .3)-repeats*(lag+1), 3)
    reference = signal[positions]
    frames = np.arange(len(signal))
    def error(period):
        shifted = np.interp(positions + repeats * period, frames, signal)
        return np.mean((reference - shifted)**2)
    fitted = minimize_scalar(error, bounds=(lag-.75, lag+.75), method='bounded', options={'xatol': 1e-9})
    return float(fitted.x)


def main():
    ORIGINALS.mkdir(parents=True, exist_ok=True)
    DEST.mkdir(parents=True, exist_ok=True)
    meta(DEST)
    previous = None
    report = []
    for name in NAMES:
        source = SOURCE / (name + '.wav')
        original = ORIGINALS / source.name
        if source.resolve() != original.resolve():
            shutil.copy2(source, original)
        with wave.open(str(original)) as reader:
            rate = reader.getframerate()
            channels = reader.getnchannels()
            assert reader.getsampwidth() == 2
            raw = np.frombuffer(reader.readframes(reader.getnframes()), dtype='<i2').reshape(-1, channels).astype(np.float64) / 32768
        mono = raw.mean(axis=1)
        period = estimate_period(mono, rate)
        cycles = max(4, int(round(rate * 2 / period)))
        frames = int(round(cycles * period))
        start = rate * .5
        grid = np.arange(len(raw))
        # Compare an averaged pattern cycle only to find the playback phase; do not replace the recording with it.
        phase_grid = np.arange(2048) / 2048
        def cycle_at(offset):
            return np.mean([np.interp(offset + (n + phase_grid) * period, grid, mono) for n in range(8)], axis=0)
        cycle = cycle_at(start)
        if previous is not None:
            correlation = np.fft.ifft(np.conj(np.fft.fft(previous - previous.mean())) * np.fft.fft(cycle - cycle.mean())).real
            shift = int(np.argmax(correlation))
            start += shift / 2048 * period
        previous = cycle_at(start)
        positions = start + np.arange(frames) * (cycles * period / frames)
        assert positions[-1] < len(raw) - rate*.2
        prepared = np.stack([np.interp(positions, grid, raw[:, channel]) for channel in range(channels)], axis=1)
        seam_residual = (prepared[0] - prepared[-1]) - .5*((prepared[1]-prepared[0])+(prepared[-1]-prepared[-2]))
        # Correct the small interpolation/quantization mismatch in a 1 ms window, without a gap at the seam.
        fade = min(int(rate*.001), frames//8)
        ramp = .5 * (1 + np.cos(np.linspace(0, np.pi, fade)))
        prepared[:fade] -= ramp[:, None] * seam_residual[None, :] * .5
        prepared[-fade:] += ramp[::-1, None] * seam_residual[None, :] * .5
        output = DEST / (name + '.wav')
        pcm = np.rint(np.clip(prepared, -1, 32767/32768) * 32768).astype('<i2')
        with wave.open(str(output), 'wb') as writer:
            writer.setnchannels(channels)
            writer.setsampwidth(2)
            writer.setframerate(rate)
            writer.writeframes(pcm.tobytes())
        meta(output, audio=True)
        item = dict(name=name, cycles=cycles, cycle_hz=cycles*rate/frames, frames=frames, sample_rate=rate,
            original_sha256=hashlib.sha256(original.read_bytes()).hexdigest(), original_frames=len(raw),
            source_start_frame=start, measured_period_frames=period,
            seam_residual_before=float(np.max(np.abs(seam_residual))),
            prepared_rms=float(np.sqrt(np.mean(prepared*prepared))))
        report.append(item)
        print(name, 'cycles', cycles, 'cycle Hz', round(item['cycle_hz'], 5), 'duration', round(frames/rate, 3), 'seam correction', round(item['seam_residual_before'], 6))
    (ORIGINALS / 'loops.json').write_text(json.dumps(report, indent=2), encoding='utf-8')


if __name__ == '__main__':
    main()
