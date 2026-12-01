# Supercar

Supercar.prefab uses DownforceCar, two driven suspension wheels (AWD), and the
shared EngineSound component with the eleven prepared Supercar engine loops.
W accelerates and S brakes/reverses; controls use the existing garage rebinding.

DownforceCar is the renamed Hypercar class. Its original MonoScript GUID is
preserved so the existing Hypercar prefab keeps its downforce behavior too.
The artwork folder and display name of the existing Hypercar remain unchanged.

The chassis PNG faces left in source form. Its SpriteRenderer Flip X makes the
assembled vehicle face right; the hull collider and axle positions are mirrored
to match. Both new wheel sprites share the centered SVG artwork in Wheel.png.

Tune Downforce, Chassis, motor settings and active motors on DownforceCar.
The body and wheels retain the original Hypercar masses (20 + 5 + 5).
Suspension is 12 Hz with 0.9 damping. Chassis and wheel collision detection is
continuous. Durability, airborne drag, surface grip/audio and transitions use the
existing Vehicle and Wheel systems.

EngineSound/Loops contains seamless recordings from idle to max. Rebuild Engine
Loops in the Engine Sound Inspector after changing its Samples array.
