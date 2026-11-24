"""Join imagegen lower extensions to the unchanged nearest-layer panoramas.

Run from any directory: python ArtSource/BackgroundExtensions/build_extensions.py
Requires Pillow, NumPy and SciPy. Source snapshots make rebuilding non-cumulative.
"""
from pathlib import Path
import hashlib
import json
import re

import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter1d

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
EXTENSIONS = [(1000, .65), (2400, .45), (1600, .65)]


def smooth(value):
    value = np.clip(value, 0, 1)
    return value * value * (3 - 2 * value)


def main():
    sources = json.loads((HERE / "sources.json").read_text())
    results = []
    for index, (row, (extra, crop_start)) in enumerate(zip(sources, EXTENSIONS), 1):
        folder = HERE / f"Level{index}"
        original = Image.open(folder / "original.png").convert("RGBA")
        generated = Image.open(folder / "generated.png").convert("RGBA")
        width, height = original.size
        lower = generated.crop((0, round(generated.height * crop_start), generated.width, generated.height))
        lower = lower.resize((width, extra), Image.Resampling.LANCZOS)
        rgb = np.array(lower, dtype=np.float32)[:, :, :3]
        original_pixels = np.asarray(original)
        # Match the join per column, then gradually return to the generated art.
        join_delta = original_pixels[-1, :, :3].astype(np.float32) - rgb[0]
        soft_delta = gaussian_filter1d(join_delta, sigma=64, axis=0, mode="wrap")
        join_weight = 1 - smooth(np.arange(extra, dtype=np.float32) / (extra * .45))
        detail_weight = 1 - smooth(np.arange(extra, dtype=np.float32) / 48)
        rgb += soft_delta[None, :, :] * join_weight[:, None, None]
        rgb += (join_delta - soft_delta)[None, :, :] * detail_weight[:, None, None]
        # Correct only the NEW strip's horizontal boundaries. The skyline and
        # every pixel of the existing panorama remain untouched.
        band = 128
        weight = 1 - smooth(np.linspace(0, 1, band, dtype=np.float32))
        common = (rgb[:, 0] + rgb[:, -1]) * .5
        rgb[:, :band] += (common - rgb[:, 0])[:, None, :] * weight[None, :, None]
        rgb[:, -band:] += (common - rgb[:, -1])[:, None, :] * weight[::-1][None, :, None]
        rgb = np.uint8(np.rint(np.clip(rgb, 0, 255)))
        rgb[:, 0] = rgb[:, -1] = np.uint8(np.rint(np.clip(common, 0, 255)))
        extension = np.empty((extra, width, 4), dtype=np.uint8)
        extension[:, :, :3] = rgb
        extension[:, :, 3] = 255
        output = np.concatenate([original_pixels, extension], axis=0)
        destination = ROOT / row["sprite"]
        Image.fromarray(output).save(destination, optimize=True)

        # PNG rows grow downward, but Unity sprite pivots are measured upward
        # from the bottom. Offset the pivot to keep all old pixels in place.
        meta = (folder / "original.png.meta.txt").read_text(encoding="utf-8-sig")
        pivot = re.search(r"  spritePivot: \{x: ([\d.]+), y: ([\d.]+)\}", meta)
        pivot_x, pivot_y = map(float, pivot.groups())
        new_pivot_y = (height * pivot_y + extra) / (height + extra)
        meta = re.sub(r"^  alignment: \d+", "  alignment: 9", meta, count=1, flags=re.M)
        meta = re.sub(r"^  spritePivot: .*", f"  spritePivot: {{x: {pivot_x:.10g}, y: {new_pivot_y:.10g}}}", meta, count=1, flags=re.M)
        Path(str(destination) + ".meta").write_text(meta, encoding="utf-8")

        added_world_height = extra / float(row["ppu"]) * float(re.search(r"y: ([\d.]+)", row["localScale"])[1]) * row["scale"]
        results.append(dict(level=index, sprite=row["sprite"], originalSize=[width, height],
            newSize=[width, height + extra], addedPixels=extra, addedWorldHeight=added_world_height,
            originalPivot=[pivot_x, pivot_y], newPivot=[pivot_x, new_pivot_y],
            originalPixelsPreserved=bool(np.array_equal(output[:height], original_pixels)),
            addedWrapMatches=bool(np.array_equal(extension[:, 0], extension[:, -1])),
            joinMaxChannelDifference=int(np.abs(output[height].astype(int) - output[height - 1].astype(int)).max()),
            sourceSHA256=hashlib.sha256((folder / "original.png").read_bytes()).hexdigest(),
            outputSHA256=hashlib.sha256(destination.read_bytes()).hexdigest()))
    (HERE / "results.json").write_text(json.dumps(results, indent=2) + "\n")
    print(json.dumps(results, indent=2))


if __name__ == "__main__":
    main()
