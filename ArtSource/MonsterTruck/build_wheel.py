"""Build the monster truck wheel from SVG, matching the existing wheel artwork.

Run from the project root: python ArtSource/MonsterTruck/build_wheel.py
Requires Pillow, NumPy and Microsoft Edge (only used as an SVG renderer).
No image generation, downloaded textures, directional lighting or noise.
"""
from pathlib import Path
import os
import subprocess
import sys
import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SIZE = 1254
TARGET = ROOT / 'Assets/Vehicle/Monster Truck/Wheel.png'


def gradient(name, radius, stops):
    return f'<radialGradient id="{name}" gradientUnits="userSpaceOnUse" cx="0" cy="0" r="{radius}">' + ''.join(
        f'<stop offset="{offset}" stop-color="{color}"/>' for offset, color in stops
    ) + '</radialGradient>'


def repeat(name, count):
    return '\n'.join(f'<use xlink:href="#{name}" transform="rotate({i * 360 / count:g})"/>' for i in range(count))


def svg():
    gradients = '\n'.join([
        gradient('tire', 600, [(0,'#24282d'),(.43,'#24282d'),(.62,'#2b3035'),(.82,'#30353a'),(.95,'#292e33'),(1,'#1b2025')]),
        gradient('orange', 240, [(0,'#d76c23'),(.79,'#d76c23'),(.88,'#e3812e'),(.97,'#e9913d'),(1,'#c35f1d')]),
        gradient('hub', 72, [(0,'#35434e'),(.75,'#35434e'),(1,'#293640')]),
    ])
    return f'''<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink"
  width="1254" height="1254" viewBox="0 0 1254 1254">
  <title>Symmetric monster truck wheel</title>
  <desc>Orthographic transparent game sprite. Center (627,627), radius 600.
  Sixteen raised tread teeth, twenty beadlock fasteners, ten hub lugs.
  Exact 22.5-degree tooth repetition; deep gaps in the outer silhouette.
  Reflection symmetric in both axes. Flat facets, subtle concentric shade,
  restrained Bouncer-style highlights. No text, grain or directional reflection.</desc>
  <defs>
    {gradients}
    <clipPath id="tire-limit"><circle r="600"/></clipPath>
    <g id="tread" stroke-linejoin="round">
      <path d="M -77 -526 L -75 -575 Q -74 -585 -62 -587 Q 0 -600 62 -587
        Q 74 -585 75 -575 L 77 -526 Q 77 -516 65 -511 Q 0 -497 -65 -511
        Q -77 -516 -77 -526 Z" fill="#373d43" stroke="#12191f" stroke-width="8"/>
      <path d="M -65 -570 Q -64 -578 -55 -580 Q 0 -591 55 -580
        Q 64 -578 65 -570 L 63 -558 Q 0 -571 -63 -558 Z" fill="#4b535c"/>
      <path d="M -63 -552 L -65 -530 M 63 -552 L 65 -530"
        fill="none" stroke="#65717b" stroke-width="3" opacity=".23"/>
      <path d="M -60 -519 Q 0 -505 60 -519" fill="none" stroke="#262d34" stroke-width="5"/>
    </g>
    <g id="beadlock-bolt" transform="translate(0 -218)">
      <circle r="10" fill="#653b25"/>
      <circle r="7" fill="#aab6c0" stroke="#4f606e" stroke-width="1.5"/>
      <circle r="3.5" fill="#d7dfe5"/>
    </g>
    <g id="lug" transform="translate(0 -111)">
      <circle r="13" fill="#111c24" stroke="#60717e" stroke-width="2"/>
      <path d="M 0 -8 L 6.9282 -4 L 6.9282 4 L 0 8 L -6.9282 4 L -6.9282 -4 Z"
        fill="#a9b7c1" stroke="#778995" stroke-width="1.5"/>
      <circle r="3.5" fill="#d3dde4"/>
    </g>
  </defs>
  <g transform="translate(627 627)">
    <circle r="551" fill="#10161b"/>
    <circle r="543" fill="url(#tire)"/>
    <g clip-path="url(#tire-limit)">{repeat('tread', 16)}</g>
    <circle r="482" fill="none" stroke="#161d23" stroke-width="5"/>
    <circle r="471" fill="none" stroke="#626e78" stroke-width="3" opacity=".19"/>
    <circle r="455" fill="none" stroke="#141b21" stroke-width="3" opacity=".55"/>
    <circle r="290" fill="none" stroke="#121a20" stroke-width="7"/>
    <circle r="279" fill="none" stroke="#65737e" stroke-width="3" opacity=".22"/>
    <circle r="251" fill="#131d24" stroke="#0d151b" stroke-width="7"/>
    <circle r="240" fill="url(#orange)"/>
    <circle r="235" fill="none" stroke="#f3aa58" stroke-width="3" opacity=".65"/>
    <circle r="200" fill="#b2541b"/>
    <circle r="193" fill="#141e26" stroke="#ed923d" stroke-width="3"/>
    {repeat('beadlock-bolt', 20)}
    <circle r="178" fill="#1d2932" stroke="#3d4c58" stroke-width="3"/>
    <circle r="161" fill="#24323d"/>
    <circle r="148" fill="none" stroke="#141f28" stroke-width="4"/>
    <circle r="135" fill="none" stroke="#4c5e6c" stroke-width="2" opacity=".5"/>
    {repeat('lug', 10)}
    <circle r="82" fill="#182630" stroke="#566b7a" stroke-width="3"/>
    <circle r="72" fill="url(#hub)" stroke="#10202a" stroke-width="4"/>
    <circle r="59" fill="none" stroke="#708493" stroke-width="2" opacity=".55"/>
    <circle r="47" fill="#293b49" stroke="#1c2b36" stroke-width="4"/>
  </g>
</svg>'''


def main():
    master = HERE / 'wheel-symmetric.svg'
    master.write_text(svg(), encoding='utf-8')
    if '--svg-only' in sys.argv:
        return
    scratch = ROOT / 'Library/CodexChecks/MonsterTruckWheel'
    scratch.mkdir(parents=True, exist_ok=True)
    raw = scratch / 'raw.png'
    edge = Path(os.environ.get('PROGRAMFILES(X86)', 'C:/Program Files (x86)')) / 'Microsoft/Edge/Application/msedge.exe'
    if not edge.is_file():
        raise FileNotFoundError('Microsoft Edge is required for the SVG export.')
    subprocess.run([
        str(edge), '--headless=new', '--disable-gpu', '--disable-extensions',
        '--no-first-run', '--no-default-browser-check', '--hide-scrollbars',
        '--force-device-scale-factor=1', '--default-background-color=00000000',
        '--window-size=1254,1254', '--run-all-compositor-stages-before-draw',
        '--user-data-dir=' + str(scratch / 'EdgeProfile'),
        '--screenshot=' + str(raw), master.as_uri(),
    ], check=True, timeout=60, creationflags=subprocess.CREATE_NO_WINDOW)
    pixels = np.asarray(Image.open(raw).convert('RGBA'), dtype=np.uint32)
    assert pixels.shape == (SIZE, SIZE, 4), pixels.shape
    # Same premultiplied antialiasing finish as ArtSource/Bouncer/build_wheels.py.
    # Geometry is already reflection symmetric; this removes renderer rounding.
    views = [pixels, pixels[::-1], pixels[:, ::-1], pixels[::-1, ::-1]]
    alpha = sum(v[:, :, 3:4] for v in views)
    color = sum(v[:, :, :3] * v[:, :, 3:4] for v in views)
    rgba = np.concatenate([(color + alpha//2)//np.maximum(alpha, 1), (alpha+2)//4], axis=2).astype(np.uint8)
    assert np.array_equal(rgba, rgba[::-1]), 'Vertical reflection differs'
    assert np.array_equal(rgba, rgba[:, ::-1]), 'Horizontal reflection differs'
    assert rgba[0, 0, 3] == 0 and rgba[627, 627, 3] == 255
    bounds = Image.fromarray(rgba).getbbox()
    assert bounds is not None and abs((bounds[0]+bounds[2])/2-627) < .01
    assert abs((bounds[1]+bounds[3])/2-627) < .01
    Image.fromarray(rgba).save(TARGET)
    print(f'Saved {TARGET.relative_to(ROOT)}: 1254x1254, centered, transparent, exact X/Y raster symmetry')
    print('Existing Unity metadata, GUID, pivot and pixels per unit preserved.')


if __name__ == '__main__':
    main()
