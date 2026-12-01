# 4,200 m vehicle showcase

Open `LevelBackUp.prefab`, or assign it to **Source Level** in Terrain Workshop
and enter Play mode. The Terrain inspector and Workshop chunk selector can edit,
rebuild and preview its named sections using the existing tools. There are 41
streamed chunks with grass, asphalt and snow metadata and continuous road seams.

The demo has 10 vehicle slots, the maximum allowed for any level.
Number keys 1–9 select slots 1–9; 0 selects slot 10 (numpad keys work too).
Fill the slots in the level setup window before starting a normal run. Start with
Hill Car, then change vehicles at the route signs. Duplicate vehicles can also be
assigned if you prefer extra durability for a particular section.

| Distance | Section | Intended advantage |
| --- | --- | --- |
| 0–260 m | Meadow warm-up | Hill Car; gentle slopes and small bumps |
| 260–650 m | Sunset boulevard | Hypercar / Supercar; fast, smooth asphalt |
| 650–1,000 m | Aero waveway | Track Car; repeated asphalt crests and dips |
| 1,000–1,360 m | Axle breaker | Monster Truck; large, closely spaced bumps |
| 1,360–1,710 m | Scrapyard | Bouncer / Puncher; stacked crates and oncoming cars |
| 1,710–2,080 m | Frozen pass and marina approach | Low grip, climbing and a descent; Future Car offers an aerial option |
| 2,080–2,340 m | Marina | Boat; entry slope, open water and exit slipway |
| 2,340–2,860 m | Spillway run | Speedboat; acceleration canal, launch lip, dry gap and landing pool |
| 2,860–3,320 m | Deep gates | Submarine; dive below two rock barriers and rise over the seamount between them |
| 3,320–3,670 m | Storm canyon | Helicopter / Future Car; wide, deep canyon and steep exit |
| 3,670–4,090 m | Summit gauntlet | Rapid changes between ice, rough ground, scrap obstacles and asphalt waves |
| 4,090–4,200 m | Finish approach | A gentler finish after the hardest combined section |

The submerged barriers extend high above the surface. The route through them is
underwater: approximately 40 m deep at the first gate, rising over the central
seamount, then approximately 42 m deep at the second gate. Cyan guide beacons
mark the passage. These are physical terrain challenges, without vehicle-type
locks, teleporters or special demo-only vehicle behavior.

The level reuses the four Level3 background layers with horizontal repetition,
the existing Dynamic Water prefab and its sound/particle effects, enemy vehicle
spawners, Obstacle health/damage/death behavior, and the normal finish-line art.
Star targets are 7 / 10 / 15 minutes for three / two / one star.

The recipe is in `Assets/Editor/DemoLevelBuilder.cs`. To restore the original
layout after editing it, use **Tools → Terrain → Build 4200m Demo LevelBackUp**.
That command asks before replacing an existing demo prefab. Editing the saved
chunks directly does not require rebuilding the recipe.
