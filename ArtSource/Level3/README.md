# Level 3 background tiles

The third menu level is `Assets/Level/lv2/Level.prefab` (folders start at zero).
Its four existing background elements now reference the separate textures in
`Assets/Backgrounds/Level3/`, with horizontal repeating enabled for all four.
Their original transforms, pivot centering, offsets, scales and parallax factors
are preserved. Original source PNGs are unchanged and still used by other levels.

| Layer | Parallax factor | Output size | Width vs. original |
| --- | --- | --- | --- |
| Sky | 1.00 | 2090 × 941 | 1.25× |
| Mountains | 0.98 | 2508 × 941 | 1.5× |
| Hills | 0.92 | 4180 × 941 | 2.5× |
| Meadow | 0.70 | 6688 × 941 | 4× |

Artwork extensions were made with the built-in imagegen tool. The user explicitly
approved Python finishing to assemble the wider panoramas and match edge pixels.
`generation.json` records the prompts; `Generated/` contains the selected tool
outputs; `References/` contains references with invisible RGB cleared from
transparent areas. The source paths and SHA-256 hashes are in `backgrounds.json`.

Rebuild the PNGs and their import metadata from the project root:

```powershell
python ArtSource/Level3/build_backgrounds.py
```

Requires Pillow, NumPy and SciPy. The script keeps each original center, blends
generated side extensions along matched silhouettes, and matches both RGBA values
and flat first derivatives across the left/right wrap. No sprites are stretched
to get their final panorama width. The final transparent layers retain the
original 941-pixel canvas height and 100 pixels per unit. Imports allow up to
8192 pixels, use full rectangular sprites and no block compression, so Unity
preserves the panorama dimensions and edge matching.

`preview.png` shows the full tiles and an enlarged join between consecutive tiles.
