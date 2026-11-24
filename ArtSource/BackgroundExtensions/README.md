# Nearest background layers: downward extensions

The nearest layer (lowest parallax factor) in each current level was extended:

| Level | Runtime image | Added image height | Added world height at authored scale |
| --- | --- | --- | --- |
| 1 / lv0 | Assets/Backgrounds/Close/Hill.png | 1000 px | 12 units |
| 2 / lv1 | Assets/Backgrounds/Intermiediate/city_ocean_parallax.png | 2400 px | 13.2 units |
| 3 / lv2 | Assets/Backgrounds/Level3/Meadow-seamless.png | 1600 px | 16 units |

Artwork was generated with the built-in image_gen tool, then assembled with
Python using the previously approved panorama-finishing workflow. Prompts
are in `prompts.json`; original images/import settings and generated artwork
are saved under `Level1`, `Level2`, and `Level3`.

All original pixels are preserved at the top of the enlarged images. The
new lower strips are opaque and have matching left/right edge pixels. Existing
horizontal seams in the originals are left unchanged. Image widths, Pixels Per
Unit, asset GUIDs, sprite IDs, parallax factors, offsets and prefab transforms
are preserved. Custom sprite pivots compensate for the added canvas below,
keeping the old artwork at its original world position. No runtime resizing
or camera-background handler was added.

`python ArtSource/BackgroundExtensions/build_extensions.py` rebuilds from the
saved originals and generated lower sections, without accumulating extensions.
Requires Pillow, NumPy and SciPy. `results.json` records sizes, pivots, hashes
and pixel checks. These finite extensions cover the current maximum zoom at
the starting framing; arbitrary camera positions can still leave finite art.
