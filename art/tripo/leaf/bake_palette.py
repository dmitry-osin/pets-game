"""Bake palette weights from leaf_50k.blend in Blender's background mode."""
from pathlib import Path
import struct
import zlib

import bpy
import numpy as np


def raster(mesh, size, coords):
    # Interpolate rest positions in atlas space so masks follow all blend shapes.
    uv = np.array([loop.uv[:] for loop in mesh.uv_layers.active.data]) * size - .5
    xyz = np.array([v.co[:] for v in mesh.vertices])
    for tri in mesh.loop_triangles:
        if tri.material_index != 0:
            continue
        points = uv[list(tri.loops)]
        a, b, c = points
        ab, ac = b - a, c - a
        det = ab[0] * ac[1] - ab[1] * ac[0]
        if abs(det) < 1e-8:
            continue
        x0, y0 = np.maximum(0, np.ceil(points.min(axis=0)).astype(int))
        x1, y1 = np.minimum(size, np.floor(points.max(axis=0)).astype(int) + 1)
        if x1 <= x0 or y1 <= y0:
            continue
        y, x = np.mgrid[y0:y1, x0:x1]
        s = ((x - a[0]) * ac[1] - (y - a[1]) * ac[0]) / det
        t = ((y - a[1]) * ab[0] - (x - a[0]) * ab[1]) / det
        keep = (s >= 0) & (t >= 0) & (s + t <= 1)
        p, q, r = xyz[list(tri.vertices)]
        coords[y[keep], x[keep]] = p + s[keep, None] * (q - p) + t[keep, None] * (r - p)


def atlas():
    image = bpy.data.images["cute_caterpillar_3d_model_basecolor"]
    size, height = image.size
    assert size == height
    pixels = np.empty(size * size * 4, dtype=np.float32)
    image.pixels.foreach_get(pixels)
    rgb = pixels.reshape(size, size, 4)[:, :, :3]
    coords = np.zeros_like(rgb)
    for name in ["SoftFaceL", "SoftFaceR"]:
        raster(bpy.data.objects[name].data, size, coords)
    face = coords[:, :, 2] > 0
    for i in range(1, 6):
        raster(bpy.data.objects[f"Plush{i:02}"].data, size, coords)
    return coords, face, rgb


def ramp(x, low, high):
    return np.clip((x - low) / (high - low), 0, 1)


def weights(coords, face, rgb):
    x, y, z = np.moveaxis(coords, -1, 0)
    r, g, b = np.moveaxis(rgb, -1, 0)
    # The face is tilted by 12 degrees relative to the body in the rest pose.
    u = np.abs(.978 * (x + .52) - .208 * (z - .966))
    v = .208 * (x + .52) + .978 * (z - .966)
    eye = (y < -.53) & (np.hypot(u - .19, v) < .117)
    iris = eye * ramp(r - b, .08, .21) * (1 - ramp(g, .38, .55))
    glint = eye * ramp(b, .83, .96)
    cheeks = ramp(-y, .51, .6) * ramp(-v, .085, .135) * ramp(u, .15, .235)
    cheeks *= 1 - ramp(-v, .24, .33)
    blush = cheeks * ramp(r - g, .10, .255) * ramp(g, .4, .58)
    sprout = ramp(v, .405, .45)
    stems = sprout * (1 - ramp(u, .127, .155))
    brow = np.hypot((u - .205) / .205, (v - .045) / .25)
    muzzle = np.hypot(u / .47, (v + .199) / .223)
    hood = (1 - sprout) * (1 - (1 - ramp(np.minimum(brow, muzzle), .92, 1.10)) * ramp(-y, .42, .55))
    # Hood and leaves never touch. The shared red/green weight marks the stem.
    head = np.stack((hood + stems, sprout, iris + glint, blush), axis=-1)

    # Restrict the warm flower colors to the four raised blossoms.
    centers = [(.088, -.423, .549), (.412, -.153, .701), (.77, .102, .631), (1.095, .364, .547)]
    distance = np.minimum.reduce([np.sqrt((x - cx)**2 + (y - cy)**2 + (z - cz)**2)
                                  for cx, cy, cz in centers])
    flower = (1 - ramp(distance, .135, .166)) * ramp(r, .68, .84) * ramp(b, .32, .47)
    pollen = (1 - ramp(distance, .032, .046)) * (1 - ramp(b, .47, .61))
    petals = flower * (1 - pollen)
    neck = (1 - ramp(x, -.42, -.28)) * ramp(-y, .05, .18)
    belly = np.maximum(neck, 1 - ramp(z, .40, .49)) * ramp(r - g, .038, .08) * (1 - flower)
    # The previously unused torso alpha softens the whole flower, including its baked shadow.
    patch = 1 - ramp(distance, .135, .21)
    body = np.stack((belly, petals, pollen, patch), axis=-1)
    return np.where(face[:, :, None], head, body)


def extend(data, valid):
    # Pad the UV islands for bilinear filtering and mipmaps.
    for _ in range(5):
        filled = valid.copy()
        for axis in (0, 1):
            for shift in (-1, 1):
                edge = np.roll(valid, shift, axis) & ~filled
                data[edge] = np.roll(data, shift, axis)[edge]
                filled |= edge
        valid = filled


def write_png(path, data):
    # Store four independent linear channels, without premultiplication.
    def chunk(tag, payload):
        return struct.pack(">I", len(payload)) + tag + payload + struct.pack(">I", zlib.crc32(tag + payload))
    h, w, _ = data.shape
    rows = np.rint(data[::-1].clip(0, 1) * 255).astype(np.uint8)
    raw = b"".join(b"\0" + row.tobytes() for row in rows)
    header = struct.pack(">2I5B", w, h, 8, 6, 0, 0, 0)
    path.write_bytes(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", header)
                     + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


if __name__ == "__main__":
    assert Path(bpy.data.filepath).name == "leaf_50k.blend"
    positions, is_face, albedo = atlas()
    mask = weights(positions, is_face, albedo)
    extend(mask, positions[:, :, 2] > 0)
    write_png(Path(__file__).resolve().parents[3] / "game/leaf/palette.png", mask)
