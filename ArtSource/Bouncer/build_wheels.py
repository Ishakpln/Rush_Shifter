"""Build the two Bouncer wheel SVG masters with the approved six-vent layout.

Run from the project root: python ArtSource/Bouncer/build_wheels.py
SVGs use the same 1254px canvas and 600px outer radius as the existing wheels.
"""
from pathlib import Path
import re
import sys
import uuid

HERE = Path(__file__).resolve().parent
PNG_NAMES = {'front': 'Front wheel.png', 'rear': 'Rear wheel.png'}


def gradient(name, radius, stops):
    return f'<radialGradient id="{name}" gradientUnits="userSpaceOnUse" cx="0" cy="0" r="{radius}">\n' + "\n".join(
        f'  <stop offset="{position}" stop-color="{color}"/>' for position, color in stops
    ) + '\n</radialGradient>'


def repeats(name, count, phase=0):
    return "\n".join(f'<use xlink:href="#{name}" transform="rotate({phase + i * 360 / count:g})"/>' for i in range(count))


COMMON = "\n".join([
    gradient('tire', 600, [(0,'#1c1f23'),(.60,'#1c1f23'),(.66,'#272b30'),(.78,'#30353a'),(.88,'#2b3035'),(.96,'#24282d'),(1,'#15181d')]),
    gradient('rim', 357, [(0,'#8b959e'),(.83,'#8b959e'),(.88,'#d8dfe4'),(.91,'#f0f3f5'),(.945,'#9ca6ae'),(.975,'#dce2e7'),(1,'#717c85')]),
    gradient('front-face', 304, [(0,'#a4adb5'),(.30,'#c8d0d6'),(.64,'#c0c8ce'),(.83,'#a5afb8'),(.96,'#d0d8dd'),(1,'#8c97a0')]),
    gradient('front-dome', 224, [(0,'#d4dbe0'),(.4,'#c8d1d8'),(.78,'#b3bfc7'),(1,'#a1adb6')]),
    gradient('rear-bowl', 314, [(0,'#a5b1bb'),(.55,'#bfcad2'),(.70,'#a6b4be'),(.82,'#818f99'),(.92,'#66737c'),(1,'#b7c3cb')]),
    gradient('rear-face', 247, [(0,'#aebac3'),(.6,'#bcc6ce'),(.85,'#a1afb9'),(1,'#8896a1')]),
    gradient('center-cap', 86, [(0,'#b4bfc8'),(.68,'#a6b3be'),(.85,'#7a8996'),(1,'#ced6dd')]),
    gradient('black-hub', 139, [(0,'#26323c'),(.55,'#303e49'),(.88,'#23313c'),(1,'#45545f')]),
    '''<g id="tread-sector" stroke-linecap="round">
      <path id="tread" d="M 0 -586 L 0 -566" stroke="#12161a" stroke-width="6"/>
      <use xlink:href="#tread" transform="rotate(4.5)"/>
      <use xlink:href="#tread" transform="rotate(9)"/>
      <use xlink:href="#tread" transform="rotate(13.5)"/>
      <use xlink:href="#tread" transform="rotate(18)"/>
      <use xlink:href="#tread" transform="rotate(22.5)"/>
      <use xlink:href="#tread" transform="rotate(27)"/>
      <use xlink:href="#tread" transform="rotate(31.5)"/>
    </g>''',
])

TIRE = '''
    <circle r="600" fill="#101318"/>
    <circle r="592" fill="url(#tire)"/>
    <circle r="586" fill="none" stroke="#59626a" stroke-width="3" opacity="0.30"/>
    <circle r="560" fill="none" stroke="#59636d" stroke-width="3" opacity="0.20"/>
    <circle r="551" fill="none" stroke="#12171c" stroke-width="3" opacity="0.6"/>
    <circle r="537" fill="none" stroke="#78848e" stroke-width="2" opacity="0.10"/>
    <circle r="403" fill="none" stroke="#737e89" stroke-width="3" opacity="0.12"/>
    <circle r="391" fill="none" stroke="#14191f" stroke-width="5"/>
    <circle r="379" fill="none" stroke="#5b6671" stroke-width="3" opacity="0.22"/>
'''


def document(kind, definitions, face):
    return f'''<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink"
     width="1254" height="1254" viewBox="0 0 1254 1254">
  <title>Bouncer {kind} truck wheel</title>
  <desc>Transparent orthographic side-view game sprite. Center (627,627), outer radius 600.
    Six equally spaced vents at 60 degrees; ten lug nuts at 36 degrees.
    The vent sizes match the approved six-hole preview. Exact reflection symmetry.
    80 equally spaced tread marks. All shine is concentric or repeated per sector.
    No lettering, logos, valve stem, brake caliper, cast shadow or perspective distortion.</desc>
  <defs>
{COMMON}
{definitions}
  </defs>
  <g transform="translate(627 627)">
{TIRE}
{repeats('tread-sector', 10)}
    <circle r="367" fill="#10171d"/>
    <circle r="357" fill="url(#rim)"/>
    <circle r="350" fill="none" stroke="#ecf0f3" stroke-width="3" opacity="0.8"/>
    <circle r="335" fill="none" stroke="#6d7984" stroke-width="4"/>
{face}
  </g>
</svg>
'''


def main():
    HERE.mkdir(parents=True, exist_ok=True)
    front_defs = '''
    <g id="front-vent">
      <ellipse cx="0" cy="-307" rx="49.5" ry="23.1" fill="#131c22" stroke="#e0e6e9" stroke-width="3"/>
      <ellipse cx="0" cy="-307" rx="45.5" ry="19.1" fill="#1c272f"/>
    </g>
    <g id="front-lug" transform="translate(0 -151)">
      <circle r="28" fill="#76828d" stroke="#dde4e8" stroke-width="3"/>
      <circle r="22" fill="#182128"/>
      <path d="M 0 -17 L 14.722431864 -8.5 L 14.722431864 8.5 L 0 17 L -14.722431864 8.5 L -14.722431864 -8.5 Z"
            fill="#c0cad2" stroke="#77858f" stroke-width="2.5"/>
      <circle r="10" fill="#e2e7eb"/>
    </g>'''
    front_face = f'''
    <circle r="328" fill="#7e8a94"/>
    <circle r="322" fill="url(#front-face)"/>
{repeats('front-vent', 6)}
    <circle r="282" fill="none" stroke="#7e8d99" stroke-width="4"/>
    <circle r="273" fill="none" stroke="#e1e6ea" stroke-width="3" opacity="0.65"/>
    <circle r="235" fill="#8997a3"/>
    <circle r="228" fill="#dde3e7"/>
    <circle r="221" fill="url(#front-dome)"/>
    <circle r="213" fill="none" stroke="#e0e6eb" stroke-width="2" opacity="0.65"/>
{repeats('front-lug', 10)}
    <circle r="103" fill="#7b8995" stroke="#dbe1e6" stroke-width="4"/>
    <circle r="94" fill="#e3e8ed"/>
    <circle r="85" fill="url(#center-cap)" stroke="#5f707f" stroke-width="3"/>
    <circle r="72" fill="#8f9eaa" stroke="#d0d9e0" stroke-width="3"/>
    <circle r="62" fill="#8999a5"/>
    <circle r="54" fill="none" stroke="#b4c0ca" stroke-width="2" opacity="0.65"/>
'''
    rear_defs = '''
    <g id="rear-vent">
      <ellipse cx="0" cy="-288" rx="60.5" ry="30.8" fill="#101b22" stroke="#d8e1e7" stroke-width="3"/>
      <ellipse cx="0" cy="-288" rx="56.5" ry="26.8" fill="#182831"/>
    </g>
    <g id="rear-lug" transform="translate(0 -190)">
      <circle r="25" fill="#8999a5" stroke="#d7dfe5" stroke-width="2.5"/>
      <circle r="20" fill="#536573"/>
      <path d="M 0 -16 L 13.856406461 -8 L 13.856406461 8 L 0 16 L -13.856406461 8 L -13.856406461 -8 Z"
            fill="#c1ccd4" stroke="#7a8b98" stroke-width="2.5"/>
      <circle r="8.5" fill="#e1e7eb"/>
    </g>
    <g id="hub-bolt" transform="translate(0 -112)">
      <circle r="9" fill="#152129" stroke="#6f818f" stroke-width="2"/>
      <circle r="4.5" fill="#91a0ab"/>
    </g>'''
    rear_face = f'''
    <circle r="323" fill="#d6dfe5"/>
    <circle r="314" fill="url(#rear-bowl)" stroke="#5e707e" stroke-width="3"/>
{repeats('rear-vent', 6)}
    <circle r="253" fill="#647885"/>
    <circle r="246" fill="url(#rear-face)" stroke="#d6dfe6" stroke-width="3"/>
    <circle r="233" fill="none" stroke="#d6e0e6" stroke-width="3" opacity="0.7"/>
{repeats('rear-lug', 10)}
    <circle r="150" fill="#d3dde4" stroke="#6a7b89" stroke-width="4"/>
    <circle r="140" fill="url(#black-hub)" stroke="#111c24" stroke-width="5"/>
    <circle r="129" fill="none" stroke="#627584" stroke-width="3" opacity="0.55"/>
{repeats('hub-bolt', 10, 18)}
    <circle r="87" fill="#1c2a35" stroke="#526675" stroke-width="4"/>
    <circle r="73" fill="#455968" stroke="#121f28" stroke-width="4"/>
    <circle r="60" fill="#2e424f" stroke="#728592" stroke-width="3"/>
    <circle r="38" fill="#172631" stroke="#263a47" stroke-width="5"/>
    <circle r="23" fill="#101e28" stroke="#566c7b" stroke-width="3"/>
    <circle r="13" fill="#203340"/>
'''
    for kind, definitions, face in [('front', front_defs, front_face), ('rear', rear_defs, rear_face)]:
        path = HERE / ('wheel-' + kind + '.svg')
        path.write_text(document(kind, definitions, face), encoding='utf-8')
        print(path.relative_to(HERE.parents[1]))


def finish_pngs():
    """Finish headless SVG exports and write Unity Sprite import metadata."""
    import numpy as np
    from PIL import Image

    root = HERE.parents[1]
    for kind in ['front', 'rear']:
        path = root / 'Assets/Car/Bouncer' / PNG_NAMES[kind]
        pixels = np.asarray(Image.open(path).convert('RGBA'), dtype=np.uint32)
        assert pixels.shape == (1254, 1254, 4)
        # Average raster antialiasing over the vector's reflection symmetries.
        # Integer premultiplied sums preserve edge color and give exact matching
        # pixels in both axes, without changing the approved SVG geometry.
        views = [pixels, pixels[::-1], pixels[:, ::-1], pixels[::-1, ::-1]]
        alpha = sum(view[:, :, 3:4] for view in views)
        color = sum(view[:, :, :3] * view[:, :, 3:4] for view in views)
        result = np.concatenate([(color + alpha//2)//np.maximum(alpha,1), (alpha+2)//4], axis=2).astype(np.uint8)
        assert np.array_equal(result, result[::-1]) and np.array_equal(result, result[:, ::-1])
        assert result[0, 0, 3] == 0 and result[627, 627, 3] == 255
        Image.fromarray(result).save(path)

        metadata = Path(str(path) + '.meta')
        if not metadata.exists():
            template = (root / 'Assets/Car/Hypercar/wheel-symmetric.png.meta').read_text(encoding='utf-8-sig')
            template = re.sub(r'^guid: \w+', 'guid: ' + uuid.uuid4().hex, template, flags=re.M)
            template = re.sub(r'spriteID: \w+', 'spriteID: ' + uuid.uuid4().hex, template)
            template = re.sub(r'spritePixelsToUnits: [^\n]+', 'spritePixelsToUnits: 350', template)
            metadata.write_text(template, encoding='utf-8')
        print(path.relative_to(root), 'transparent, centered; exact horizontal/vertical raster symmetry')


if __name__ == '__main__':
    if '--finish-png' in sys.argv:
        finish_pngs()
    else:
        main()
