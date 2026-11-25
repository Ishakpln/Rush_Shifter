# Monster Truck

Prefab: `Assets/Vehicle/Monster Truck/MonsterTruck.prefab`.
Chassis: the user's `truck3_transparent.png`, copied unchanged as `Chassis.png`.
The SpriteRenderer faces it right. Wheel positions and chassis scale are authored
on the prefab; refreshing the artwork preserves those adjustments.
The chassis imports at 350 pixels per unit; the SVG wheel remains at 600.
`Complete.png` is rendered from the assembled sprites for garage/configure views.

Based on `Assets/Vehicle/EnemyCar/FirstCar/HillCar.prefab`, using the same Car,
Wheel, CarCollision and EngineSound scripts. Both wheels drive. Braking, reverse,
ABS, surface grip, suspension damping/frequency and rebindable controls are kept.
The engine shares the Hill Car's prepared recordings rather than duplicating them.

| Setting | Hill Car | Monster Truck |
| --- | ---: | ---: |
| Chassis mass | 60 | 120 |
| Each wheel mass | 5 | 12 |
| Total mass | 70 | 144 |
| Max motor speed (degrees/second) | 1200 | 1600 |
| Max motor torque | 1000 | 3000 |
| Brake torque | 1000 | 2500 |
| Engine brake torque | 100 | 200 |
| Airborne body torque | 300 | 600 |

These are starting tuning values, editable on the prefab. The larger wheel
radius also raises road speed for a given wheel rotation rate.
The chassis collider follows the body/frame; decorative spikes are not separate
collision teeth. Wheel colliders match the one-unit SVG tire radius, and wheel
joints connect at the painted axle centers. Continuous collision detection is
enabled on all three rigidbodies.

To expose the prefab in the garage, add it to StageController's Vehicles array;
the TerrainWorkshop Vehicles array can also include it for testing.

Wheel source and rebuild command: `wheel-symmetric.svg`, `build_wheel.py`.
The outer silhouette has sixteen raised teeth like the Hill Car tire. Tooth tips
remain within the original one-unit radius, preserving the existing wheel size.

Validation: 19 checks passed in an isolated Unity 6000.3.2f1 project. The truck
settles on grass, drives upright at full throttle, brakes before reversing,
changes from reverse to forward, retains both suspension connections and engages
engine braking off throttle. Controls, surface settings, audio setup, menu sprite,
mass and motor assignments were checked too. Detailed test log stays under
`Library/CodexChecks/MonsterTruckValidation.log`.
