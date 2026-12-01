# Family Car

FamilyCar.prefab uses the regular Car / Vehicle systems, two suspension wheels,
and Hill Car's drivetrain settings and eight prepared engine recordings.
The chassis Rigidbody mass is 50; each wheel keeps Hill Car's mass of 5
(total mass 60). Both axles are driven, with the shared W/S controls, wheel grip,
durability, airborne drag, recovery and transformation capture support.

Wheel.png is an original 1254 x 1254 transparent wheel with 48 repeated chrome
vents, a domed hubcap, a cream whitewall and a road tire, based on the supplied
wagon wheel reference. Both axes are exactly symmetrical. The circle collider
matches the visible tire radius of 0.42 world units.

The supplied Chassis.png pixels are unchanged. The importer retains its existing
sprite GUID and file ID, centers the main slice, uses 350 PPU and preserves its
2172 x 724 resolution without compression. Live garage previews and icons use
the complete physical prefab; no separate complete.png is needed.

Rebuild wheel artwork: `python ArtSource/FamilyCar/build_wheel.py`.
The editable wheel source is ArtSource/FamilyCar/wheel.svg.
Rebuild the prefab: Tools > Vehicles > Build Family Car from Hill Car.
This explicit rebuild resets Family Car to the defaults above. It does not alter
Hill Car or copy its audio files; the existing prepared clips remain shared.

Registered at the end of the SampleScene garage catalog and Terrain Workshop
vehicle list, preserving all existing vehicle indices.
