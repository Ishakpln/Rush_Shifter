# Dynamic Water

Drag **DynamicWater.prefab** into a level and position it over a basin.
The existing terrain stays in place. Keep water horizontal with positive
X/Y scale; use **Box Collider 2D → Edit Collider** to resize the rectangle.
Its top edge is the resting water level, and its bottom sets the volume depth.
Position the sides/bottom inside the terrain fill so it hides them, as in
the reference image. The default water sorting order is -1, behind terrain
and vehicles on the Default sorting layer.

The Dynamic Water component controls:

- Surface/deep/foam colors and the thickness of the bright surface edge.
- Point Spacing, Wave Speed, Spring Strength, Wave Damping and Max Wave Height.
  Higher damping settles waves faster. Idle Wave Height 0 gives a completely
  still surface after impacts settle; the default adds small idle ripples.
- Buoyancy (relative to each submerged body's weight), Water Drag and
  Angular Drag. Buoyancy 0 disables lift. Values above 1 allow floating.
- Impact Strength, Wake Strength, Minimum Splash Speed and Splash Droplets.
- Interaction Layers, to choose which dynamic rigidbodies interact with water.

In Play Mode, **Test Splash** makes a wave and droplets without needing a
vehicle. **Settle Surface** clears impact waves. These changes follow normal
Unity Play Mode persistence rules.

The surface uses a damped spring chain with small stable substeps, capped at
256 segments. Entry/exit and motion near the surface create disturbances.
Buoyancy/drag use approximate submerged collider bounds, once per rigidbody;
chassis compound colliders do not multiply the force, and each wheel's own
rigidbody participates independently. Static objects and sensor triggers
are ignored. No Rigidbody2D settings are overwritten.

The BoxCollider2D is a trigger, so the water is not a solid platform. The
water mesh, splash emitter and droplets are generated automatically; no
extra animation, texture or car-script changes are needed. Public methods
`Splash(worldPosition, velocity, radius)`, `ResetWaves()` and
`GetSurfaceHeight(worldX)` are available for other gameplay scripts.
