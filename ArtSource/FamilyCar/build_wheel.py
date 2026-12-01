"""Draw the Family Car's symmetric whitewall/chrome wheel using the existing
SVG -> headless Edge -> PNG pipeline. The supplied chassis is never edited.

Run: python ArtSource/FamilyCar/build_wheel.py
Requires Pillow, NumPy and Microsoft Edge.
"""
from pathlib import Path
import os
import subprocess

import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SIZE = 1254


def wheel_svg():
    spokes = '\n'.join(f'<use href="#vent" transform="rotate({i * 7.5:g})"/>' for i in range(48))
    return f'''<svg xmlns="http://www.w3.org/2000/svg" width="{SIZE}" height="{SIZE}" viewBox="0 0 {SIZE} {SIZE}">
    <title>Family Car concentric whitewall and chrome turbine wheel</title>
    <desc>Original vector artwork based on the supplied wagon wheel reference.
    Forty-eight identical narrow radial vents, polished concentric chrome rings,
    a smooth domed hubcap, cream whitewall and a road tire. Exact horizontal and
    vertical symmetry, center 627,627, outer radius 600. No perspective, lettering,
    logos, fixed brake caliper, exaggerated tread or exterior shadow.</desc>
    <defs>
      <radialGradient id="rubber" gradientUnits="userSpaceOnUse" cx="0" cy="0" r="600">
        <stop offset="0" stop-color="#252526"/><stop offset=".78" stop-color="#29292a"/>
        <stop offset=".92" stop-color="#2c2c2d"/><stop offset="1" stop-color="#1c1d1e"/>
      </radialGradient>
      <radialGradient id="chrome" gradientUnits="userSpaceOnUse" cx="0" cy="0" r="400">
        <stop offset="0" stop-color="#babcbf"/><stop offset=".86" stop-color="#b3b5b8"/>
        <stop offset=".90" stop-color="#707478"/><stop offset=".94" stop-color="#e5e6e6"/>
        <stop offset=".97" stop-color="#f2f2ef"/><stop offset="1" stop-color="#8d9094"/>
      </radialGradient>
      <radialGradient id="spoke-face" gradientUnits="userSpaceOnUse" cx="0" cy="0" r="356">
        <stop offset="0" stop-color="#d6d7d6"/><stop offset=".47" stop-color="#c7c9ca"/>
        <stop offset=".88" stop-color="#acafb2"/><stop offset="1" stop-color="#d6d7d6"/>
      </radialGradient>
      <radialGradient id="hub" gradientUnits="userSpaceOnUse" cx="0" cy="0" r="123">
        <stop offset="0" stop-color="#d4d7d8"/><stop offset=".70" stop-color="#d0d3d5"/>
        <stop offset=".84" stop-color="#b6babe"/><stop offset=".93" stop-color="#edf0ef"/>
        <stop offset="1" stop-color="#a4a8ac"/>
      </radialGradient>
      <path id="vent" d="M -5 -157 L -13 -342 Q 0 -348 13 -342 L 5 -157 Z"
        fill="#282a2c" stroke="#85898d" stroke-width="2" stroke-linejoin="round"/>
    </defs>
    <g transform="translate(627 627)">
      <circle r="600" fill="#101112"/>
      <circle r="594" fill="url(#rubber)"/>
      <circle r="510" fill="none" stroke="#303133" stroke-width="3"/>
      <circle r="480" fill="#111213"/>
      <circle r="468" fill="#f2e8cd"/>
      <circle r="457" fill="none" stroke="#f7eed9" stroke-width="3"/>
      <circle r="425" fill="#111314"/>
      <circle r="400" fill="url(#chrome)" stroke="#090b0d" stroke-width="5"/>
      <circle r="389" fill="none" stroke="#f4f5f1" stroke-width="4"/>
      <circle r="365" fill="#555b60" stroke="#15181b" stroke-width="5"/>
      <circle r="356" fill="url(#spoke-face)"/>
      {spokes}
      <circle r="151" fill="#15181b"/>
      <circle r="143" fill="#d3d5d6" stroke="#eff0ed" stroke-width="4"/>
      <circle r="132" fill="#747a80" stroke="#1b1e21" stroke-width="4"/>
      <circle r="123" fill="url(#hub)" stroke="#e5e7e6" stroke-width="3"/>
    </g></svg>'''


def main():
    HERE.mkdir(parents=True, exist_ok=True)
    master = HERE / 'wheel.svg'
    master.write_text(wheel_svg(), encoding='utf-8')
    scratch = ROOT / 'Library/CodexChecks/FamilyCarWheel'
    scratch.mkdir(parents=True, exist_ok=True)
    edge = Path(os.environ.get('PROGRAMFILES(X86)', 'C:/Program Files (x86)')) / 'Microsoft/Edge/Application/msedge.exe'
    raw = scratch / 'wheel-raw.png'
    subprocess.run([
        str(edge), '--headless=new', '--disable-gpu', '--disable-extensions',
        '--no-first-run', '--no-default-browser-check', '--hide-scrollbars',
        '--force-device-scale-factor=1', '--default-background-color=00000000',
        f'--window-size={SIZE},{SIZE}', '--run-all-compositor-stages-before-draw',
        '--user-data-dir=' + str(scratch / 'EdgeProfile'),
        '--screenshot=' + str(raw), master.as_uri(),
    ], check=True, timeout=60, creationflags=subprocess.CREATE_NO_WINDOW)
    pixels = np.asarray(Image.open(raw).convert('RGBA'), dtype=np.uint32)
    assert pixels.shape == (SIZE, SIZE, 4), pixels.shape
    # Symmetric premultiplied averaging removes subpixel rasterizer asymmetry.
    views = [pixels, pixels[::-1], pixels[:, ::-1], pixels[::-1, ::-1]]
    alpha = sum(view[:, :, 3:4] for view in views)
    color = sum(view[:, :, :3] * view[:, :, 3:4] for view in views)
    rgba = np.concatenate([(color + alpha // 2) // np.maximum(alpha, 1), (alpha + 2) // 4], axis=2).astype(np.uint8)
    assert np.array_equal(rgba, rgba[::-1]) and np.array_equal(rgba, rgba[:, ::-1])
    assert rgba[0, 0, 3] == 0 and rgba[SIZE // 2, SIZE // 2, 3] == 255
    destination = ROOT / 'Assets/Vehicle/FamilyCar/Wheel.png'
    Image.fromarray(rgba).save(destination)
    print(f'{destination.relative_to(ROOT)}: {SIZE}x{SIZE}, transparent, centered, exact X/Y symmetry')


if __name__ == '__main__':
    main()
