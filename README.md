# RUSH: SHIFTER

A 2D vehicle transformation game made for **Game Off 2026**, with the theme **SHIFT**. Choose a loadout and switch vehicles during a run to cross rough terrain, travel through water, and take to the air.

The theme is part of the main mechanic: shifting changes the vehicle's size, movement, and available abilities. Choosing when to switch matters as much as driving.

## Playing the demo

The current version has **one playable level: Demo**. The other level cards are locked placeholders and do not unlock after completing it.

1. Browse vehicles in the garage, then select **Start** and **Demo**.
2. Drag vehicles into the available loadout slots. Levels support a maximum of ten slots.
3. Use **Controls** to review or change bindings, and **Shift** to choose a transformation style.
4. Start the run and reach the finish line. Completion time determines the star rating.

There are fourteen selectable vehicles, including road cars, trucks, boats, a submarine, a helicopter, a jet, and the Future Car with its driving and hover modes. Transformations require enough space for the selected vehicle.

Each active vehicle loses durability over time. Certain flight maneuvers, weapon launches, and incoming damage consume additional durability. Keep another usable vehicle in the loadout for when a slot is depleted.

The game uses a **desktop keyboard and mouse**. Touch controls are not included.

## Default controls

Vehicle bindings can be changed in the configuration screen. Saved bindings may differ from these defaults.

| Input | Action |
| --- | --- |
| **1–9**, **0** | Switch to loadout slots 1–10 |
| **W / S** | Drive and brake cars and boats; control pitch in aircraft and Future Car flight; rise and dive in the submarine |
| **Space** | Future Car forward thrust, jet afterburner, helicopter thrust increase, or submarine forward thrust |
| **Left Ctrl** | Jet airbrake, helicopter thrust decrease, or submarine reverse |
| **Tab** | Toggle Future Car driving / hover mode |
| **Left mouse button** | Fire missiles from the jet or helicopter, or torpedoes from the submarine |
| **Right mouse button** | Drop bombs from the jet or fire rockets from the helicopter |
| **R** | Recover a stuck vehicle near its current position |
| **Esc** | Pause or continue the run |

The pause menu also provides **Garage**, **Retry**, and **Continue**.

## Open the project

1. Clone this repository:

   ```sh
   git clone https://github.com/Ishakpln/Rush_Shifter.git
   ```

2. Install **Unity 6000.3.2f1** through Unity Hub. Include **WebGL Build Support** to create a browser build.
3. Add the cloned project in Unity Hub and open it with that Editor version. Allow Unity to restore the packages listed in `Packages/manifest.json` and import the assets.
4. Open `Assets/Scenes/SampleScene.unity` and enter Play mode to start in the garage.

Keep Unity `.meta` files with their assets so prefab, scene, and Inspector references remain connected. Generated folders such as `Library`, `Temp`, and `Builds` are excluded from version control.

## Build and preview WebGL

1. Stop Play mode.
2. Select **Tools → Build → Build WebGL**. The builder configures browser settings and uses the enabled scenes in Build Profiles.
3. Find the output in `Builds/WebGL`.
4. Serve that folder over HTTP. For example, with Python 3 installed, run this from the project root:

   ```sh
   python -m http.server 8000 --bind 127.0.0.1 --directory Builds/WebGL
   ```

5. Open `http://127.0.0.1:8000/` in a desktop browser with WebGL 2 support. Click inside the game to enable audio.

Opening `index.html` directly from disk does not provide the HTTP environment the browser build needs. Rebuild after changing code or assets before uploading a release.

To prepare the itch.io upload after building, run:

```sh
python ArtSource/package_webgl.py
```

This creates `Builds/Rush-Shifter-WebGL.zip`, with `index.html`, `Build`, and `TemplateData` at the archive root. It also makes the browser canvas fit the itch.io embed and fullscreen view. Upload the ZIP as an HTML game and enable browser playback. Publishing the itch.io project and submitting it to the [Game Off 2026 jam](https://itch.io/jam/game-off-2026) are separate steps from pushing the source to GitHub.

## Project layout

| Location | Contents |
| --- | --- |
| `Assets/Scenes/SampleScene.unity` | Garage, configuration, and gameplay entry scene |
| `Assets/Scenes/TerrainWorkshop.unity` | Terrain editing and vehicle testing scene |
| `Assets/Level/Main/LevelCopy.prefab` | Current Demo level |
| `Assets/Vehicle` | Vehicle prefabs, movement, durability, and transformation code |
| `Assets/Warhead` | Projectiles and vehicle weapon controls |
| `Assets/Obstacles` | Obstacle prefabs, including tanks and the monster |
| `Assets/UI` | Menus, HUD, fonts, and UI artwork |
| `Assets/Settings` | Inspector-assigned runtime and editor asset catalogs |
| `ArtSource` | Asset preparation tools and supporting documentation |

Shared asset references can be edited through **Tools → Project → Edit Runtime Asset References** or **Edit Build Asset References**. See the [asset assignment documentation](Assets/Settings/Asset%20References%20README.md).

The existing prepared engine loops are included. Regenerating them with **Rebuild Engine Loops** additionally requires Python 3 with `numpy` and `scipy`; those tools are not needed to play the game.
