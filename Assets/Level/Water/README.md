# Dynamic Water

Drag **DynamicWater.prefab** into a level and position it over a basin.
The existing terrain stays in place. Keep water horizontal with positive
X/Y scale; use **Box Collider 2D → Edit Collider** to resize the rectangle.
Its top edge is the resting water level, and its bottom sets the volume depth.
Position the sides/bottom inside the terrain fill so it hides them, as in
the reference image. Rendering follows **Background -> Default (objects) ->
Water -> Terrain**. Existing terrain and new chunks automatically use the Terrain
sorting layer, so its fill hides the water rectangle's sides and bottom.
Background and vehicle sorting orders are preserved.

The Dynamic Water component controls:

- Surface/deep/foam colors and the thickness of the bright surface edge.
  Alpha (A) in Surface Color and Deep Color sets base water opacity: lower
  makes objects clearer; higher makes them dimmer and less clear.
- Depth Tint Distance controls how soon water approaches Deep Color: 90% of
  the tint is reached at this depth (4 world units by default). Depth Opacity
  adds absorption per world unit (0.22 by default), gradually hiding deeper
  objects. Increase it for murkier water, or use 0 to keep only the color alpha.
  Both follow the animated waterline, independently of the collider's total
  depth and the garage opening. With default colors, opacity rises from 0.35
  just below the foam to roughly 0.57 at 1 unit, 0.82 at 4, and 0.93 at 8.
- Point Spacing, Wave Speed, Spring Strength, Wave Damping and Max Wave Height.
  Higher damping settles waves faster. Idle Wave Height 0 gives a completely
  still surface after impacts settle; the default adds small idle ripples.
- Buoyancy (relative to each submerged body's weight), Water Drag and
  Angular Drag. Buoyancy 0 disables lift. Values above 1 allow floating.
- Impact Strength, Wake Strength, Minimum Splash Speed and Splash Droplets.
- Splash Density controls the additional spray and foam. Faster impacts produce
  larger bursts, capped at 768 spray particles and 320 foam particles per water.
- Moving Surface Spray adds continuous spray across the contact waterline.
  Surface Spray Rate sets the emission rate at Full Spray Speed, multiplied by
  Splash Density. Minimum Spray Speed suppresses spray when nearly stationary.
  Rate and launch speed rise with movement speed, with capped intensity. Fully
  submerged bodies do not emit spray above the waterline. Set the rate to 0 to
  disable moving spray while keeping impact splashes.
- Interaction Layers, to choose which dynamic rigidbodies receive water forces.
- Splash Sounds: one random clip on surface entry. Max Splash Volume caps the
  combined voices, and Full Splash Volume Speed sets how hard an entry must be
  to reach that cap. Gentle entries are quieter; exits do not replay entry audio.
- Surface Sweep Sound loops while a moving body intersects the waterline. It
  fades out when stopped, fully submerged, or clear of the water. Minimum Sweep
  Speed, Full Sweep Volume Speed, Max Sweep Volume and Sweep Fade Time are tunable.
  Each water uses one sweep loop, so extra wheels do not multiply its volume.
- Audio Near/Far Distance fade sounds using X/Y listener distance, ignoring the
  camera's Z depth. Both effects pause with the game and clean up with the water.
- Submerged Sound plays once per vehicle hull, including obstacles. Its highest
  collider point must be below the surface by Submerged Audio Depth (0.25 world
  units by default), so floating vehicles remain silent. Submerged Volume (0.3)
  and Submerged Fade Time control its level and entry/exit smoothing. Wheels do
  not add extra submerged loops. Automatic entry/exit spray covers the waterline
  between both hull intersections, including the middle, with an outer-bounds
  fallback for fast crossings.
  `Assets/AudioFX/WaterSubmerged/Loops/Submerged.wav` joins all four supplied
  recordings with crossfades and a blended loop seam. Rebuild it with
  `python ArtSource/prepare_submerged_audio.py` (NumPy and SciPy required).

Water is a transparent mesh drawn over objects and the background, and under
terrain. Its own color blends over whatever is visible behind it, including
props without colliders, captured vehicle pieces and other effects. The animated
mesh defines the waterline; anything above it stays unchanged. There is no
distortion or blur, and no sprite or material replacement on submerged objects.
It works in Edit mode and Play mode without scanning nearby sprites or generating
extra height textures. The existing 2D lights also light the Terrain sorting layer.

In Play Mode, **Test Splash** makes a wave and droplets without needing a
vehicle. **Settle Surface** clears impact waves. These changes follow normal
Unity Play Mode persistence rules.

The surface uses a damped spring chain with small stable substeps, capped at
256 segments. Entry/exit and motion near the surface create disturbances.
Buoyancy/drag use approximate submerged collider bounds, once per rigidbody;
chassis compound colliders do not multiply the force, and each wheel's own
rigidbody participates independently. Static objects and sensor triggers
are ignored. No Rigidbody2D settings are overwritten.
Boat bodies replace the single lift force with their own distributed buoyancy
samples. Each sample responds to its local immersion, using this water's Buoyancy
and the boat's Buoyancy Multiplier. Lift is divided across samples, so a boat never
receives both buoyancy models. Existing drag, splashes and wakes still run once
per body. Cars and other rigidbodies keep the original lift calculation.

The BoxCollider2D is a trigger, so the water is not a solid platform. The
water mesh, splash emitter and droplets are generated automatically; no
extra animation, texture or car-script changes are needed. Public methods
`Splash(worldPosition, velocity, radius)`, `ResetWaves()` and
`GetSurfaceHeight(worldX)` are available for other gameplay scripts.
`DynamicWater.IsPointUnderwater(worldPoint)` checks active Play Mode water
volumes at their current wave heights, including crests above the box trigger.
Boat propulsion uses this query at its force application point.
