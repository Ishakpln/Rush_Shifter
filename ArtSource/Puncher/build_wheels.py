"""Build transparent, symmetric Puncher wheel sprites from SVG (no image generation).

Run: python ArtSource/Puncher/build_wheels.py
Requires Pillow, NumPy and Microsoft Edge for the SVG export.
Existing Unity import settings and GUIDs are preserved on subsequent exports.
"""
from pathlib import Path
import os
import re
import subprocess
import uuid

import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SIZE = 1254
# Keep the tread shallow for a road truck. 1.0 restores the tall off-road teeth.
TREAD_HEIGHT_SCALE = 0.3


def gradient(name, radius, stops):
    return f'<radialGradient id="{name}" gradientUnits="userSpaceOnUse" cx="0" cy="0" r="{radius}">' + ''.join(
        f'<stop offset="{offset}" stop-color="{color}"/>' for offset, color in stops
    ) + '</radialGradient>'


def repeat(name, count, phase=0):
    return '\n'.join(f'<use xlink:href="#{name}" transform="rotate({phase + i * 360 / count:g})"/>' for i in range(count))


def svg(kind):
    # A smaller rear rim gives a deeper sidewall without changing the tire size.
    rim_scale = 0.8 if kind == 'rear' else 1.0
    tire_body_radius = 600 - 52 * TREAD_HEIGHT_SCALE
    tread_offset = -600 * (1 - TREAD_HEIGHT_SCALE)
    gradients = '\n'.join([
        gradient('tire', 600, [(0, '#24282d'), (.65, '#24282d'), (.80, '#30353a'), (.94, '#292e33'), (1, '#181e24')]),
        gradient('rim', 360, [(0, '#bcbcbc'), (.84, '#bcbcbc'), (.90, '#eeeeee'), (.94, '#ffffff'), (.98, '#dddddd'), (1, '#989898')]),
        gradient('front-face', 324, [(0, '#e5e5e5'), (.48, '#efefef'), (.78, '#f7f7f7'), (.91, '#dedede'), (1, '#f2f2f2')]),
        gradient('rear-bowl', 324, [(0, '#bcbcbc'), (.50, '#e7e7e7'), (.73, '#f4f4f4'), (.90, '#d6d6d6'), (1, '#f7f7f7')]),
        gradient('cap', 123, [(0, '#dcdcdc'), (.68, '#dcdcdc'), (.86, '#bcbcbc'), (1, '#eeeeee')]),
    ])
    hub = '''
      <circle r="134" fill="#acacac" stroke="#f5f5f5" stroke-width="4"/>
      <circle r="123" fill="url(#cap)" stroke="#888888" stroke-width="6"/>
      <circle r="106" fill="none" stroke="#f4f4f4" stroke-width="3" opacity=".5"/>
      <circle r="80" fill="#cecece" stroke="#a3a3a3" stroke-width="5"/>
      <path d="M 0 -66 L 57.16 -33 L 57.16 33 L 0 66 L -57.16 33 L -57.16 -33 Z"
        fill="#e5e5e5" stroke="#a0a0a0" stroke-width="5"/>
      <circle r="42" fill="#d8d8d8" stroke="#f0f0f0" stroke-width="3"/>
    ''' if kind == 'front' else f'''
      <circle r="139" fill="#383838" stroke="#848484" stroke-width="5"/>
      <circle r="127" fill="#606060" stroke="#ababab" stroke-width="3"/>
      {repeat('hub-bolt', 10)}
      <circle r="85" fill="#484848" stroke="#888888" stroke-width="4"/>
      <circle r="70" fill="#727272" stroke="#3b3b3b" stroke-width="4"/>
      <circle r="54" fill="#5d5d5d" stroke="#9b9b9b" stroke-width="3"/>
      <circle r="34" fill="#505050"/>
    '''
    return f'''<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink"
      width="1254" height="1254" viewBox="0 0 1254 1254">
      <title>Puncher {kind} wheel</title>
      <desc>Original orthographic truck wheel: ten steel-rim vents, ten lug nuts,
      white rim and twenty shallow tire teeth. Tooth tips fit the original radius 600.
      Concentric illustrated shading;
      reflection symmetry in both axes, no perspective, text or exterior shadow.</desc>
      <defs>
        {gradients}
        <clipPath id="tire-limit"><circle r="600"/></clipPath>
        <g id="tread" transform="translate(0 {tread_offset:g}) scale(1 {TREAD_HEIGHT_SCALE:g})" stroke-linejoin="round">
          <path d="M -62 -520 L -60 -574 Q -59 -584 -52 -593.727208
            A 596 596 0 0 1 52 -593.727208 Q 59 -584 60 -574
            L 62 -520 Q 62 -511 50 -508 Q 0 -498 -50 -508
            Q -62 -511 -62 -520 Z" fill="#373d43" stroke="#12191f" stroke-width="8"/>
          <path d="M -46 -579 Q 0 -595 46 -579 L 46 -566
            Q 0 -582 -46 -566 Z" fill="#4b535c"/>
          <path d="M -47 -528 Q 0 -514 47 -528" fill="none" stroke="#262d34" stroke-width="5"/>
        </g>
        <g id="vent" transform="translate(0 -298)">
          <ellipse rx="31" ry="15" fill="#282828" stroke="#ffffff" stroke-width="4"/>
          <ellipse rx="26" ry="10" fill="#3a3a3a"/>
        </g>
        <g id="lug" transform="translate(0 -193)">
          <circle r="25" fill="#777777" stroke="#f7f7f7" stroke-width="3"/>
          <path d="M 0 -18 L 15.588 -9 L 15.588 9 L 0 18 L -15.588 9 L -15.588 -9 Z"
            fill="#ededed" stroke="#aaaaaa" stroke-width="3"/>
          <circle r="9" fill="#ffffff"/>
        </g>
        <g id="hub-bolt" transform="translate(0 -106)">
          <circle r="10" fill="#3b3b3b" stroke="#929292" stroke-width="2"/>
          <circle r="4" fill="#b3b3b3"/>
        </g>
      </defs>
      <g transform="translate(627 627)">
        <circle r="{tire_body_radius:g}" fill="#10171d"/>
        <circle r="{tire_body_radius - 8:g}" fill="url(#tire)"/>
        <g clip-path="url(#tire-limit)">{repeat('tread', 20)}</g>
        <circle r="500" fill="none" stroke="#11191f" stroke-width="4"/>
        <circle r="489" fill="none" stroke="#64727d" stroke-width="2" opacity=".2"/>
        <g transform="scale({rim_scale})">
        <circle r="407" fill="none" stroke="#62717e" stroke-width="3" opacity=".2"/>
        <circle r="393" fill="none" stroke="#131d26" stroke-width="6"/>
        <circle r="378" fill="none" stroke="#6b7b88" stroke-width="3" opacity=".28"/>
        <circle r="369" fill="#252525"/>
        <circle r="360" fill="url(#rim)"/>
        <circle r="350" fill="none" stroke="#ffffff" stroke-width="3"/>
        <circle r="333" fill="#a6a6a6"/>
        <circle r="324" fill="url(#{'front-face' if kind == 'front' else 'rear-bowl'})" stroke="#f3f3f3" stroke-width="3"/>
        {repeat('vent', 10)}
        <circle r="264" fill="none" stroke="#ffffff" stroke-width="3" opacity=".6"/>
        <circle r="252" fill="none" stroke="#adadad" stroke-width="4" opacity=".5"/>
        {repeat('lug', 10, 18)}
        {hub}
        </g>
      </g>
    </svg>'''


def main():
    scratch = ROOT / 'Library/CodexChecks/PuncherWheels'
    scratch.mkdir(parents=True, exist_ok=True)
    edge = Path(os.environ.get('PROGRAMFILES(X86)', 'C:/Program Files (x86)')) / 'Microsoft/Edge/Application/msedge.exe'
    if not edge.is_file():
        raise FileNotFoundError('Microsoft Edge is required for the SVG export.')
    for kind in ('front', 'rear'):
        master = HERE / f'wheel-{kind}.svg'
        master.write_text(svg(kind), encoding='utf-8')
        raw = scratch / f'{kind}-raw.png'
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
        # Remove tiny rasterizer differences using premultiplied pixel averages.
        views = [pixels, pixels[::-1], pixels[:, ::-1], pixels[::-1, ::-1]]
        alpha = sum(v[:, :, 3:4] for v in views)
        color = sum(v[:, :, :3] * v[:, :, 3:4] for v in views)
        rgba = np.concatenate([(color + alpha//2)//np.maximum(alpha, 1), (alpha+2)//4], axis=2).astype(np.uint8)
        assert np.array_equal(rgba, rgba[::-1]) and np.array_equal(rgba, rgba[:, ::-1])
        assert rgba[0, 0, 3] == 0 and rgba[SIZE//2, SIZE//2, 3] == 255
        output = ROOT / 'Assets/Vehicle/Puncher' / f'{kind.title()} wheel.png'
        Image.fromarray(rgba).save(output)
        metadata = Path(str(output) + '.meta')
        if not metadata.exists():
            template = (ROOT / 'Assets/Vehicle/Monster Truck/Wheel.png.meta').read_text(encoding='utf-8-sig')
            template = re.sub(r'^guid: \w+', 'guid: ' + uuid.uuid4().hex, template, flags=re.M)
            template = re.sub(r'spriteID: \w+', 'spriteID: ' + uuid.uuid4().hex, template)
            # Same nominal diameter as the current Bouncer wheels; adjustable in Unity.
            template = re.sub(r'spritePixelsToUnits: [^\n]+', 'spritePixelsToUnits: 1300', template)
            metadata.write_text(template, encoding='utf-8')
        print(f'{output.relative_to(ROOT)}: {SIZE}x{SIZE}, transparent, centered, exact X/Y reflection symmetry')


if __name__ == '__main__':
    main()
