"""Exact radial wheel geometry and orthographic 0–90 degree folding frames.

Run this script, render wheel-sheet.svg at 3762 x 3762 on a transparent
canvas, then run with --finish path/to/render.png to export the nine sprites.
The PNGs use one fixed canvas/pivot; no per-frame fitting or resizing.
"""
from pathlib import Path
import math
import re
import sys
import uuid

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Assets/Car/Future Car/WheelAnimation'
SIZE = 1254


def wheel(index):
    angle = index * math.pi / 16
    c, s = math.cos(angle), math.sin(angle)
    c = max(0.00001, c)
    y = 120 * s
    ribs = ''.join(f'<use href="#rib{index}" transform="rotate({i * 15})"/>' for i in range(24))
    tread = ''.join(f'<path d="M0 -586V-569" transform="rotate({i * 5})"/>' for i in range(72))
    return f'''<svg xmlns="http://www.w3.org/2000/svg" width="1254" height="1254" viewBox="0 0 1254 1254">
  <title>Future Car wheel fold {index}: {index * 11.25:g} degrees</title>
  <desc>Exact 24-fold silver turbine wheel. Fixed pivot (627,627), tire radius 600.
  Orthographic cylinder projection around its horizontal axis. No directional
  lighting, lettering, caliper or cast shadow. Tire thickness 240 pixels.</desc>
  <defs>
    <radialGradient id="rubber{index}"><stop offset="0.7" stop-color="#262a30"/><stop offset="0.86" stop-color="#42474e"/><stop offset="1" stop-color="#20242a"/></radialGradient>
    <radialGradient id="silver{index}"><stop offset="0" stop-color="#a2adb7"/><stop offset="0.65" stop-color="#c2cbd3"/><stop offset="0.9" stop-color="#858f9a"/><stop offset="0.97" stop-color="#e0e6eb"/><stop offset="1" stop-color="#7e8994"/></radialGradient>
    <linearGradient id="barrel{index}" x1="0" y1="0" x2="0" y2="1"><stop stop-color="#2a2f36"/><stop offset="0.5" stop-color="#454b53"/><stop offset="1" stop-color="#252a30"/></linearGradient>
    <g id="rib{index}"><path d="M-13 -96L-21 -427Q0 -439 21 -427L13 -96Z" fill="#333b43" stroke="#1b2229" stroke-width="4"/>
    <path d="M-7 -112L-12 -415H12L7 -112Z" fill="#aebac5"/><path d="M-15 -115L-19 -416M15 -115L19 -416" fill="none" stroke="#e0e7ed" stroke-width="3" opacity="0.75"/></g>
  </defs>
  <g transform="translate(627 627)">
    <path d="M-600 {-y:g}A600 {600*c:g} 0 0 1 600 {-y:g}V{y:g}A600 {600*c:g} 0 0 1 -600 {y:g}Z" fill="url(#barrel{index})" stroke="#181d23" stroke-width="5"/>
    <ellipse cy="{y:g}" rx="600" ry="{600*c:g}" fill="url(#rubber{index})"/>
    <g transform="translate(0 {-y:g}) scale(1 {c:g})">
      <circle r="600" fill="url(#rubber{index})" stroke="#171c22" stroke-width="5"/>
      <circle r="575" fill="none" stroke="#6c747e" stroke-width="3" opacity="0.4"/>
      <g stroke="#1b2026" stroke-width="7">{tread}</g>
      <circle r="503" fill="none" stroke="#141a20" stroke-width="9"/>
      <circle r="477" fill="#171d24"/>
      <circle r="464" fill="url(#silver{index})" stroke="#e5ebf0" stroke-width="4"/>
      <circle r="439" fill="#a1acb6" stroke="#616e7b" stroke-width="5"/>
      {ribs}
      <circle r="95" fill="#55616d" stroke="#d2dae1" stroke-width="7"/>
      <circle r="76" fill="url(#silver{index})" stroke="#303c47" stroke-width="4"/>
      <circle r="48" fill="#697785" stroke="#dce4eb" stroke-width="3"/>
    </g>
    <path d="M-590 {-y:g}V{y:g}M590 {-y:g}V{y:g}" stroke="#151b21" stroke-width="8"/>
  </g>
</svg>'''


def generate():
    HERE.mkdir(parents=True, exist_ok=True)
    frames = []
    for i in range(9):
        svg = wheel(i)
        (HERE / f'wheel_{i:02}.svg').write_text(svg, encoding='utf-8')
        inner = svg[svg.index('  <defs>'):svg.rindex('</svg>')]
        frames.append(f'<g transform="translate({i%3*SIZE} {i//3*SIZE})">{inner}</g>')
    (HERE/'wheel-sheet.svg').write_text('<svg xmlns="http://www.w3.org/2000/svg" width="3762" height="3762" viewBox="0 0 3762 3762">'+''.join(frames)+'</svg>', encoding='utf-8')


def finish(sheet_path):
    from PIL import Image, ImageDraw
    import numpy as np
    OUT.mkdir(parents=True, exist_ok=True)
    template = (ROOT/'Assets/Car/Hypercar/wheel-symmetric.png.meta').read_text()
    sheet = Image.open(sheet_path).convert('RGBA')
    assert sheet.size == (3762, 3762), sheet.size
    preview = Image.new('RGB', (1080, 1080), '#45515c')
    draw = ImageDraw.Draw(preview)
    for i in range(9):
        a = np.array(sheet.crop((i%3*SIZE, i//3*SIZE, i%3*SIZE+SIZE, i//3*SIZE+SIZE)), dtype=np.uint32)
        views = [a,a[:,::-1]] if i else [a,a[:,::-1],a[::-1],a[::-1,::-1]]
        alpha = sum(v[...,3:4] for v in views)
        color = (sum(v[...,:3]*v[...,3:4] for v in views)+alpha//2)//np.maximum(alpha,1)
        rgba = np.concatenate((color,(alpha+len(views)//2)//len(views)),axis=2).astype('uint8')
        im = Image.fromarray(rgba)
        assert im.getbbox() is not None and rgba[0,0,3] == 0
        assert np.array_equal(rgba,rgba[:,::-1])
        if not i: assert np.array_equal(rgba,rgba[::-1])
        target = OUT/f'wheel_{i:02}.png'
        im.save(target)
        meta = Path(str(target)+'.meta')
        if not meta.exists():
            text = re.sub(r'^guid: .*', 'guid: '+uuid.uuid4().hex, template, flags=re.M)
            # Match this chassis' authored PPU: 1200px tire diameter -> 3.0 units.
            text = text.replace('spritePixelsToUnits: 450','spritePixelsToUnits: 400')
            meta.write_text(text,encoding='utf-8')
        im.thumbnail((330,315))
        preview.paste(im,(i%3*360+15,i//3*360+25),im)
        draw.text((i%3*360+15,i//3*360+335),f'{i*11.25:g} degrees',fill='white')
    preview.save(HERE/'preview.png')


if __name__ == '__main__':
    if len(sys.argv)>1 and sys.argv[1]=='--finish': finish(sys.argv[2])
    else: generate()
