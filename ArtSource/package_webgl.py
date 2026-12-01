"""Package a completed Unity WebGL build for itch.io (Python standard library only)."""
import argparse
from pathlib import Path
import re
import zipfile


def package(build, output):
    build, output = Path(build).resolve(), Path(output).resolve()
    page = build / "index.html"
    if not page.is_file():
        raise ValueError("Build WebGL first: index.html is missing.")
    if not (build / "Build").is_dir() or not (build / "TemplateData").is_dir():
        raise ValueError("The WebGL build is incomplete.")

    # Fit the itch iframe and its fullscreen view, including smaller embeds.
    # Unity's default desktop template otherwise forces a 960 x 600 canvas.
    html = page.read_text(encoding="utf-8")
    if 'id="itch-embed-layout"' not in html:
        style = '''<style id="itch-embed-layout">
html, body { margin: 0; padding: 0; width: 100%; height: 100%; overflow: hidden; background: #231f20; }
#unity-container.unity-desktop, #unity-container.unity-mobile { position: fixed; inset: 0; width: 100%; height: 100%; transform: none; }
#unity-canvas { display: block; width: 100% !important; height: 100% !important; }
#unity-footer { display: none; }
</style>
'''
        html = html.replace("</head>", style + "</head>", 1)
    html = re.sub(r"<title>.*?</title>", "<title>RUSH: SHIFTER</title>", html, count=1)
    page.write_text(html, encoding="utf-8")

    files = [page]
    for name in ("Build", "TemplateData", "StreamingAssets"):
        folder = build / name
        if folder.is_dir():
            files.extend(p for p in folder.rglob("*") if p.is_file())
    entries = [(p, p.relative_to(build).as_posix()) for p in files]
    total = sum(p.stat().st_size for p, _ in entries)
    if len(entries) > 1000 or total > 500 * 1024 * 1024:
        raise ValueError("Build exceeds itch.io's default HTML game archive limits.")
    if any(p.stat().st_size > 200 * 1024 * 1024 or len(name) > 240 for p, name in entries):
        raise ValueError("A build file exceeds itch.io's default file limits.")
    output.parent.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(output, "w") as archive:
        for path, name in sorted(entries, key=lambda item: item[1]):
            # Unity already compresses these payloads; storing them avoids a
            # second expensive compression pass without increasing download size.
            method = zipfile.ZIP_STORED if path.suffix in (".unityweb", ".gz", ".br") else zipfile.ZIP_DEFLATED
            archive.write(path, name, compress_type=method)
    with zipfile.ZipFile(output) as archive:
        if "index.html" not in archive.namelist() or archive.testzip() is not None:
            raise ValueError("Upload ZIP validation failed.")
    print(f"UPLOAD ZIP: {output}", flush=True)
    print(f"FILES: {len(entries)}; ZIP SIZE: {output.stat().st_size / 1048576:.1f} MiB", flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--build", default="Builds/WebGL")
    parser.add_argument("--output", default="Builds/Rush-Shifter-WebGL.zip")
    arguments = parser.parse_args()
    package(arguments.build, arguments.output)
