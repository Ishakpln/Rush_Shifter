# Horizontal background seams

All 13 PNGs in `Assets/Backgrounds` were checked at their left/right join.
The four `Level3/*-seamless.png` files already matched and were left untouched.
The other nine images now have matching RGBA edges and a flat derivative at the
wrap, including their transparent terrain silhouettes.

Only the outer 12.5% of each side (at most 256 pixels) is adjusted. The middle
of each image is byte-for-byte unchanged. Image dimensions, asset GUIDs, sprite
IDs, Pixels Per Unit, custom pivots and import size limits are preserved.

Repaired imports use full rectangular meshes, horizontal Repeat wrapping and
uncompressed textures so trimming or compression cannot introduce another seam.
The existing background movement, layer ordering and level prefabs are unchanged.

Rebuild from the project root:

```powershell
python ArtSource/BackgroundSeams/build_seams.py
```

Requires Pillow, NumPy and SciPy. Run this finishing step after the older Level3
or BackgroundExtensions builders. `Originals/` contains the nine images and
their import settings from before this repair; rebuilding starts from those
snapshots rather than blending the results repeatedly. If the artwork changes,
refresh its corresponding snapshot before rebuilding.

`results.json` lists every checked asset, hashes, modified border widths and
edge/center checks. Unity import and tiled-render validation is recorded under
`Library/CodexChecks/BackgroundSeams/`.
