# Asset assignments

Use **Tools > Project > Edit Runtime Asset References** or **Edit Build Asset
References** to select the settings in the Inspector. Both assets are already
populated with the project's current assets. Drag a replacement into a field;
moving or renaming an assigned asset preserves the reference.

**Project Assets.asset** contains the shared rendering shaders, garage water
pool, airborne wind settings and shift styles. The wind profile contains its
animation frames, low/mid/high audio loops, speed thresholds and fade settings.
Each shift style has an editable name, description and
transition prefab. Keep its ID unchanged to preserve saved player selections;
duration remains on the transition prefab. The runtime settings asset is
registered in **Player Settings > Preloaded Assets** so its references are
available and included in player builds.

**Project Build Assets.asset** contains the editor builders' source art, sounds,
vehicle and obstacle prefabs, materials, terrain profiles, scene, cache folder
and outputs. Use **Filter references** to find a field. The displayed groups and
IDs identify builder inputs; they are independent of filesystem paths.
Existing build and repair menu commands use these assignments automatically.

For an output that has not been created yet, clear its Asset field and assign
an Output Folder and Output File Name. The builder records the new asset after
creating it, so subsequent renames also work. Builders retain their existing
rebuild behavior; a full rebuild still restores their authored defaults.

Engine Preparation Script is an external tool location, editable in the build
settings as a path relative to the project or an absolute path. Engine samples
remain assigned per vehicle in Engine Sound. Workshop save destinations remain
editable in the workshop; its allowed level folder is assigned in build settings.

Unity serializes these `.asset` files and their object references directly.
No hand-maintained JSON asset paths are required.
