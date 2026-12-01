# Breakable road obstacles

Drag any of these prefabs into a level. Their origin is at the bottom of the artwork, so place it near the road surface.

| Prefab | Health | Rigidbody mass | Behaviour |
| --- | ---: | ---: | --- |
| `FallenTree.prefab` | 110 | 160 | Heavy but pushable; breaks into four log sections. |
| `GiantBoulder.prefab` | 300 | 1400 | Resists lighter cars; gains cracks and breaks into eight rocks. |
| `WoodenBarricade.prefab` | 35 | 18 | Easy to ram through; seven boards scatter separately. |
| `ConcreteRoadblock.prefab` | 420 | 1100 | High resistance and health; gains cracks and breaks into nine chunks. |

All four inherit `Obstacle`: they use its health bar, impulse damage and existing rule that other `Obstacle` objects do not damage one another. Their colliders and debris use the existing **Obstacle** layer, so wheels retain the special grip on obstacles. Slow pushing below **Minimum Impact Speed** does not damage them. They are dynamic rigidbodies; powerful vehicles can shove even the heavy props.

Their **Breakable Obstacle** Inspector exposes health, impact thresholds, damage per impulse, fracture count, scatter speed, upward speed, spin, lifetime and crack appearance. Adjust the Rigidbody's mass and each collider's Physics Material to tune resistance. Obstacles allow Z rotation, including intact boulders and concrete barriers; any rotation lock is cleared when an obstacle is enabled. Position constraints remain as configured. Pieces retain the original image, carry the obstacle's momentum, collide with terrain, fall under gravity and fade away after 12 seconds.

Debris colliders follow the current sprite's physics silhouette, clipped to each fragment's cut. Transparent margins do not become solid collision boxes, and replacing artwork or changing its pivot/PPU updates the breakup outline automatically. Meshes and colliders use the same world transform, including flipped, rotated and scaled artwork. Fragment masses share the original obstacle's mass according to their visible physical area.

When a barricade breaks, crossed boards are separated into non-overlapping
positions before their first physics step. The release also checks the ground
and nearby solid objects, including the vehicle that broke it. This prevents
the attached cross-braces from becoming intersecting independent bodies.

Whole planks reuse the original sprites and shared materials instead of creating
fragment meshes on impact. The release solver caches hull projections and nearby
solid bounds, performs detailed casts only when needed, and synchronizes physics
transforms at the start and end. Cleared boards remain protected by swept moves;
their colliders, mass, scatter, gravity and final fade are preserved. Sheared
artwork uses the baked mesh path to keep its collider aligned. The Unity Profiler
sample **Obstacles.Separate detached planks** measures the release solver.

In Play Mode, the component's context menu offers **Test → Deal 25 damage** and **Test → Break apart**. No weapon controls are added to existing vehicles.

`ObstacleProjectile.prefab` is a small reusable bullet for a weapon system. Its swept circle cast prevents it tunnelling through thin colliders. It ignores triggers (including water) and the firing object's hierarchy, deals damage once, applies a small impact impulse and despawns. Damage, speed, lifetime and impulse are Inspector fields. **Damage Target** defaults to Obstacles; Vehicles subtracts vehicle durability, and Both supports both categories. Optional impact animation and launch/impact audio are Inspector references. A weapon can spawn it and call:

```csharp
var bullet = Instantiate(projectilePrefab, muzzle.position, muzzle.rotation);
bullet.GetComponent<ObstacleProjectile>().Launch(muzzle.right, vehicle.transform);
```

The four transparent PNGs in `Sprites/` were generated with the built-in image generation tool. The barricade is assembled from the generated plank sprite. Source prompts are in `ArtSource/Obstacles/prompts.json`. Sprite slicing trims transparent padding without editing the original PNGs, and uses uncompressed textures with a 4096 maximum size.

**Tools → Obstacles → Rebuild Generated Prefabs** reconstructs these prefabs and their materials from the images. It resets the generated prefab settings to the defaults above; make variants if you want to preserve custom tuning while rebuilding.

## Tank

Place `Tank/Tank.prefab` on the road, or assign it to an `EnemySpawner`.
It faces left by default; set the root X scale to positive to face right.
The hull has a Dynamic Rigidbody2D with gravity, a mass of 2000, free rotation,
interpolation and continuous collision detection. It falls onto the road, rests
against colliders and tilts with slopes. There is no driving AI or wheel motor;
only the barrel is animated by aiming.
Damage Per Impulse defaults to 0.01 for the heavy dynamic hull, allowing normal
placement falls to settle without immediately destroying the tank.
It inherits obstacle health, collision damage, health bar and destruction behavior,
so existing player missiles can target and destroy it.

The **Tank Obstacle** Inspector controls elevation limits, aiming speed, firing
range, movement prediction, reload time and initial firing delay. Its default
range is 6–70 metres, with a shot every 2.5 seconds while aimed and unobstructed.
It follows Stage Controller's current physical vehicle, including transformations;
**Player** is an optional override. Terrain blocks firing; water triggers do not.

`Tank/TankShell.prefab` controls shell damage (18 durability), speed (55 m/s),
lifetime and impact force. Shells spawn at firing time and reuse the existing
small explosion animation, the tank's `4_tank.wav` firing audio and Explosion 2 audio.

The original body PNG includes a gun. Its custom Sprite Editor outline excludes
that painted gun; the separate barrel sprite rotates around **Barrel pivot**.
Both original PNGs remain unchanged. **Muzzle** marks the projectile spawn point.

**Tools → Obstacles → Rebuild Tank Prefab** rebuilds the default setup using
Inspector references in **Project Build Assets**. Use a prefab variant to retain
custom settings when rebuilding.

## Wooden ramps

`Ramps/SmallRamp.prefab`, `MediumRamp.prefab` and `LargeRamp.prefab` use the
three supplied PNGs at the same pixels-per-unit, keeping their relative sizes.
Their widths are approximately 4.5, 7.3 and 10.1 metres. The origin is at the
lower left of the visible artwork; place it on the road and face it to the right.

Their solid polygon colliders follow the curved launch decks. They are static
obstacles, so vehicles cannot push them away, and impact damage is disabled so
driving over them is safe. Existing weapons can destroy them; health is adjustable
in the Inspector. Health bars are off by default.

**Tools → Obstacles → Rebuild Ramp Prefabs** rebuilds the prefabs using **Ramp art**
and **Ramps** references in **Project Build Assets**. The original PNGs are kept
unchanged. Make prefab variants to retain custom settings through a rebuild.

**Tools → Terrain → Add Ramps and Open Water to Selected Level** appends the
coastal section to a selected three-iteration level prefab and distributes six
ramps on clear, dry approaches. Ramps are children of terrain chunks, so they
stream together. Repeating the command refreshes these ramp placements without
appending the coastal section again.
