# Puncher wheels

Unity sprites: `Assets/Vehicle/Puncher/Front wheel.png` and `Rear wheel.png`.
Front uses a capped steel rim; rear uses a recessed dark axle hub, based on
the supplied truck-rim reference. Both have ten vents and ten lug nuts.
Both rims use neutral white/gray shading. The rear rim is 80% of its original
diameter, increasing sidewall depth by about 32% while keeping the tire's outer
diameter unchanged. Set `rim_scale` in `build_wheels.py` to adjust that ratio.

The SVG masters use the existing wheels' style: a circular black tire,
restrained concentric shading, repeated details and transparent surroundings.
Both tires have twenty shallow tread teeth for a road-truck appearance.
Their height is 30% of the earlier off-road tread; change `TREAD_HEIGHT_SCALE`
in the builder to tune it. Tooth tips stay within the original radius of 600 pixels.
Canvas: 1254 x 1254, center (627,627), tire radius 600. PNG pixels have exact
horizontal and vertical reflection symmetry. No image generation is used.

Regenerate with `python ArtSource/Puncher/build_wheels.py` (Pillow, NumPy,
Microsoft Edge). Existing Unity metadata is preserved. New sprites use a
centered pivot and 1300 pixels per unit, matching the current Bouncer wheels.

## Vehicle prefab

`Assets/Vehicle/Puncher/Puncher.prefab` is an independent Car prefab based on
Bouncer. It is listed in the SampleScene garage and TerrainWorkshop vehicles.
The original chassis PNG is unchanged; it imports as a single centered sprite
at 250 pixels per unit. The polygon hull follows the body and wheel arches.
Both wheels drive, with continuous collision detection on all rigidbodies.

| Setting | Puncher |
| --- | ---: |
| Chassis mass | 150 |
| Each wheel mass | 15 |
| Total mass | 180 (Bouncer: 150) |
| Tire radius | 0.56 |
| Motor torque per wheel | 2500 |
| Forward/reverse motor speed | 1500 / 700 |
| Brake / engine brake torque | 1200 / 40 |
| Airborne body torque | 240 |
| Center of mass lowering | 0.2 |
| Suspension frequency / damping ratio | 7 / 0.7 |

Grip, ABS, rebindable controls, durability, airborne drag and wheel sounds use
the existing vehicle scripts. Engine Sound shares Bouncer's prepared loops;
its sample slots remain editable on Puncher. `Preview.png` captures the assembled
chassis and wheels at their authored size for garage/configuration displays.

Verified in an isolated Unity 6000.3.2f1 project: 21 checks covering asset and
script references, total mass, collider fit, suspension anchors, settling,
forward acceleration, braking, reverse and transformation capture.
