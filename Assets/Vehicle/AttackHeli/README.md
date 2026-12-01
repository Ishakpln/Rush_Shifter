# Attack Helicopter

`AttackHeli.prefab` uses Helicopter, HelicopterVisuals and HelicopterAudio.
The authored fuselage and landing-gear artwork positions are preserved.

Default controls (rebindable in the garage): W pitches the nose up, S pitches
down, Space increases rotor lift, Left Control decreases rotor lift. Opposing
inputs cancel. Neutral pitch returns to level. Pitch is limited to 20 degrees.
Tilting directs rotor lift sideways; pitch down to travel forward.

Neutral rotor force balances the weight of the fuselage and both wheels, with
vertical damping to settle into hover. Increase/decrease thrust smoothly blend
to 1.6 / 0.4 times weight. Tune Rotor Lift and Hover Body on the Helicopter
component. Total initial mass is 110 (fuselage 100, each tire 5).

When the fuselage center of mass is below the dynamic water surface, rotor
lift, hover stabilization, flight vertical damping and pitch control stop.
Water buoyancy/drag, gravity and momentum continue normally. Rotor lift spools
back up smoothly once the fuselage center leaves the water. Wet wheels alone
do not disable flight.

The two WheelJoint2D suspensions roll freely with zero motor speed/torque and
motors disabled. The wheel images include struts, so HelicopterVisuals keeps
those images aligned with the fuselage while the physics tires rotate.
Artwork follows each CircleCollider2D's actual axle, including its offset from
the wheel object's pivot. Both joint anchors meet at that axle in the authored
pose, preventing wheel spin from swinging the whole strut around the hub.
On initialization the joint anchors follow each tire's current collider center,
so later collider adjustments cannot leave the suspension attached off-center.
The strut artwork is parented to the fuselage with its complete authored world
pose preserved, keeping tire rigidbody interpolation from rotating the strut.
This preserves the prefab's intentional backward tilt and all wheel placement.

HelicopterVisuals loops the medium main-rotor sheet at every thrust setting.
The landing wheels render behind the fuselage. Tail-rotor speed is constant. Trimmed sprite frames
are aligned to their original sheet cells to keep rotor hubs steady.

Max Pitch Angle is 20 degrees. Vertical Drag (default 1.5) adds damping to vertical
motion only, limiting climb/descent buildup without damping horizontal speed.

HelicopterAudio exposes Blade Sound, Turbine Sound and separate volumes.
The blade loop stays at its authored pitch. Increasing thrust adds 0.08 to the
turbine's authored pitch; neutral/decreased thrust return to normal smoothly.
Both loops use the existing vehicle-transformation audio fades and pause flow.

The garage uses the actual prefab with passive suspension and the stationary
`MainRotor/Still.png` and `TailRotor sitill.png` sprites. **Garage Rotor** and
**Garage Tail Rotor** on HelicopterVisuals select those images. Both keep their
authored hub placement and compensate for differences in sprite pixels per unit.
Gameplay uses the medium main-rotor sheet and animated tail-rotor sheet.
Selection icons are captured from this assembled garage pose.

The shared Vehicle system supplies durability, airborne drag, control rebinding,
momentum transfer and transformations.

Vehicle Weapons references the supplied Hellfire and Hydra projectile prefabs.
They are instantiated only when firing; the helicopter contains empty firing
points rather than mounted warhead objects or sprites.
**Left click** fires a homing Hellfire; **right click** fires a straight Hydra
along the helicopter's heading at release. Both can be rebound in the garage.
Holding a button repeats at its mount's reload interval. Target detection alone
does not fire. Tune the component's Primary/Secondary release points, prefabs,
reload intervals and acquisition settings; projectile/explosion settings are in
`Assets/Warhead/Prefabs`. Existing flight, rotor, audio and suspension tuning is
preserved.
