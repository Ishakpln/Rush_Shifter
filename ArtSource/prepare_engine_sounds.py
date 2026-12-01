"""Prepare EngineSounds/{idle,1,2,...,max}.wav as seamless stereo loops.

Run from the project root: python ArtSource/prepare_engine_sounds.py
Requires numpy/scipy. Originals remain untouched; Unity uses EngineSounds/Loops.
"""
from pathlib import Path
import argparse
import hashlib
import json
import re
import struct
import uuid
import wave

import numpy as np
from scipy.optimize import minimize_scalar
from scipy.signal import fftconvolve, find_peaks

ROOT = Path(__file__).resolve().parents[1]


def write_meta(path, audio=False):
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
    target.write_text(header, encoding='utf-8')


def estimate_period(signal, rate):
    stable = signal[int(rate * .1):-int(rate * .05)].copy()
    stable -= stable.mean()
    ac = fftconvolve(stable, stable[::-1], mode='full')[len(stable)-1:]
    energy = np.r_[0., np.cumsum(stable * stable)]
    # Slow idle recordings can contain a longer complete pattern (for example,
    # 0.5 seconds) even when individual firing pulses repeat more frequently.
    # Search up to one second instead of rejecting anything over 12000 frames.
    lags = np.arange(200, min(rate, len(stable)//3))
    score = ac[lags] / np.sqrt((energy[-1] - energy[lags]) * energy[len(stable)-lags])
    peaks, _ = find_peaks(score)
    good = [i for i in peaks if score[i] > .97]
    if not good:
        raise ValueError('No stable repeating pattern found')
    lag = int(lags[good[0]])
    repeats = max(2, min(64, int(len(signal) * .35 / lag)))
    positions = np.arange(int(rate * .15), len(signal)-int(rate * .1)-repeats*(lag+1), 3)
    if not len(positions):
        raise ValueError('Recording is too short for a stable loop')
    reference = signal[positions]
    grid = np.arange(len(signal))
    def error(period):
        return np.mean((reference - np.interp(positions + repeats * period, grid, signal))**2)
    result = minimize_scalar(error, bounds=(lag-.75, lag+.75), method='bounded', options={'xatol': 1e-9})
    return float(result.x)


def steady_region(raw, period, rate):
    # FL exports can append reverb/fade/silence. Never turn that export tail into a loop.
    # Measure both stereo channels over at least two pattern cycles, so individual
    # combustion pulses and stereo cancellation do not masquerade as silence.
    window = max(int(rate * .02), int(np.ceil(period * 2)))
    hop = max(1, int(rate * .005))
    starts = np.arange(0, len(raw) - window + 1, hop)
    energy = np.r_[0., np.cumsum(np.mean(raw * raw, axis=1))]
    rms = np.sqrt(np.maximum(0., (energy[starts + window] - energy[starts]) / window))
    threshold = np.quantile(rms, .8) * .8
    active = rms >= max(threshold, 1e-5)
    boundaries = np.diff(np.r_[False, active, False].astype(int))
    first = np.flatnonzero(boundaries == 1)
    last = np.flatnonzero(boundaries == -1)
    if not len(first):
        raise ValueError('No steady engine sound found')
    longest = int(np.argmax(last - first))
    # Stay inside the stable run, leaving a full analysis window at the attack
    # and excluding the final window that could partly overlap the decay.
    begin = int(starts[first[longest]] + window)
    end = int(starts[last[longest] - 1])
    if end - begin < period * 4:
        raise ValueError('Steady engine section is too short for a seamless loop')
    return begin, end


def prepare(folder, sources=None):
    destination = folder / 'Loops'
    destination.mkdir(exist_ok=True)
    write_meta(destination)
    selected = sources is not None
    if sources is None:
        numbered = sorted((p for p in folder.glob('*.wav') if p.stem.isdigit()), key=lambda p: int(p.stem))
        sources = [folder / 'idle.wav', *numbered, folder / 'max.wav']
    previous = None
    report = []
    outputs = []
    for source in sources:
        with wave.open(str(source)) as reader:
            rate, channels = reader.getframerate(), reader.getnchannels()
            if reader.getsampwidth() != 2:
                raise ValueError(f'{source}: expected PCM16 WAV')
            raw = np.frombuffer(reader.readframes(reader.getnframes()), dtype='<i2').reshape(-1, channels).astype(np.float64) / 32768
        mono = raw.mean(axis=1)
        try:
            period = estimate_period(mono, rate)
            steady_start, steady_end = steady_region(raw, period, rate)
            period = estimate_period(mono[steady_start:steady_end], rate)
        except ValueError as error:
            raise ValueError(f'{source.name}: {error}') from error
        start = steady_start + min(rate * .15, (steady_end - steady_start) * .1)
        # Reserve one extra pattern for phase alignment without entering the tail.
        cycles = int(min(rate * 1.5, steady_end - start - period) // period)
        if cycles < 2:
            raise ValueError(f'{source}: need at least two complete patterns')
        frames = int(round(cycles * period))
        grid = np.arange(len(raw))
        phase_grid = np.arange(2048) / 2048
        cycle = np.interp(start + phase_grid * period, grid, mono)
        if previous is not None:
            correlation = np.fft.ifft(np.conj(np.fft.fft(previous - previous.mean())) * np.fft.fft(cycle - cycle.mean())).real
            start += int(np.argmax(correlation)) / 2048 * period
        previous = np.interp(start + phase_grid * period, grid, mono)
        positions = start + np.arange(frames) * (cycles * period / frames)
        if positions[-1] >= steady_end:
            raise ValueError(f'{source}: loop would leave the steady engine section')
        prepared = np.stack([np.interp(positions, grid, raw[:, ch]) for ch in range(channels)], axis=1)
        residual = (prepared[0] - prepared[-1]) - .5*((prepared[1]-prepared[0])+(prepared[-1]-prepared[-2]))
        fade = min(int(rate*.001), frames//8)
        ramp = .5 * (1 + np.cos(np.linspace(0, np.pi, fade)))
        prepared[:fade] -= ramp[:, None] * residual[None, :] * .5
        prepared[-fade:] += ramp[::-1, None] * residual[None, :] * .5
        output = destination / source.name
        outputs.append((output, channels, rate, np.rint(np.clip(prepared, -1, 32767/32768)*32768).astype('<i2').tobytes()))
        report.append(dict(name=source.stem, cycles=cycles, cycle_hz=cycles*rate/frames,
                           original_sha256=hashlib.sha256(source.read_bytes()).hexdigest(),
                           frames=frames, sample_rate=rate, channels=channels,
                           steady_start_frame=steady_start, steady_end_frame=steady_end,
                           source_start_frame=start, asset_path=output.relative_to(ROOT).as_posix()))
        print(folder.parent.name, source.stem, 'cycles', cycles, 'Hz', round(cycles*rate/frames, 4))
    if selected:
        frequencies = [item['cycle_hz'] for item in report]
        if all(abs(value / frequencies[0] - 1) < .001 for value in frequencies):
            raise ValueError('Choose at least two recordings with different engine speeds')
        if any(b < a * .999 for a, b in zip(frequencies, frequencies[1:])):
            raise ValueError('Order Samples from the lowest engine speed to the highest, then rebuild')
    # Finish analysis and validation before replacing any existing playable WAVs.
    for output, channels, rate, pcm in outputs:
        with wave.open(str(output), 'wb') as writer:
            writer.setnchannels(channels)
            writer.setsampwidth(2)
            writer.setframerate(rate)
            writer.writeframes(pcm)
        write_meta(output, audio=True)
    return report


def prepare_selection(request_path, result_path):
    request = json.loads(Path(request_path).read_text(encoding='utf-8-sig'))
    sources = []
    for asset_path in request['samples']:
        source = (ROOT / asset_path).resolve()
        if not source.is_relative_to(ROOT / 'Assets') or source.suffix.lower() != '.wav':
            raise ValueError('Select WAV recordings from this project\'s Assets folder')
        if source.parent.name == 'Loops':
            source = source.parent.parent / source.name
        if not source.is_file():
            raise ValueError(f'Original recording is missing: {source.name}. Assign its source WAV in Samples.')
        sources.append(source)
    if len(sources) < 2:
        raise ValueError('Assign at least two engine recordings, ordered from idle to max')
    if len({p.name.lower() for p in sources}) != len(sources):
        raise ValueError('Each selected recording needs a unique filename')
    items = prepare(sources[0].parent, sources)
    Path(result_path).write_text(json.dumps({'items': items}), encoding='utf-8')


def sync_prefab(car, items):
    prefab = ROOT / 'Assets/Car' / car / ('HillCar.prefab' if car == 'FirstCar' else 'Hypercar.prefab')
    text = prefab.read_text(encoding='utf-8')
    replacement = '  samples:\n'
    for item in items:
        meta = ROOT / 'Assets/Car' / car / 'EngineSounds/Loops' / (item['name'] + '.wav.meta')
        guid = re.search(r'guid: (\w+)', meta.read_text()).group(1)
        replacement += f'  - {{fileID: 8300000, guid: {guid}, type: 3}}\n'
    replacement += '  sampleCycles: ' + struct.pack('<' + 'i' * len(items), *[item['cycles'] for item in items]).hex()
    pattern = r'(?<=m_EditorClassIdentifier: Assembly-CSharp::EngineSound\n)  samples:\n(?:  - .*\n)*  sampleCycles: [0-9a-f]+'
    updated, count = re.subn(pattern, lambda match: replacement, text)
    if count != 1:
        raise ValueError(f'{prefab}: expected one EngineSound sample list')
    if updated != text:
        prefab.write_text(updated, encoding='utf-8')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--request', help='Inspector selection JSON; processes only the assigned clips')
    parser.add_argument('--result', help='Result JSON for the Inspector; does not edit prefab YAML')
    args = parser.parse_args()
    if args.request:
        if not args.result:
            parser.error('--request needs --result')
        prepare_selection(args.request, args.result)
    else:
        report = {car: prepare(ROOT / 'Assets/Car' / car / 'EngineSounds') for car in ('FirstCar', 'Hypercar')}
        (ROOT / 'ArtSource/engine_sound_loops.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
        for car, items in report.items():
            sync_prefab(car, items)
