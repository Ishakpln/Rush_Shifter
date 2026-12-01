"""Prepare the supplied chassis and draw a centered, fivefold Track Car wheel.

Run from the project root: python ArtSource/TrackCar/build_art.py
Uses the same SVG -> headless Edge -> transparent PNG workflow as Supercar.
The source body is unchanged; only its black background is made transparent.
"""
from pathlib import Path
import os
import subprocess

import numpy as np
from PIL import Image, ImageFilter
from scipy.ndimage import binary_closing, binary_dilation, binary_fill_holes, label

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
DESTINATION = ROOT / 'Assets/TrackCar'
SIZE = 1254


def repeat(name, count, phase=0):
    return '\n'.join(f'<use href="#{name}" transform="rotate({phase+i*360/count:g})"/>' for i in range(count))


def wheel_svg():
    return f'''<svg xmlns="http://www.w3.org/2000/svg" width="1254" height="1254" viewBox="0 0 1254 1254">
    <title>Track Car five carbon aero blades</title>
    <desc>Original flat vector artwork. Five identical angular carbon panels on
    black spokes, fine steel rim edges, a compact drilled brake disc, and small
    red accents. No perspective, branding, fixed caliper or directional glare.
    Tire, rim, rotor and hub are concentric at 627,627.</desc>
    <defs>
      <radialGradient id="rubber"><stop offset="0" stop-color="#24262a"/>
        <stop offset=".9" stop-color="#282a2e"/><stop offset="1" stop-color="#16181b"/></radialGradient>
      <radialGradient id="rotor"><stop offset="0" stop-color="#5b5e62"/>
        <stop offset="1" stop-color="#797c7f"/></radialGradient>
      <radialGradient id="blade" gradientUnits="userSpaceOnUse" cx="0" cy="0" r="500">
        <stop offset="0" stop-color="#32363b"/><stop offset="1" stop-color="#575c61"/></radialGradient>
      <pattern id="weave" width="14" height="14" patternUnits="userSpaceOnUse">
        <path d="M -7 0 L 14 21 M 0 -7 L 21 14" fill="none" stroke="#b3b8bc" stroke-width="3" opacity=".09"/>
        <path d="M -7 7 L 7 -7 M 0 14 L 14 0 M 7 21 L 21 7" fill="none" stroke="#0e1115" stroke-width="3" opacity=".13"/>
      </pattern>
      <path id="panel" d="M -68 -170 L -236 -280 L -257 -422 L -129 -474 L 51 -312 L 77 -213 L 14 -167 Z"/>
      <g id="spoke" stroke-linejoin="round">
        <path d="M -42 -90 L -88 -179 L -245 -279 L -278 -444 Q -236 -479 -139 -496
          L 67 -318 L 90 -207 L 46 -107 Z" fill="#161a1e" stroke="#080b0f" stroke-width="8"/>
        <path d="M -253 -427 L -259 -441 Q -215 -472 -145 -482 L 62 -309"
          fill="none" stroke="#888e93" stroke-width="5"/>
        <use href="#panel" fill="url(#blade)" stroke="#969c9f" stroke-width="5"/>
        <use href="#panel" fill="url(#weave)" stroke="#272c31" stroke-width="2"/>
        <path d="M -225 -286 L -67 -182 L 12 -180 L 61 -219" fill="none" stroke="#73797e" stroke-width="3"/>
        <path d="M 46 -197 L 12 -153 L 22 -114" fill="none" stroke="#b4b8bc" stroke-width="5"/>
        <g fill="#737a80" stroke="#15191d" stroke-width="2">
          <circle cx="-235" cy="-411" r="4"/><circle cx="-132" cy="-458" r="4"/>
          <circle cx="-83" cy="-192" r="4"/><circle cx="49" cy="-224" r="4"/>
        </g>
      </g>
      <g id="holes" fill="#292d32" stroke="#96999d" stroke-width="1">
        <circle cx="0" cy="-341" r="5"/><circle cx="-43" cy="-313" r="5"/>
        <circle cx="43" cy="-313" r="5"/><circle cx="0" cy="-280" r="5"/>
      </g>
      <g id="bolt"><circle cy="-121" r="13" fill="#101318" stroke="#72797f" stroke-width="4"/>
        <circle cy="-121" r="5" fill="#8e252a"/></g>
      <path id="accent" d="M -40 -547 A 548 548 0 0 1 40 -547" fill="none" stroke="#bd333b" stroke-width="7"/>
      <path id="tread" d="M 0 -586 L 0 -572" stroke="#131519" stroke-width="5" stroke-linecap="round"/>
    </defs>
    <g transform="translate(627 627)">
      <circle r="600" fill="#111317"/><circle r="594" fill="url(#rubber)"/>
      {repeat('tread', 60)}
      <circle r="566" fill="none" stroke="#43474d" stroke-width="3"/>
      <circle r="549" fill="none" stroke="#171a1f" stroke-width="3"/>
      {repeat('accent', 5, 36)}
      <circle r="529" fill="#0c0f13" stroke="#383e44" stroke-width="5"/>
      <circle r="516" fill="#82898f" stroke="#191e23" stroke-width="4"/>
      <circle r="508" fill="#2d3339" stroke="#b6bbbf" stroke-width="3"/>
      <circle r="493" fill="#11151a" stroke="#596168" stroke-width="5"/>
      <circle r="367" fill="url(#rotor)" stroke="#252a2f" stroke-width="5"/>
      <circle r="357" fill="none" stroke="#969a9e" stroke-width="2"/>
      {repeat('holes', 15)}
      <circle r="201" fill="#454b51" stroke="#252b31" stroke-width="5"/>
      {repeat('spoke', 5)}
      <circle r="151" fill="#252b31" stroke="#0c1015" stroke-width="7"/>
      <circle r="141" fill="none" stroke="#5d656d" stroke-width="3"/>
      {repeat('bolt', 5, 36)}
      <circle r="87" fill="#101419" stroke="#959ca2" stroke-width="5"/>
      <circle r="76" fill="#252b31" stroke="#373f47" stroke-width="3"/>
      <circle r="52" fill="#1b2127" stroke="#626b74" stroke-width="3"/>
    </g></svg>'''


def prepare_body():
    image = Image.open(HERE / 'Chassis-original.png').convert('RGB')
    # Seal the narrow black outlines before flood filling. Keying every black
    # pixel would also erase the door seams and other intentional linework.
    visible = np.asarray(image).max(axis=2) > 12
    visible = binary_fill_holes(binary_closing(visible, iterations=3))
    groups, count = label(visible)
    areas = np.bincount(groups.ravel()); areas[0] = 0
    mask = binary_dilation(groups == areas.argmax(), iterations=1)
    alpha = Image.fromarray(np.uint8(mask) * 255).filter(ImageFilter.GaussianBlur(.4))
    image.putalpha(alpha)
    image.save(DESTINATION / 'Chassis.png')
    print('Chassis:', image.size, 'opaque bounds:', image.getbbox())


def main():
    DESTINATION.mkdir(parents=True, exist_ok=True)
    prepare_body()
    master = HERE / 'wheel.svg'
    master.write_text(wheel_svg(), encoding='utf-8')
    scratch = ROOT / 'Library/CodexChecks/TrackCarWheel'
    scratch.mkdir(parents=True, exist_ok=True)
    edge = Path(os.environ.get('PROGRAMFILES(X86)', 'C:/Program Files (x86)')) / 'Microsoft/Edge/Application/msedge.exe'
    raw = scratch / 'wheel-raw.png'
    subprocess.run([str(edge), '--headless=new', '--disable-gpu', '--disable-extensions', '--no-first-run',
        '--no-default-browser-check', '--hide-scrollbars', '--force-device-scale-factor=1',
        '--default-background-color=00000000', f'--window-size={SIZE},{SIZE}',
        '--run-all-compositor-stages-before-draw', '--user-data-dir='+str(scratch/'EdgeProfile'),
        '--screenshot='+str(raw), master.as_uri()], check=True, timeout=60, creationflags=subprocess.CREATE_NO_WINDOW)
    image = Image.open(raw).convert('RGBA')
    assert image.size == (SIZE, SIZE) and image.getpixel((0, 0))[3] == 0
    bounds = image.getbbox()
    assert abs((bounds[0]+bounds[2])/2 - SIZE/2) <= .5 and abs((bounds[1]+bounds[3])/2 - SIZE/2) <= .5, bounds
    image.save(DESTINATION / 'Wheel.png')
    print('Wheel:', image.size, 'five identical aero blades; centered radius 600')


if __name__ == '__main__':
    main()
