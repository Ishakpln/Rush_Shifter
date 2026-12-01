# Supercar artwork and audio

Chassis.png restores the original charcoal/yellow body, side panels, spoiler and
Y-shaped rear lamp. The headlight uses a clean thin white LED in a dark housing.
The built-in imagegen edit removes only the baked wheels from the original source
car_outer_trim_removed.png. The current prompt is in chassis-prompt.txt.

wheel.svg is original vector artwork: five broad solid spoke sectors at 72-degree
intervals, each with adjacent carbon and silver faces, a bright rim lip, steel-gray
drilled brake disc and segmented yellow tire stripe. The close-up reference is
the guide for the wide blades, contrasting faces and dark spaces between them.
The disc radius is 370 against the tire's 600, matching the Hypercar proportion;
its muted gray face leaves a dark gap between the rotor and the rim.
There is no image generation in the wheel workflow. Its tire and hub share center
(627, 627), with outer radius 600 in a 1254-square transparent image.
Rebuild with `python ArtSource/Supercar/build_wheel.py` (Pillow, NumPy, local Edge).

engine-loops.json records cycle counts, source hashes and steady recording
regions for the eleven seamless stereo loops in EngineSound/Loops. Original WAVs
remain untouched. These use the existing prepare_engine_sounds.py processing.
