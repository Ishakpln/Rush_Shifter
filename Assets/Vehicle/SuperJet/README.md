# SuperJet

`SuperJet.prefab` uses the new `Plane` class and is registered in the main
scene and Terrain Workshop vehicle lists.

Controls are rebindable in the garage:

- **W / S:** smooth pitch up/down with equal strength at every airspeed,
  including when stationary. There is no helicopter-style angle clamp.
- **Space:** spool up thrust and afterburner; release to return to idle thrust.
- **Left Control:** smoothly deploy the airbrake.
- **Left click:** fire the homing missile, using `Warhead/missile.png`.
- **Right click:** release a gravity bomb.

Hold a fire button to repeat after the weapon's reload interval. Mouse clicks
over UI controls do not fire. Target detection alone never fires a weapon.

Plane physics use lift perpendicular to the airflow, profile/induced drag,
an angle-of-attack stall and wind-relative airspeed. Pitch control has a constant
target rate and response independent of speed, with no aerodynamic alignment
torque changing the controls at higher speeds.
The aircraft needs forward speed to stay up; it falls at rest, glides when
thrust is released, and loses lift when slowed too much or stalled. Its normal
rigidbody gravity remains enabled. The shared Vehicle airborne penalty is set
to zero for this prefab because Plane supplies its own aerodynamic drag.
When the fuselage center of mass is below the dynamic water surface, thrust,
lift, elevator control and airbrake forces stop. The afterburner flame and its
sound also stop. Gravity, momentum and the water's buoyancy/drag still act.
Flight resumes with the normal smooth throttle/elevator response on resurfacing;
merely dipping a wing or landing wheel into water does not disable flight.
The model uses the [NASA lift/drag equations](https://www1.grc.nasa.gov/beginners-guide-to-aeronautics/Lift-to-Drag-Ratio/)
with coefficients tuned for this game's scale rather than a specific real jet.

Tune **Plane** for wing area, incidence, stall angle, drag, elevator response,
thrust and airbrake strength. **Plane Audio** holds the constant processed
`Idle1.wav` loop, the processed combined afterburner loop, and both volumes.
Audio pauses with the game and follows the existing transformation fades.

**Plane Visuals** animates the six supplied frames in
`VisualFX/Afterburner/1`. Its **Garage Landing Gear Prefab** is instantiated
only for previews: gameplay has no wheel objects, wheel colliders or joints.
The garage plane drops onto two separate tire rigidbodies connected to the
fuselage by passive `WheelJoint2D` suspension, with flight/weapons/audio
disabled. The tire colliders are centered on the visible hubs, and the strut
artwork follows suspension travel while staying aligned with the fuselage.
Garage wheels remain locked. Tune **Garage Suspension Frequency** and
**Garage Suspension Damping** on **Plane Visuals** for stiffness and bounce.
The gear stations and collider radii match the current sprite PPU without
resizing the fuselage. **Tools > Vehicles > Rebuild SuperJet Garage Landing
Gear** updates only the gear prefab using the existing art and import settings.
The original chassis art is preserved; a complete sprite is added
alongside the existing slices, with its renderer facing right for gameplay.

**Vehicle Weapons** assigns missile/bomb prefab references, empty release transforms,
reload intervals, detection range and acquisition cone. Warheads are instantiated
only on firing, with no mounted weapon sprites in the vehicle prefab. Missile acquisition
checks line of sight and ignores the firing vehicle. Bomb velocity is copied
from the release point, including the aircraft's angular motion; its own
gravity and quadratic drag act afterward. Projectile prefabs and their damage,
blast radius, steering and drag settings are in `Assets/Warhead/Prefabs`.

Use **Tools > Vehicles > Rebuild Aircraft and Weapons** to regenerate the jet,
ordnance, effects and garage gear from the supplied source assets. This resets
generated jet/weapon tuning; the helicopter's existing flight and gear tuning
is preserved while its weapon mounts are updated.
