"""Assemble level 3 imagegen extensions and make their horizontal wraps exact.

Run from the repository root: python ArtSource/Level3/build_backgrounds.py
Original textures are read-only. Requires Pillow, NumPy and SciPy.
"""
from pathlib import Path
import hashlib
import json
import re
import uuid

import numpy as np
from PIL import Image
from scipy.ndimage import map_coordinates, median_filter

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / "ArtSource/Level3"
OUTPUT = ROOT / "Assets/Backgrounds/Level3"
HEIGHT = 941
LAYERS = [
    dict(name="Sky", source="Assets/Backgrounds/Distant/Mountains2.png", generated=["sky", "sky"], factor=1.0, width=2090, opaque=True),
    dict(name="Mountains", source="Assets/Backgrounds/Intermiediate/Mountains.png", generated=["mountains", "mountains"], factor=.98, width=2508, opaque=False),
    dict(name="Hills", source="Assets/Backgrounds/Intermiediate/Hills.png", generated=["hills", "hills"], factor=.92, width=4180, opaque=False),
    dict(name="Meadow", source="Assets/Backgrounds/Close/Hill2.png", generated=["foreground_left", "foreground_right"], factor=.7, width=6688, opaque=False),
]


def read(path):
    data = np.asarray(Image.open(path).convert("RGBA"), dtype=np.float32) / 255
    data[data[:, :, 3] == 0, :3] = 0
    return data


def smooth(t):
    return t * t * (3 - 2 * t)


def skyline(data):
    return np.argmax(data[:, :, 3] > .7, axis=0).astype(np.float32)


def generated(name, original, opaque):
    image = Image.open(SOURCE / "Generated" / (name + ".png")).convert("RGBA")
    # Premultiplied resampling prevents dark/colored halos at transparent edges.
    image = image.convert("RGBa").resize((round(image.width * HEIGHT / image.height), HEIGHT), Image.Resampling.LANCZOS).convert("RGBA")
    data = np.asarray(image, dtype=np.float32) / 255
    if opaque:
        data[:, :, 3] = 1
        return data
    top = median_filter(skyline(data), size=3).astype(int)
    y = np.arange(HEIGHT)[:, None]
    x = np.arange(data.shape[1])
    # Keep the contour, remove generated transparency noise and edge matte.
    edge_color = data[np.minimum(top + 3, HEIGHT - 1), x, :3]
    edge = (y >= top[None, :]) & (y <= top[None, :] + 2)
    data[:, :, :3] = np.where(edge[:, :, None], edge_color[None, :, :], data[:, :, :3])
    data[:, :, 3] = np.clip(y - top[None, :] + .5, 0, 1)
    data[data[:, :, 3] == 0, :3] = 0
    # Match the original's lower gradient without changing the flower/tree colors.
    delta = np.median(original[:, :, :3], axis=1) - np.median(data[:, :, :3], axis=1)
    weight = smooth(np.clip((np.arange(HEIGHT) / HEIGHT - .76) / .18, 0, 1))
    data[:, :, :3] = np.clip(data[:, :, :3] + delta[:, None, :] * weight[:, None, None], 0, 1)
    return data


def warp_top(data, target):
    """Move each skyline column smoothly, anchored at the existing bottom edge."""
    old = skyline(data)
    y = np.arange(HEIGHT, dtype=np.float32)[:, None]
    yy = old[None, :] + (y - target[None, :]) * ((HEIGHT - 1 - old) / np.maximum(1, HEIGHT - 1 - target))[None, :]
    xx = np.broadcast_to(np.arange(data.shape[1], dtype=np.float32), yy.shape)
    result = np.empty_like(data)
    # Interpolate premultiplied RGB, then return to straight alpha.
    premult = data.copy()
    premult[:, :, :3] *= premult[:, :, 3:4]
    for ch in range(4):
        result[:, :, ch] = map_coordinates(premult[:, :, ch], [yy, xx], order=1, mode="nearest")
    result[:, :, :3] /= np.maximum(result[:, :, 3:4], 1e-7)
    result[result[:, :, 3] == 0, :3] = 0
    return result


def join(left, right, count, opaque):
    a, b = left[:, -count:].copy(), right[:, :count].copy()
    weight = smooth(np.linspace(0, 1, count, dtype=np.float32))[None, :, None]
    if not opaque:
        target = skyline(a) * (1 - weight[0, :, 0]) + skyline(b) * weight[0, :, 0]
        a, b = warp_top(a, target), warp_top(b, target)
    a[:, :, :3] *= a[:, :, 3:4]
    b[:, :, :3] *= b[:, :, 3:4]
    blend = a * (1 - weight) + b * weight
    blend[:, :, :3] /= np.maximum(blend[:, :, 3:4], 1e-7)
    return np.concatenate([left[:, :-count], blend, right[:, count:]], axis=1)


def periodic(data, opaque, band=192):
    data = data.copy()
    weight = 1 - smooth(np.linspace(0, 1, band, dtype=np.float32))
    if not opaque:
        top = skyline(data)
        common = (top[0] + top[-1]) * .5
        target = top.copy()
        target[:band] += weight * (common - top[0])
        target[-band:] += weight[::-1] * (common - top[-1])
        data[:, :band] = warp_top(data[:, :band], target[:band])
        data[:, -band:] = warp_top(data[:, -band:], target[-band:])
    # Low-frequency border correction, with a zero-slope falloff into the art.
    # Correct premultiplied RGB and alpha together, so transparent seams match too.
    data[:, :, :3] *= data[:, :, 3:4]
    common = (data[:, 0] + data[:, -1]) * .5
    data[:, :band] += (common - data[:, 0])[:, None, :] * weight[None, :, None]
    data[:, -band:] += (common - data[:, -1])[:, None, :] * weight[::-1][None, :, None]
    data = np.clip(data, 0, 1)
    data[:, :, :3] /= np.maximum(data[:, :, 3:4], 1e-7)
    data = np.clip(data, 0, 1)
    # Identical edge columns and their neighbors: both value and first derivative
    # agree at the wrap, rather than simply hiding a discontinuity in one pixel.
    common = (data[:, 0] + data[:, -1]) * .5
    data[:, :2] = common[:, None, :]
    data[:, -2:] = common[:, None, :]
    data[data[:, :, 3] == 0, :3] = 0
    return np.uint8(np.rint(data * 255))


def meta_for(path, source, name):
    meta_path = Path(str(path) + ".meta")
    guid = re.search(r"^guid: (\w+)", meta_path.read_text(), re.M).group(1) if meta_path.exists() else uuid.uuid4().hex
    meta = Path(str(source) + ".meta").read_text(encoding="utf-8-sig")
    meta = re.sub(r"^guid: \w+", "guid: " + guid, meta, flags=re.M)
    meta = re.sub(r"  internalIDToNameTable:.*?  externalObjects:", "  internalIDToNameTable: []\n  externalObjects:", meta, flags=re.S)
    meta = re.sub(r"maxTextureSize: \d+", "maxTextureSize: 8192", meta)
    meta = re.sub(r"textureCompression: \d+", "textureCompression: 0", meta)
    meta = re.sub(r"  spriteSheet:.*?  mipmapLimitGroupName:", "  spriteSheet:\n    serializedVersion: 2\n    sprites: []\n    outline: []\n    physicsShape: []\n    bones: []\n    spriteID: " + uuid.uuid4().hex + "\n    internalID: 0\n    vertices: []\n    indices:\n    edges: []\n    weights: []\n    secondaryTextures: []\n    nameFileIdTable: {}\n  mipmapLimitGroupName:", meta, flags=re.S)
    meta = re.sub(r"  spriteGenerateFallbackPhysicsShape: \d+", "  spriteGenerateFallbackPhysicsShape: 0", meta)
    meta_path.write_text(meta, encoding="utf-8")
    return guid


def main():
    OUTPUT.mkdir(parents=True, exist_ok=True)
    folder_meta = OUTPUT.with_suffix(".meta")
    if not folder_meta.exists():
        folder_meta.write_text("fileFormatVersion: 2\nguid: " + uuid.uuid4().hex + "\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n")
    results = []
    for layer in LAYERS:
        source = ROOT / layer["source"]
        original = read(source)
        left = generated(layer["generated"][0], original, layer["opaque"])
        right = generated(layer["generated"][1], original, layer["opaque"])
        overlap = 160 if layer["opaque"] else 256
        extra = (layer["width"] - original.shape[1]) // 2
        left_count = extra + overlap
        right_count = layer["width"] - original.shape[1] - extra + overlap
        assert left.shape[1] >= left_count and right.shape[1] >= right_count
        composed = join(left[:, :left_count], original, overlap, layer["opaque"])
        composed = join(composed, right[:, -right_count:], overlap, layer["opaque"])
        pixels = periodic(composed, layer["opaque"], band=min(192, extra))
        assert pixels.shape == (HEIGHT, layer["width"], 4)
        assert np.array_equal(pixels[:, 0], pixels[:, -1])
        assert np.array_equal(pixels[:, 1], pixels[:, -2])
        path = OUTPUT / (layer["name"] + "-seamless.png")
        Image.fromarray(pixels).save(path)
        guid = meta_for(path, source, layer["name"])
        results.append(dict(layer=layer["name"], source=layer["source"], source_sha256=hashlib.sha256(source.read_bytes()).hexdigest(), factor=layer["factor"], size=[layer["width"], HEIGHT], width_multiplier=layer["width"]/original.shape[1], asset=str(path.relative_to(ROOT)).replace("\\", "/"), guid=guid, identical_wrap_edges=True))
        print(layer["name"], pixels.shape[1], "x", HEIGHT, "edge difference = 0")
    (SOURCE / "backgrounds.json").write_text(json.dumps(results, indent=2), encoding="utf-8")


if __name__ == "__main__":
    main()
