# Boat

`Boat.prefab` uses `Boat : Vehicle`, one Rigidbody2D on the root, and a polygon
collider around the hull. The hull receives buoyancy and drag from Dynamic Water.
Its lower center of mass helps it float upright without locking rotation.
Only Boat bodies use distributed lift: Buoyancy Samples (default 5) splits the
hull's local collider bounds into longitudinal columns. Each column receives
lift at its own submerged center according to its immersion and the local wave
height. A sinking stern gains support and opposes further bow rise. There is no
rotation lock or fixed pitch limit. Sample lift is divided by the sample count,
so adding samples improves coverage without increasing total buoyancy.

Buoyancy Multiplier (default 1) scales lift for this boat only. Increase it to
float higher, or set it to 0 to disable lift. Dynamic Water still supplies its
Buoyancy strength, Water Drag, Angular Drag, waves and sounds. Ordinary cars and
other rigidbodies retain their existing water behavior.

W applies forward thrust and S applies reverse thrust by default. Both actions
can be rebound in the garage. Reversing while moving forward slows the boat
before moving backward. Releasing the controls lets it coast under water drag.
Gas also raises the nose and Reverse lowers it while airborne, using Max Body Torque.

Tune Forward Thrust, Reverse Thrust, Max Forward Speed and Max Reverse Speed
on the Boat component. Speed limits constrain propeller acceleration; they do
not discard velocity supplied by collisions or vehicle transformations.
Propulsion uses AddForceAtPosition with local X at the hull collider's leftmost
vertex and local Y at its lowest vertex. The point follows the body's rotation and can naturally
pitch the bow up under forward thrust and down under reverse thrust.
Thrust Horizontal Offset adjusts the point from that left edge: 0 uses the
leftmost X, positive values move right, and negative values move left.
Thrust Height Offset raises or lowers that point along the boat's local up axis:
0 uses the lowest vertex height, 2 raises it by two physics units, and negative
values lower it. Both offsets can also be adjusted during Play mode.
Throttle Response Time controls how gradually the signed Throttle value moves
between reverse (-1), idle (0) and forward (1). ThrottleFraction is its unsigned
engine rev value. Both ramp even when the hull is outside water.

Thrust Only In Water is enabled by default. Its water check uses the exact
AddForceAtPosition point, including both offsets and the body's rotation.
That point must be inside an active Dynamic Water volume's sides/bottom and
at or below its current wave surface. Raising the point above water stops full
propulsion even if the hull is still submerged. A point inside water can propel
the boat even if its hull is above water. Hull contact still controls airborne
body torque independently.

While enabled, Out Of Water Thrust Multiplier scales the throttle when that
point is dry: 0 (default) means revving without propulsion, and 1 means full
thrust. A submerged thrust point always uses 1. Disable Thrust Only In Water to
allow full propulsion everywhere. Disabled controls and transformation always
stop propulsion. ThrustPosition and IsThrustPointInWater expose runtime telemetry.

Propeller Renderer, Stationary Propeller and Blurred Propeller are optional. They are assigned in
the prefab. Forward and reverse both use the blurred image while the throttle
is above idle, including its gradual release; disabled controls and transformation
use the stationary image. Swapping these sprites
preserves the authored Transform and each image's Pixels Per Unit and pivot.
Leave the renderer and sprites empty for a boat with no visible propeller.

Engine Sound uses the eight recordings in EngineSound/Loops, from idle to max.
Its revs follow ThrottleFraction rather than hull speed, including outside water.
The same recordings are assigned to SpeedBoat. Adjust Volume, Response Time and
Off Throttle Cutoff on Engine Sound; replace Samples and click Rebuild Engine
Loops to change recordings. Transformation audio fades and pause also apply.

Max Durability and Durability Drain Per Second control the lifetime of this slot
during gameplay. Workshop testing does not consume durability.

The complete sprite supplies the garage preview, and CarCollision forwards
finish-trigger events to the existing level controller.
