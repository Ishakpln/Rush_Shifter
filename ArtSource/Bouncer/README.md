# Bouncer wheel artwork

- `wheel-front.svg`: polished capped wheel, matching the left reference.
- `wheel-rear.svg`: recessed wheel with exposed dark axle hub, matching the right reference.
- Unity PNGs: `Assets/Car/Bouncer/Front wheel.png` and `Rear wheel.png`.

Both use the existing vehicle wheels' exact-geometry method: a transparent
1254 × 1254 canvas, center (627,627), circular tire radius 600, six identical
vents at 60-degree intervals, ten lug nuts at 36-degree intervals, and eighty
evenly spaced tread marks. Vent sizes match the approved six-hole preview:
front 99 × 46.2 pixels at radius 307; rear 121 × 61.6 pixels at radius 288.
Concentric shading provides a little shine without introducing uneven lighting.
There are no logos, lettering, calipers, valve stems or exterior shadows.

Existing Unity metadata, including asset GUIDs, pivots and the manually adjusted
pixels per unit, is preserved when exporting. Both PNGs have exactly matching
horizontal and vertical pixel reflections. The vent and lug rings each repeat
at their own angular spacing. Raster rotations have normal subpixel sampling differences.

`python ArtSource/Bouncer/build_wheels.py` rebuilds the SVG masters. Render each SVG
with a transparent background at 1254 × 1254, then run
`python ArtSource/Bouncer/build_wheels.py --finish-png` to finish the PNGs and create
any missing import metadata. Existing metadata is preserved on subsequent runs.
