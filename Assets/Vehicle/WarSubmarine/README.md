# War Submarine

`WarSubmarine.prefab` uses Submarine with a mass of 160 and hull/sail colliders.

Default controls (rebindable in the garage): W rises, S dives, Space applies
forward thrust along the hull, and Left Control applies reverse thrust.
Holding Space and Left Control together cancels propulsion. Left click fires an underwater homing torpedo.
W/S also pitch the hull up/down, limited to
15 degrees, and releasing them returns it to level.

Releasing W/S captures the current world Y position. The depth controller
brakes vertical movement, then holds that depth. Forward thrust is independent
of depth control. Tune Forward Thrust, Reverse Thrust, Vertical Speed, response times and
Max Vertical Acceleration in Underwater Controls. Pitch limits/torque are in
Hover Body.

Controls require the body's center of mass to be inside an active DynamicWater
volume. Outside water, gravity and the shared airborne drag apply normally.
Active submarines handle their own neutral buoyancy; DynamicWater continues
to apply its usual drag, splashes and waves without adding a second lift force.
Boat and other vehicle buoyancy remain on their existing paths.

The existing Vehicle system handles durability, rebinding and transformations;
CarCollision forwards finish triggers. The garage displays the actual prefab
with passive physics; its selection icon is captured from the same assembly.

Sonar Audio on Submarine holds the Sonar Sound and Sonar Volume fields.
The assigned sonar loops while this is the player-controlled vehicle, including
outside water. It stops when switching vehicles and pauses with gameplay.

Vehicle Weapons uses an empty **Fuselage/Torpedo release point** at the bow.
The torpedo is instantiated only when firing, and the release point must be
underwater. Holding left click repeats every 1.5 seconds; the binding is editable
in Controls. Disabled controls, garage previews, pause and transformations block
firing. Torpedoes lock submerged obstacles and inherit the hull's motion.

The projectile is **Assets/Warhead/Prefabs/Torpedo.prefab**. Its Vehicle Warhead
component holds launch speed, powered speed, acceleration, turn rate, lifetime,
damage and audio volumes. It uses the new `3_torpedo.wav` launcher sound and the
bomb's large explosion visual, size and explosion sound. **Tools > Vehicles >
Build War Submarine Torpedo** rebuilds this setup while retaining existing
submarine physics and customized projectile flight/reload values.
