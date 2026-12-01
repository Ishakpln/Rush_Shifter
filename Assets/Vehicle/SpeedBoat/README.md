# Speed Boat

SpeedBoat.prefab uses Boat with a single dynamic Rigidbody2D and a polygon
collider following the hull. The cabin is excluded from buoyancy calculations.
The original Body.png import settings, pivot and 200 pixels per unit are preserved.
No visible propeller is required.
Boat's distributed buoyancy is enabled automatically with 5 samples along the
hull. Each responds to its own immersion, letting stern/bow lift oppose excessive
pitch. Buoyancy Multiplier defaults to 1; raise it for more lift on this boat.
Changing the sample count does not multiply total buoyancy. Other vehicle classes
keep their existing buoyancy, and water drag/splashes remain managed by Dynamic Water.

W goes forward and S reverses; bindings can be changed in the garage. The Boat
component also exposes airborne body torque, durability, thrust and speed limits.
Default mass is 80, forward thrust 3500, reverse thrust 1500, forward speed cap
30 m/s and reverse cap 12 m/s. Existing Dynamic Water supplies buoyancy and drag.
Propeller force acts at the hull collider's leftmost X and lowest vertex height, so propulsion
also creates a pitching moment instead of acting through the center of mass.
Thrust Horizontal Offset defaults to 0 at the left edge. Positive values move
the force point right and negative values move it left, along the boat's local axis.
Thrust Height Offset defaults to 0. Set it to 2 to raise the force position by
two physics units along the boat's local up direction; negative values lower it.
Throttle Response Time smooths forward, reverse and release. Out Of Water Thrust
Multiplier defaults to 0, so the throttle and engine can rev without propulsion
when the force position is dry. The exact thrust point, including both offsets,
is checked against active water boundaries and the current wave height. A wet
point uses a coefficient of 1. Hull contact still governs airborne body torque.
Engine Sound uses this boat's ten recordings in `EngineSound` (idle, 1 through 8,
then max), with prepared playback clips in `EngineSound/Loops`. It follows the
absolute throttle rather than the hull's speed. Rebuild Engine Loops regenerates
the assigned clips and their cycle metadata; use SpeedBoat's own recordings in
every slot when replacing samples.

The prefab is available in the garage and Terrain Workshop vehicle lists.
Water entry and surface sweep sounds are configured on DynamicWater, so they
work for this boat, other vehicles and physics objects without extra scripts.
