# Vehicle weapons

Prefabs are in **Assets/Warhead/Prefabs**:

- **Missile:** SuperJet homing missile; uses `missile.png`.
- **Bomb:** SuperJet gravity bomb; inherits the release point's velocity and
  angular velocity, then falls with quadratic air drag.
- **Hellfire:** helicopter homing missile; uses `hellfire.png` and the same
  tracking model as the SuperJet missile.
- **Hydra:** helicopter unguided rocket; uses `Rocket.png`. Its direction is
  captured at release and stays straight when the helicopter later turns.
- **Torpedo:** War Submarine underwater homing weapon; uses `Torpedo.png` and
  `AudioFX/Launcher/3_torpedo.wav`. Shares the bomb's explosion animation,
  explosion size and explosion sound.
- **Explosion:** Missile/Hellfire use the eight frames in `VisualFX/Explosion/1`.
- **ExplosionBig:** Bomb uses the twelve 320px frames in `VisualFX/Explosion/2_big`.
- **ExplosionSmall:** Hydra uses the eight 256px frames in `VisualFX/Explosion/3_kinda_small`.

Both aircraft use **left click for primary/homing** and **right click for
secondary/bomb or rocket**. Controls appear in the vehicle controls window and
can be rebound, including to mouse buttons. Holding a button repeats at the
mount's reload interval; detection does not automatically fire. Disabled,
transforming, paused and garage vehicles cannot fire.

Each mount's **Durability Cost** defaults to **10 points per successful launch**
for SuperJet missiles/bombs, Attack Heli Hellfire/Hydra and submarine torpedoes.
Holding fire spends this amount once per projectile, at the reload interval.
Blocked launches, reload waits and underwater-only weapons fired out of water
cost nothing. A last shot can use the remaining durability down to zero;
depleted vehicles cannot fire again. Costs are independent of the normal
per-second drain. Set a mount's cost to zero to disable its launch cost.

FutureCar's **Flight Maneuver Durability Drain Per Second** adds **2 points/s**
only while flying, holding thrust and commanding climb/descent together.
With the default normal drain of 1 point/s, this uses 3 points/s total.
Ground mode, neutral hovering and either thrust or climb/descent alone keep
the normal rate. Enemy projectiles reduce the same durability pool using their
**Damage** value (tank shells currently deal 18 points per hit), once per shot
even when a vehicle has multiple chassis/wheel colliders. Damage and costs
remain saved to the vehicle slot through recovery and transformations.

War Submarine uses **left click to fire a torpedo** (also rebindable). Its bow
release point must be underwater. Torpedoes inherit the submarine's motion,
accelerate from 5 to 20 m/s, and lock/reacquire submerged obstacles. With no
target they continue forward at their launch depth. Outside water their motor
and steering stop and gravity applies; propulsion resumes on re-entry.
They have a 1.5-second reload and a 15-second lifetime. Adjust the projectile's
flight fields or **Vehicle Weapons > Primary > Reload Time** to tune these.

Vehicle Weapons controls the two empty release points, projectile
prefabs, reload intervals, lock range and lock cone. Warheads are instantiated
only when firing; vehicles contain no mounted warhead objects or sprites.
Missiles lock immediately
if an active Obstacle is visible in range. Without a lock they initially fly
forward, scanning for a target; a lost target can be reacquired. Firing-vehicle
colliders and sensor triggers are ignored. Detection is confined to the firing
vehicle's scene.

Vehicle Warhead controls flight mode, launch/powered speed, acceleration, turn
rate, steering response, bomb drag, lifetime, damage, blast radius/impulse and
explosion size. Hits are swept with a circle before physics advances, including
the first tick after spawning. A direct hit deals full damage; nearby targets
receive radial falloff. Multiple colliders belonging to the same obstacle
receive one damage application per explosion. The firing vehicle is excluded.

Missile, Hellfire and Hydra have a **Warhead Afterburner** with the six looping
frames in `VisualFX/Afterburner/1`. The flame appears after launch, follows the
rear nozzle through turns, pauses/slows with gameplay, and disappears with the
projectile. Bombs have no afterburner. Adjust **Size**, **Nozzle Offset** and
**Frames Per Second** on each projectile prefab. **Tools > Vehicles > Rebuild
Warhead Afterburners** repairs only these visuals and preserves weapon tuning.

The explosion is animated once, pauses/slows with gameplay, then destroys
itself. The supplied frames keep a common canvas/pivot to prevent frame jitter.
The two new sheets use complete grid cells ordered left to right, top to bottom,
including sparks/smoke in each cell. All three effects share the emissive material.
Each projectile's **Explosion Prefab** and **Explosion Scale** select its effect
and size; the bomb's default effect is the largest. **Tools > Vehicles > Rebuild
Weapon Explosions** repairs the sheets and rebuilds the effects/references while
preserving aircraft, weapon physics, damage, audio and explosion-scale tuning.

Each projectile's **Vehicle Warhead > Audio** fields select its sounds and
separate **Launch Volume**, **Explosion Volume**, and **Falling Volume** settings:

| Weapon | Launch | Explosion | After release |
| --- | --- | --- | --- |
| Bomb | None | `AudioFX/Explosion/1.wav` | `AudioFX/Falling.wav` |
| Hydra | `AudioFX/Launcher/1.wav` | `AudioFX/Explosion/2.wav` | None |
| Missile / Hellfire | `AudioFX/Launcher/2.wav` | `AudioFX/Explosion/3.wav` | None |
| Torpedo | `AudioFX/Launcher/3_torpedo.wav` | Same as Bomb | None |

The falling clip plays once, follows its bomb, and stops on impact or removal.
Launch sounds stay at the release point; explosion sounds stay at the impact.
Their audio can finish after the projectile or explosion sprite disappears.
Sounds pause with gameplay and finish at the original pitch during slow motion.
**Audio Near/Far Distance** fade by X/Y listener distance, ignoring camera Z.
Sound objects stay in the firing level's scene and clean up after playback.
Setting a volume to zero disables that effect for that projectile prefab.
