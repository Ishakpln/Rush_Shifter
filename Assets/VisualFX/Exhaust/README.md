# Vehicle exhaust smoke

Bouncer and Puncher use VehicleExhaustSmoke on their root objects. Their Exhaust
Outlet children are attached to the chassis at the visible pipe openings: one
on Bouncer, two on Puncher. Move these children to adjust the emission positions.

Idle Rate and Throttle Rate control particles per second per outlet. Response
Time smooths the change under throttle. Smoke Color, Lifetime, Start Size and
Rise Speed control the appearance. The unlit material uses a soft procedural
cloud shape; no texture or image generator is needed.

Particles rise, expand and fade in world space, leaving a trail behind a moving
vehicle. Each outlet is limited to 96 live particles. Emission pauses with the
game and stops during transformations, when controls are disabled, or when the
outlet is underwater. The garage disables the emitter along with driving scripts.
