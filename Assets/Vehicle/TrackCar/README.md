# Track Car

Open TrackCar.prefab to tune its DownforceCar component. It uses AWD, the shared
Vehicle/Wheel systems, continuous collision detection and 12 Hz / 0.9 damping
suspension. Both tires sit behind the chassis artwork with matching circle
colliders. The hull collider follows the body and leaves the wheel arches open.

Initial balance relative to Supercar:

| Setting | Track Car | Supercar |
| --- | ---: | ---: |
| Chassis mass | 16 | 20 |
| Each wheel mass | 4 | 5 |
| Total mass | 24 | 30 |
| Max Motor Speed | 5000 | 7000 |
| Max Reverse Motor Speed | 1500 | 2000 |
| Downforce coefficient | 1.75 | 1 |

In the same sustained flat-road simulation, Track Car reached approximately
40.7 m/s versus Supercar's 54.3 m/s. Actual speed depends on terrain and grip.
Motor torque remains 300 per driven wheel; the lighter mass improves response.

Chassis.png retains the supplied body, facing right, with its black background
removed. Wheel.png is original SVG artwork with five identical angular carbon
panels, a compact drilled rotor and small red rim/bolt accents. Rebuild both
assets with `python ArtSource/TrackCar/build_art.py`; sources live in that folder.

EngineSound uses all fourteen of this vehicle's own recordings: idle, 1 through
12, then max. The originals are untouched; EngineSound/Loops holds prepared
seamless PCM loops. After changing Samples, click Rebuild Engine Loops in the
Engine Sound Inspector. The loop analysis is in ArtSource/TrackCar/engine-loops.json.

Registered in the SampleScene garage and TerrainWorkshop vehicle lists. Garage
previews and transformation captures use the assembled prefab, including wheels.
