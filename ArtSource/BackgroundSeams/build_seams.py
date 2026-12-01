"""Finish existing background tiles; no generated artwork or runtime changes.

Run after the Level3/BackgroundExtensions builders. Requires Pillow, NumPy, SciPy.
Original snapshots make reruns non-cumulative. Dimensions and sprite IDs stay put.
"""
from pathlib import Path
import hashlib
import json
import math
import re
import shutil

import numpy as np
from PIL import Image
from scipy.ndimage import map_coordinates

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]


def smooth(t):
    return t * t * (3 - 2 * t)


def outline(data):
    mask = data[:, :, 3] > .5
    return mask.argmax(axis=0), data.shape[0] - 1 - mask[::-1].argmax(axis=0)


def warp(data, target_top, target_bottom):
    """Align terrain silhouettes before matching color, avoiding doubled ridges."""
    top, bottom = outline(data)
    y = np.arange(data.shape[0], dtype=np.float32)[:, None]
    yy = top + (y - target_top) * (bottom - top) / np.maximum(1, target_bottom - target_top)
    xx = np.broadcast_to(np.arange(data.shape[1], dtype=np.float32), yy.shape)
    data = data.copy()
    data[:, :, :3] *= data[:, :, 3:4]
    result = np.empty_like(data)
    for channel in range(4):
        result[:, :, channel] = map_coordinates(data[:, :, channel], [yy, xx], order=1, mode="nearest")
    return result


def finish(image, band, plateau):
    left = np.asarray(image.crop((0, 0, band, image.height)), dtype=np.float32) / 255
    right = np.asarray(image.crop((image.width - band, 0, image.width, image.height)), dtype=np.float32) / 255
    weight = 1 - smooth(np.linspace(0, 1, band, dtype=np.float32))
    if np.any(left[:, :, 3] < 1) or np.any(right[:, :, 3] < 1):
        lt, lb = outline(left)
        rt, rb = outline(right)
        top, bottom = (lt[0] + rt[-1]) * .5, (lb[0] + rb[-1]) * .5
        left = warp(left, lt + (top - lt[0]) * weight, lb + (bottom - lb[0]) * weight)
        right = warp(right, rt + (top - rt[-1]) * weight[::-1], rb + (bottom - rb[-1]) * weight[::-1])
    else:
        left[:, :, :3] *= left[:, :, 3:4]
        right[:, :, :3] *= right[:, :, 3:4]
    common = (left[:, 0] + right[:, -1]) * .5
    left += (common - left[:, 0])[:, None, :] * weight[None, :, None]
    right += (common - right[:, -1])[:, None, :] * weight[None, ::-1, None]
    # A few equal texels survive the existing import downscale and give a flat
    # derivative at the wrap. Most of each edge strip retains its own artwork.
    left[:, :plateau] = common[:, None, :]
    right[:, -plateau:] = common[:, None, :]
    result = image.copy()
    for data, x in [(left, 0), (right, image.width - band)]:
        data = np.clip(data, 0, 1)
        data[:, :, :3] /= np.maximum(data[:, :, 3:4], 1e-7)
        pixels = np.uint8(np.rint(np.clip(data, 0, 1) * 255))
        pixels[pixels[:, :, 3] == 0, :3] = 0
        result.paste(Image.fromarray(pixels), (x, 0))
    return result


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def main():
    results = []
    for path in sorted((ROOT / "Assets/Backgrounds").rglob("*.png")):
        relative = path.relative_to(ROOT / "Assets/Backgrounds")
        snapshot = HERE / "Originals" / relative
        meta_path = Path(str(path) + ".meta")
        meta = meta_path.read_text(encoding="utf-8-sig")
        image = Image.open(snapshot if snapshot.exists() else path).convert("RGBA")
        edges = np.asarray(image.crop((0, 0, 1, image.height)))[:, 0]
        opposite = np.asarray(image.crop((image.width - 1, 0, image.width, image.height)))[:, 0]
        needs_fix = not np.array_equal(edges, opposite)
        band = min(256, image.width // 8)
        if needs_fix:
            if not snapshot.exists():
                snapshot.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(path, snapshot)
                shutil.copy2(meta_path, Path(str(snapshot) + ".meta.txt"))
            limits = [int(n) for n in re.findall(r"maxTextureSize: (\d+)", meta)]
            plateau = max(2, math.ceil(max(image.size) / min(limits)) * 2 + 2)
            result = finish(image, band, plateau)
            assert result.size == image.size
            assert result.crop((band, 0, image.width - band, image.height)).tobytes() == image.crop((band, 0, image.width - band, image.height)).tobytes()
            temporary = path.with_suffix(".png.tmp")
            result.save(temporary, format="PNG", optimize=True)
            temporary.replace(path)
            # Preserve pivots, PPU, IDs and max sizes. Compression and tight
            # meshes can reintroduce a join even when the PNG edges match.
            meta = re.sub(r"textureCompression: \d+", "textureCompression: 0", meta)
            meta = re.sub(r"spriteMeshType: \d+", "spriteMeshType: 0", meta)
            meta = re.sub(r"wrapU: -?\d+", "wrapU: 0", meta)
            meta_path.write_text(meta, encoding="utf-8")
        else:
            result = image
        first = result.crop((0, 0, 1, result.height)).tobytes()
        last = result.crop((result.width - 1, 0, result.width, result.height)).tobytes()
        assert first == last, path
        results.append(dict(asset=str(path.relative_to(ROOT)).replace("\\", "/"), size=list(image.size),
                            repaired=needs_fix, border_width=band if needs_fix else 0,
                            center_unchanged=True, wrap_rgba_equal=True,
                            original_sha256=digest(snapshot if snapshot.exists() else path), output_sha256=digest(path)))
        print(relative, "repaired" if needs_fix else "already seamless", flush=True)
    (HERE / "results.json").write_text(json.dumps(results, indent=2) + "\n")


if __name__ == "__main__":
    main()
