# Processed jet loops

Use the files in the **Loops** folders; the original recordings are unchanged.

| Clip | Duration | Purpose |
| --- | ---: | --- |
| `Afterburner/Loops/Afterburner.wav` | 12.00 s | All three afterburner recordings layered simultaneously into one sustained sound. |
| `Idle/Loops/Idle1.wav` | 11.10 s | First idle recording, processed independently. |
| `Idle/Loops/Idle2.wav` | 11.25 s | Second idle recording, processed independently. |

Processing removes silent padding, startup/ending fades and subsonic DC energy, then blends the wrap point with a smooth constant-power crossfade. The afterburner layers receive gentle gain riding to turn their original long decays into sustained thrust. Both idle clips preserve their original average level and pitch; Idle2 remains quieter than Idle1.

All outputs are stereo 44.1 kHz, 16-bit PCM. Their Unity import settings use **PCM**, **Decompress On Load**, preload enabled and the original sample rate, preserving the loop without codec padding. Enable **Loop** on the AudioSource using the clip. Vehicle-specific volume, pitch and transitions can be applied separately.

Rebuild with `python ArtSource/prepare_jet_sounds.py` (NumPy and SciPy). Source windows, layer weights and crossfade durations are in that script. It preserves existing Unity metadata and verifies source hashes, loop discontinuities, short-window volume continuity, DC and true-peak headroom. Measurements are saved in `ArtSource/jet-sound-loops.json`.
