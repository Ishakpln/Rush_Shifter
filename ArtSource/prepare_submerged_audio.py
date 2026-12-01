"""Join the four submerged recordings into a seamless stereo ambience loop."""
from pathlib import Path
import hashlib
import importlib.util
import json
import sys
import wave
import numpy as np
from scipy.signal import butter, sosfiltfilt

ROOT = Path(__file__).resolve().parents[1]

def main():
    folder = ROOT / 'Assets/AudioFX/WaterSubmerged'
    sources = [folder / n for n in ('myaudio.wav', 'myaudio2.wav', 'myaudio3.wav', 'myaudio4.wav')]
    chunks, report = [], []
    for path in sources:
        with wave.open(str(path)) as reader:
            rate, channels = reader.getframerate(), reader.getnchannels()
            assert rate == 44100 and channels == 2 and reader.getsampwidth() == 2
            pcm = np.frombuffer(reader.readframes(reader.getnframes()), dtype='<i2').reshape(-1, channels).astype(float) / 32768
        pcm -= pcm.mean(axis=0)
        pcm = sosfiltfilt(butter(2, [35, 4000], btype='bandpass', fs=rate, output='sos'), pcm, axis=0)
        chunks.append(pcm)
        report.append({'source': path.name, 'sha256': hashlib.sha256(path.read_bytes()).hexdigest()})
    fade = int(rate * .22)
    phase = np.linspace(0, np.pi / 2, fade)[:, None]
    a, b = np.cos(phase), np.sin(phase)
    loop = chunks[0]
    for chunk in chunks[1:]:
        loop = np.concatenate((loop[:-fade], loop[-fade:] * a + chunk[:fade] * b, chunk[fade:]))
    seam = loop[-fade:] * a + loop[:fade] * b
    loop = np.concatenate((loop[fade:-fade], seam))
    gain = min(.14 / max(1e-8, np.sqrt(np.mean(loop**2))), .9 / max(1e-8, np.max(np.abs(loop))))
    output = folder / 'Loops'
    output.mkdir(exist_ok=True)
    spec = importlib.util.spec_from_file_location('engine_audio', ROOT / 'ArtSource/prepare_engine_sounds.py')
    sys.dont_write_bytecode = True
    helper = importlib.util.module_from_spec(spec); spec.loader.exec_module(helper)
    helper.write_meta(output)
    target = output / 'Submerged.wav'
    with wave.open(str(target), 'wb') as writer:
        writer.setnchannels(2); writer.setsampwidth(2); writer.setframerate(rate)
        writer.writeframes(np.rint(loop * gain * 32767).astype('<i2').tobytes())
    helper.write_meta(target, audio=True)
    (ROOT / 'ArtSource/submerged-loop.json').write_text(json.dumps({'sources': report, 'seconds': len(loop)/rate,
        'crossfade_seconds': .22, 'rms': float(np.sqrt(np.mean((loop*gain)**2))), 'peak': float(np.max(np.abs(loop*gain)))}, indent=2))
    print(f'{target.relative_to(ROOT)}: {len(loop)/rate:.2f}s stereo, four crossfaded sources and a blended wrap seam')

if __name__ == '__main__': main()
