# Wheel surface recordings

Rebuild with `python ArtSource/prepare_wheel_sounds.py` (NumPy and SciPy).
The supplied WAVs in `Assets/AudioFX/Surfaces/Asphalt`, `Grass` and `Snow`
remain unchanged. Generated files are in `Assets/AudioFX/Surfaces/Loops`;
their Unity `.meta` files should be kept when regenerating.

- `AsphaltSkid`: sustained portions of all four screech takes, silence/tails
  removed, gently levelled and joined with equal-power crossfades.
- `GrassRoll` and `SnowRoll`: continuous recordings with trimmed recording
  edges and an overlapped, crossfaded loop boundary.
- All loops remove DC/low rumble and extreme high-frequency hiss. They are
  mono 44.1 kHz, 16-bit PCM. Unity imports them as preloaded PCM to avoid
  codec padding or streaming delays at the loop point.
- `wheel_sound_loops.json` records durations, levels and seam measurements.

Every existing vehicle prefab's Wheel components reference these loops.
On each Wheel, **Surface Audio** exposes the clips, individual volumes,
grass/snow skid volume multiplier, skid thresholds, motion thresholds and
fade time. Audio Fade Time is a smoothing response time (0.2 seconds by
default), so even quiet sounds ease in/out rather than jumping to their
target in one frame. Loops stop once their fade reaches inaudible volume.
Assign the three loops when adding a new Wheel from scratch.

Surface type comes from the contacted collider's `TerrainChunk.SurfaceType`,
including colliders nested under that chunk. Moving or stacking chunks does
not change detection. A chunk with None or missing settings stays untyped,
as does terrain without a TerrainChunk. Surface types are stored only on chunks.

Slip is tangential motion at the actual contact point relative to the
ground, after accounting for the corrective traction impulse. Grounded
rolling on grass/snow plays continuously while moving and gets louder
when skidding. Asphalt only plays while skidding. Stationary, airborne,
unconfigured-surface, paused and transforming wheels are silent. Reverse
and wheelspin are supported. Loops start at independent random phases;
per-wheel gain compensates for the vehicle's wheel count. Sound sources
are children of the wheel. Distance fading uses only the X/Y game plane
with adjustable Audio Near Distance / Audio Far Distance (10 / 55 units
by default); the camera/listener's Z depth does not reduce tire volume.
