# Terrain builder

## Build and test in Play mode

Open `Assets/Scenes/TerrainWorkshop.unity`, or use **Tools > Terrain > Open
Terrain Workshop**. The scene has the follow camera, lighting, terrain artwork,
and all five existing player vehicles assigned. Enter Play mode to create a new
working level and its first 150-unit chunk.

The Game view contains the building panel and vehicle slot buttons. Number keys
also switch vehicles. While typing into a field, vehicle controls and slot
shortcuts are suspended. R resets the current vehicle at the selected chunk.

- **Add Chunk at Track End** uses the displayed generation settings and Surface.
  It appends after the last remaining chunk, regardless of the selected chunk.
  Start with roughly 100–200 units per chunk. Longer sections are automatically
  divided into children of at most 200 local units, preserving the generated
  curve; a single Add can therefore produce several chunks.
- **Previous / Next** select the current chunk and keep it available for editing.
  **Test From Selected Chunk** moves the test vehicle to its beginning.
- **Use Selected Chunk Settings** copies its original settings into the panel.
- **Next Chunk Profile** chooses the SpriteShape artwork for subsequent additions.
  For example, add chunks 1-20 with a grass profile, then choose a dirt profile
  and add chunks 21-25. Existing chunks retain their profiles. The picker is in
  the Game view and the Terrain Workshop Inspector during Play; Terrain Data
  also exposes it for Inspector-based building. The startup Profile field only
  supplies the first profile for a new terrain. Grip Surface is independent of
  artwork, so select both as appropriate. Use Selected Chunk Settings also copies
  that chunk's original profile into Next Chunk Profile.
  Add, rebuild and conversion prepare a cached road profile automatically: edge
  sprites use a top pivot and no borders, so their upper edge follows the collision
  spline. Sprite textures, PPU, fill artwork and original source assets stay intact.
  The generated edge sprites are saved inside the companion profile asset.
- **Rebuild Selected Chunk** changes its hills, bumps, seed and surface while
  keeping its assigned profile, both endpoints and their slopes. Length and Elevation Change remain
  determined by those endpoints, so later terrain stays connected.
- **Delete Selected Chunk** removes that chunk, including its surface type. Deleting
  an interior chunk leaves an intentional gap; later chunks keep their positions.
- **Repair Surface Rendering (All Chunks)** fixes older chunks whose edge sprites
  restart at each smooth control point and form spikes. It marks aligned handles
  as Continuous, preserving positions, existing handles, colliders and surfaces.
  It also applies the same edge-profile alignment to existing chunks without
  rebuilding their terrain. Original profile and sprite assets stay unchanged.
  Missing handles on smooth linear runs are restored
  from neighboring vertices without moving those vertices. The button reports how many points
  changed so a no-op is visible.
  Intentional sharp corners remain Broken. It supports Undo/Redo and is also
  available on the Terrain Data Inspector in Prefab Mode. Save the prefab after
  repair, or use Finish Terrain when repairing during Play.
- **Finish Terrain** saves the whole Level to the displayed prefab path, including
  inactive chunks, Start/Finish, level settings and authored backgrounds. It
  excludes test cars, the camera, workshop controls and runtime background repeat
  copies. Existing prefabs at the chosen path are overwritten when you click it.

**Save with Finish Terrain before stopping Play mode. Unsaved Play-mode work is
discarded by Unity.** You can keep editing after saving and click Finish again.
Saving is a Unity Editor feature; the workshop is not a standalone map editor.

To tune backgrounds during Play, select the working Level's **Backgrounds** object.
Arrange **Layers** from closest to farthest: index 0 uses world Z 101, index 1
uses Z 102, and so on. Repeat copies use the same Z as their original layer.
Parallax Factor stays independently adjustable for each layer.
Edit the **Background > Layers** list in the Inspector: Offset X/Y, Scale,
Parallax Factor and Repeatable update live. You can also move or scale a layer's
original sprite object in the Scene view; movement is captured into its offsets,
and direct scaling updates its base Transform scale. Edit original layer objects,
rather than the automatically generated `(Repeat)` copies. Click **Finish Terrain**
before stopping Play. The saved Level keeps these settings and base transforms,
without runtime repeat copies or camera-travel displacement. Saving retains the
current parallax origin so the live background does not jump after each save.

Before entering Play mode, assign **Source Level** on the Terrain Workshop object
to continue an existing complete Level prefab. Legacy single-shape terrain is
converted on the working copy, leaving the source asset untouched until you
explicitly save to its path. Leave Source Level empty to create a new map.
Future player prefabs can be added to the workshop's Vehicles array.
For an older prefab containing only Terrain (such as the standalone lv3 terrain),
use **Source Terrain** instead. It is wrapped in a Level, converted to chunks, and
its Start/Finish references are connected. Source Level takes precedence if both
are assigned.

The saved hierarchy is `Level > Terrain (TerrainData, TerrainStreaming) >
Chunk children`, with Start and Finish directly under Terrain. Backgrounds
remain under Level. Each chunk owns a SpriteShape and an open road-only edge
collider. Neighboring colliders share endpoint ghost vertices; fill-side walls
are excluded from collision. Road-only companion profiles under
`Assets/Level/ChunkProfiles` keep grass from drawing down internal chunk sides
without modifying the original art profile.

In the Terrain Data Inspector, expand **Chunks** to see every registered chunk.
Each row has a visibility checkbox and a **Select** button. Outside Play mode,
at most two previews can be visible: enabling a third hides whichever was enabled
first. Disabling and enabling a chunk again puts it last in that order.
**Hide All Previews** disables them all. These controls also work in Prefab Mode.
Selecting a chunk shows it and chooses it for Rebuild/Delete. You can also use
the named **Current Chunk** dropdown or **Previous / Next**. **Frame in Scene**
centers the Scene view on the selected chunk. **Use Selected Chunk Settings**
copies that chunk's settings and artwork into the settings fields before editing.
The Inspector and workshop share their current chunk selection during Play.

Finish Terrain saves chunks inactive and clears editor previews. Otherwise,
editor preview choices are saved with the scene/prefab. Visibility checkboxes
are read-only during Play, when gameplay streaming determines the active ground;
the two-preview limit applies only outside Play mode.
Assigning the gameplay/workshop camera and player automatically re-enables
streaming during Play, even if it was disabled for prefab inspection. In Edit
mode, assigning targets leaves the component's enabled state unchanged.
During Play, streaming enables the camera area, the player's horizontal area,
and a speed-dependent buffer in both travel directions. Ground below a flying
vehicle stays active. The selected workshop chunk is also kept available.
Ground supporting existing enemies and physics props stays active as well, so
off-screen actors cannot fall through an unloaded section. Finish Terrain restores
the initial poses of those level-owned physics objects rather than saving their
test-drive displacement.
Streaming uses an ordered chunk index rather than scanning all geometry each
frame. Inactive chunks still consume memory; this is activation streaming.

Add the saved prefab's **Level** component to the normal Level Scene Manager's
**Levels** list when you want it in level selection. Normal gameplay uses the
same streaming component automatically.

## Enemy spawners

Place an empty GameObject under **Level** (alongside Terrain, outside the chunk
children), add **EnemySpawner**, and assign the complete enemy prefab to
**Enemy Prefab**. Position this marker where the car should appear. Set **Trigger
Distance** to the desired world-space XY distance; **Player** can stay empty.
It follows the current player automatically, including vehicle switches.

Each spawner creates one enemy per run when the player enters its radius and
starts its EnemyCar motors. Speed, torque and powered wheels stay on the enemy
prefab. Existing lv1 enemies have been replaced with spawners at their original
positions. Ground is enabled before spawning, and the streaming component keeps
support under spawned enemies if they drive beyond the player's camera range.
Restarting/unloading the level removes those instances. Finish Terrain saves
spawner markers, not the cars spawned during testing.

## Existing terrain in the Inspector

On a legacy Terrain Data component, **Convert Existing Road To Chunks** preserves
the road curve and markers, splits long Beziers, assigns the selected Surface,
and replaces the single renderer/collider with child chunks. Conversion supports
Undo/Redo. Save your scene or prefab afterwards. The chunked Terrain Data
Inspector offers Add, Rebuild Current and Delete Current Chunk; the workshop
provides the live test view; the Inspector allows up to two editor previews.

The original single-shape tools below remain available for unconverted levels.

Use the Terrain Data component's Inspector on a scene object or on the Terrain
child opened in Prefab Mode. The object also needs a Sprite Shape Controller;
assign its Sprite Shape profile to choose the road and fill artwork.

1. Expand **Terrain Builder > Section Settings**.
2. Choose a start point and section length, then click **Build New Terrain**.
   This replaces the spline with a new filled, closed track.
3. Change the length, hills, bumps, elevation change or seed, then click
   **Extend Terrain**. Repeat for additional sections with different settings.
4. Save the scene or prefab. Each build supports a single Undo/Redo operation.

**Delete Last Section** rolls back the most recent build or extension, restoring
the exact previous spline, collider and moved markers. Click
again to remove another step. The history is saved in the scene/prefab and works
after reopening Unity. Deletion also supports Undo/Redo. Builds made before this
feature have no saved history; that existing terrain is the initial baseline.

Surface types (Grass, Snow, Asphalt or None) are stored on each TerrainChunk.
The chunk builder assigns the selected Surface when adding or rebuilding a chunk;
tires read the chunk attached to their contacted collider. None or a missing chunk
means no configured surface. There is no surface lookup by X coordinate.
For a single SpriteShape layout, **Convert Existing Road To Chunks** assigns the
currently selected Surface to all resulting chunks. Use the chunk builder to
create sections with different surface types.

All dimensions use the Terrain object's local units. Start Point applies to
Build New; Extend continues from the right endpoint and matches its slope.
Hill Height/Width control the broad terrain variation. Bump Height/Width add
smaller variation. Elevation Change raises or lowers the section's endpoint.
Flat End Length provides level pads, and can be zero for rolling sections.
Point Spacing controls spline-point density. Seed makes the same section
repeatable; change it for a different pattern.

Two seeded Perlin-noise layers generate the heights. Smooth endpoint blending
joins the sections, while monotone Hermite tangents avoid overshooting local
peaks and valleys. Existing road points are preserved by Extend; only the join's
outgoing tangent and the lower fill boundary are adjusted. Rebuild Smooth
Collider runs automatically after each successful build.

The smooth collider uses adaptive curve sampling and removes redundant points
across the finished outline. Straight stretches use only their endpoints, even
if they are very long. Collider Point Spacing controls the precision: the curve
approximation and simplification together allow at most 1% of that value as
world-space positional error. Smaller values preserve finer curves at the cost
of more collider points. Terrain Data shows the active collider point count;
rebuild existing colliders once to apply this optimization. The terrain's visible
spline and artwork are unchanged by rebuilding the collider.

With Move Level Markers enabled, Build New positions the assigned Start marker
above the starting pad and the assigned Finish trigger near the end. Extend
moves only Finish. Assign these Terrain Data references if marker placement is
wanted; the builder does not create level objects, enemies or backgrounds.
Start Clearance controls the spawn-marker height.

Extend supports ordinary left-to-right open tracks and closed filled terrain
with identifiable left/right end caps. It rejects loops and ambiguous shapes
instead of guessing which surface to extend. Build New creates a compatible
shape. Direct Project-window prefab edits and builds in Play mode are disabled.
