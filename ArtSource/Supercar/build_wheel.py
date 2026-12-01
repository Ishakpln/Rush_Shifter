"""Build the Supercar's centered five-spoke road wheel from SVG, without image generation."""
from pathlib import Path
import os
import subprocess
import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SIZE = 1254
# Same rotor-to-tire radius as the Hypercar wheel (370 / 600).
DISC_RADIUS = 370

def repeat(name, count, phase=0):
    return '\n'.join(f'<use href="#{name}" transform="rotate({phase+i*360/count:g})"/>' for i in range(count))

def svg():
    return f'''<svg xmlns="http://www.w3.org/2000/svg" width="1254" height="1254" viewBox="0 0 1254 1254">
    <title>Supercar five solid carbon-and-silver spokes</title>
    <desc>Five broad solid spokes at 72-degree intervals, each with adjacent carbon and silver faces.
    Bright silver rim lip, yellow tire stripe, steel-gray drilled disc and low-profile road tire.
    All rings and the hub share center 627,627.
    Original vector artwork; no perspective, directional glare, caliper, branding or text.</desc>
    <defs>
      <radialGradient id="tire"><stop offset="0" stop-color="#25272c"/><stop offset=".85" stop-color="#25272c"/>
        <stop offset=".94" stop-color="#303238"/><stop offset="1" stop-color="#14161a"/></radialGradient>
      <radialGradient id="metal" gradientUnits="userSpaceOnUse" cx="0" cy="0" r="515">
        <stop offset="0" stop-color="#a7adb1"/><stop offset=".5" stop-color="#c4c8cb"/>
        <stop offset="1" stop-color="#e1e3e4"/></radialGradient>
      <radialGradient id="disc"><stop offset="0" stop-color="#55595e"/><stop offset="1" stop-color="#6b7076"/></radialGradient>
      <pattern id="carbon" width="16" height="16" patternUnits="userSpaceOnUse">
        <rect width="16" height="16" fill="#292c30"/>
        <path d="M -8 0 L 16 24 M 0 -8 L 24 16" stroke="#42464b" stroke-width="4"/>
        <path d="M -8 8 L 8 -8 M 0 16 L 16 0 M 8 24 L 24 8" stroke="#1b1e22" stroke-width="3"/>
      </pattern>
      <g id="spoke" stroke-linejoin="round">
        <path d="M -64 -104 Q -69 -174 -72 -246 L -104 -448 Q -105 -462 -87 -473
          Q 0 -493 87 -473 Q 105 -462 104 -448 L 72 -246 Q 69 -174 64 -104 Z"
          fill="url(#metal)" stroke="#11151a" stroke-width="8"/>
        <path d="M -64 -104 Q -69 -174 -72 -246 L -104 -448 Q -105 -462 -87 -473
          Q -47 -484 -5 -484 L 15 -341 L 10 -228 L 17 -109 Z"
          fill="url(#carbon)" stroke="#171b20" stroke-width="4"/>
        <path d="M 76 -461 L 86 -449 L 56 -246 Q 52 -178 49 -139"
          fill="none" stroke="#f1f2f2" stroke-width="5" opacity=".75"/>
      </g>
      <g id="holes" fill="#101216" stroke="#363a40" stroke-width="1.5">
        <circle cx="0" cy="-346" r="6"/><circle cx="-48" cy="-391" r="6"/><circle cx="48" cy="-391" r="6"/>
        <circle cx="-88" cy="-418" r="6"/><circle cx="88" cy="-418" r="6"/>
      </g>
      <g id="bolt"><circle cy="-120" r="10" fill="#c6c9cc" stroke="#11151a" stroke-width="4"/><circle cy="-120" r="4" fill="#585d63"/></g>
      <path id="stripe" d="M -259.323 -488.426 A 553 553 0 0 1 259.323 -488.426"
        fill="none" stroke="#e1b51a" stroke-width="10"/>
      <path id="tread" d="M 0 -587 L 0 -572" stroke="#101216" stroke-width="5" stroke-linecap="round"/>
    </defs>
    <g transform="translate(627 627)">
      <circle r="600" fill="#101216"/><circle r="595" fill="url(#tire)"/>
      {repeat('tread', 60)}
      <circle r="568" fill="none" stroke="#484c52" stroke-width="3"/>
      {repeat('stripe', 5)}
      <circle r="532" fill="#101216" stroke="#3c4147" stroke-width="5"/>
      <circle r="515" fill="#cfd2d4" stroke="#1d2024" stroke-width="5"/>
      <circle r="507" fill="none" stroke="#f1f2f2" stroke-width="4"/>
      <circle r="493" fill="#4f555b" stroke="#92989d" stroke-width="4"/>
      <circle r="480" fill="#111419" stroke="#d5d8da" stroke-width="5"/>
      <g id="brake-disc" transform="scale({DISC_RADIUS / 451:g})">
        <circle r="451" fill="url(#disc)" stroke="#0d0f13" stroke-width="5"/>
        <circle r="438" fill="none" stroke="#7a7f85" stroke-width="2"/>
        {repeat('holes', 10)}
        <circle r="241" fill="#454b52" stroke="#252b32" stroke-width="5"/>
      </g>
      {repeat('spoke', 5)}
      <circle r="147" fill="url(#carbon)" stroke="#14181d" stroke-width="8"/>
      <circle r="135" fill="none" stroke="#545a60" stroke-width="3"/>
      {repeat('bolt', 5, 36)}
      <circle r="98" fill="#191c21" stroke="#b8bdc1" stroke-width="7"/>
      <circle r="87" fill="#20242a" stroke="#0d1014" stroke-width="5"/>
      <circle r="62" fill="#181b20" stroke="#4d535a" stroke-width="3"/>
    </g></svg>'''

def main():
    HERE.mkdir(parents=True, exist_ok=True)
    scratch = ROOT / 'Library/CodexChecks/SupercarWheel'
    scratch.mkdir(parents=True, exist_ok=True)
    master = HERE / 'wheel.svg'
    master.write_text(svg(), encoding='utf-8')
    edge = Path(os.environ.get('PROGRAMFILES(X86)', 'C:/Program Files (x86)')) / 'Microsoft/Edge/Application/msedge.exe'
    raw = scratch / 'wheel-raw.png'
    subprocess.run([str(edge), '--headless=new', '--disable-gpu', '--disable-extensions', '--no-first-run',
        '--no-default-browser-check', '--hide-scrollbars', '--force-device-scale-factor=1',
        '--default-background-color=00000000', f'--window-size={SIZE},{SIZE}',
        '--run-all-compositor-stages-before-draw', '--user-data-dir='+str(scratch/'EdgeProfile'),
        '--screenshot='+str(raw), master.as_uri()], check=True, timeout=60, creationflags=subprocess.CREATE_NO_WINDOW)
    image = Image.open(raw).convert('RGBA')
    pixels = np.asarray(image)
    assert image.size == (SIZE, SIZE) and pixels[0,0,3] == 0
    bounds = image.getbbox()
    assert abs((bounds[0]+bounds[2])/2 - SIZE/2) <= .5 and abs((bounds[1]+bounds[3])/2 - SIZE/2) <= .5, bounds
    target = ROOT / 'Assets/Vehicle/Supercar/Wheel.png'
    image.save(target)
    print(f'{target.relative_to(ROOT)}: centered {SIZE}x{SIZE}, radius 600, five identical vector spokes')

if __name__ == '__main__':
    main()
