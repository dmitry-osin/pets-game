"""Audit the packed palette, rest UVs and facial morphs without saving a .blend."""
from pathlib import Path
import runpy
import tempfile

import bpy
import numpy as np

assert bpy.app.background and not bpy.data.filepath
root = Path(__file__).resolve().parents[2]
source = root / 'art/tripo/leaf'
growth = root / 'art/blender/growth'
keys = ('LookLeft', 'LookRight', 'LookUp', 'LookDown', 'Blink', 'Smile')


def inspect_mesh(obj):
    mesh = obj.data
    uv = mesh.uv_layers.active
    assert uv and len(uv.data) == len(mesh.loops)
    assert all(np.isfinite(loop.uv).all() for loop in uv.data)
    offsets = []
    for name in keys:
        shape = mesh.shape_keys.key_blocks[name]
        assert len(shape.data) == len(mesh.vertices)
        distances = np.array([(v.co - b.co).length for v, b in zip(shape.data, mesh.vertices)])
        assert np.isfinite(distances).all() and distances.max() > 0, (obj.name, name)
        offsets.append(round(float(distances.max()), 5))
    print(obj.name, uv.name, len(mesh.vertices), offsets)


def verify_palette():
    bake = runpy.run_path(str(source / 'bake_palette.py'))
    positions, face, rgb = bake['atlas']()
    weights = bake['weights'](positions, face, rgb)
    bake['extend'](weights, positions[:, :, 2] > 0)
    # Compare decoded channels, independent of zlib version or PNG metadata.
    image = bpy.data.images.load(str(root / 'game/leaf/palette.png'), check_existing=False)
    image.alpha_mode = 'CHANNEL_PACKED'
    image.colorspace_settings.name = 'Non-Color'
    actual = np.empty_like(weights)
    image.pixels.foreach_get(actual.ravel())
    error = np.abs(np.rint(weights.clip(0, 1)*255) - np.rint(actual*255))
    assert error.max() == 0, (error.max(), np.count_nonzero(error))
    print('PASS palette', weights.shape)


with tempfile.TemporaryDirectory(prefix='Pets-eyes-') as folder:
    for day in (7, 1, 4, 10):
        path = source / 'leaf_50k.blend' if day == 7 else growth / f'age{day}.blend'
        copy = Path(folder) / path.name
        copy.write_bytes(path.read_bytes())
        bpy.ops.wm.open_mainfile(filepath=str(copy), load_ui=False, use_scripts=False)
        if day == 7:
            for side in ('L', 'R'):
                inspect_mesh(bpy.context.scene.objects['SoftFace' + side])
            verify_palette()
        else:
            inspect_mesh(bpy.context.scene.objects[f'LeafDay{day:02d}'])
print('PASS eye sources')
