# Future Car

`Assets/Car/Future Car/FutureCar.prefab` is the complete playable vehicle.
It uses the authored chassis, preview and animation sprite import sizes.
The first frame of each sequence defines its size: changing only that frame's
Pixels Per Unit also resizes the remaining frames at runtime. Their authored
import settings stay unchanged. All prefab transforms remain editable.
The menu preview excludes the transparent 56-pixel strip below the tires in
its imported sprite rect, keeping the tires on the garage/configuration floor
without changing the image pixels, Pixels Per Unit or visible car size.

Move the Front wheel and Rear wheel objects to position the wheels, keeping
their Artwork children centred. This moves the rigidbodies with their visuals;
the chassis WheelJoint2D anchors and CircleCollider2D radii must also match.

Controls use the existing vehicle bindings:

- Gas / Brake: normal driving in ground mode; pitch control in flight.
- Transform: Tab by default; toggles ground and flying.
- Thrust: Space by default; force along the chassis' forward axis in flight.

The ground drivetrain, torque, braking, ABS and aerodynamic drag come from
`Car`. In flight, `Max AoA` limits pitch relative to level, defaulting to
plus/minus 15 degrees. Gas/Brake control pitch using the existing Max Body
Torque setting; releasing both returns the vehicle to level using the same
tilt torque and angular braking as pitching up or down.
Lift changes continuously from zero at full nose-down, through the vehicle's
weight at level, to twice its weight at full nose-up. Chassis and wheel masses
and gravity scales are all included. Max AoA zero locks level pitch with hover
stabilization. Neutral flight adjusts lift to brake vertical movement into a hover,
using the complete vehicle's momentum and weight. `Hover Stabilization Time`
sets the response time; lift remains between zero and twice the weight.
Space still adds forward force along the chassis, including in neutral flight.
Normal gravity/rotation behaviour returns in ground mode.

The combined Wingset (14 frames, `wingset_00` through `wingset_13`) and the
separate Tail stabilizer (7 frames) share one reversible transformation clock
with the folding wheels. The old separate Winglet object has been removed.
Wingset's first frame uses 500 Pixels Per Unit, matching the old wing at the
existing position and Transform scale. Later frame import sizes stay editable.
Their cropped sprite rects, pivots and differing Pixels Per Unit are accounted
for so the hinges stay fixed. Frame scaling is based on the original transform,
so reversing or repeating the animation cannot accumulate scale changes.
Each wheel has a separate Artwork child: the wheel rigidbody and
suspension joint keep working, while the artwork folds and a flat capsule
replaces the circular tire collider. Wheel motors disengage until unfolding
finishes. Stowed wheels match the chassis' angular velocity so the flat
hitboxes cannot keep spinning independently. Ordinary cars are unaffected.

## Wheel artwork

Nine transparent PNGs in `Assets/Car/Future Car/WheelAnimation` cover 0 through
90 degrees, at 11.25-degree intervals. Each has a 1254 x 1254 canvas, pivot at
(627,627), radius 600 and tire depth 240. The ground wheel uses exact repeated
24-sector geometry with concentric silver shading. Every PNG is exactly
left/right symmetric. The folding frames use orthographic cylinder projection;
they intentionally become flat instead of remaining circular.

`wheel_00.svg` through `wheel_08.svg` are the editable masters.
`build_wheels.py` rebuilds them and `wheel-sheet.svg`. Render the sheet on a
transparent 3762 x 3762 canvas, then finish with:

```
python ArtSource/FutureCar/build_wheels.py --finish path/to/wheel-sheet.png
```

This preserves existing Unity metadata on subsequent exports.
`preview.png` shows the nine wheel frames. `transformation.gif` shows the
assembled car deploying and retracting its wings and wheels.
