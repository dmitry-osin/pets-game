"""Blender 5.3, background only. Build an editable copy and a candidate, never the live GLB."""
from pathlib import Path
import tempfile
import bpy
from mathutils import Vector

repo = Path(__file__).resolve().parents[3]
source = repo / 'art/tripo/leaf/leaf_50k.blend'
assert bpy.app.background and Path(bpy.data.filepath).resolve() == source
scene = bpy.context.scene
rig = scene.objects['LeafRig']
assert len(rig.data.bones) == 21 and len(bpy.data.actions) == 24
assert set(bpy.context.selected_objects) == {rig}
assert len([o for o in scene.objects if o.type == 'MESH']) == 16
out = Path(tempfile.mkdtemp(prefix='Pets-test-growth04-'))
print('OUTPUT',out,flush=True)
options = dict(export_format='GLB', use_active_scene=True, export_yup=True,
               export_animation_mode='ACTIONS', export_all_vertex_colors=True)
bpy.ops.export_scene.gltf(filepath=str(out/'control.glb'), **options)
# Raised stitching and the local spine axis in the source mesh (see bake_palette.py).
flowers = [None, (.088, -.423, .549), (.412, -.153, .701), (.77, .102, .631), (1.095, .364, .547)]
axis = Vector((.80, .60, 0))

def plain_fleece(mesh, flower):
    coords = [p.co.copy() for p in mesh.vertices]
    if flower is None:
        return coords
    adjacent = [[] for _ in coords]
    for e in mesh.edges:
        a, b = e.vertices
        adjacent[a].append(b)
        adjacent[b].append(a)
    weights = [max(0, min(1, (.19 - (p-Vector(flower)).length)/.06)) for p in coords]
    # Relax only the embossed petals. Keep the UVs, topology and seam vertices fixed.
    for _ in range(24):
        result = coords.copy()
        for v, weight in enumerate(weights):
            if weight and adjacent[v]:
                average = sum((coords[n] for n in adjacent[v]), Vector()) / len(adjacent[v])
                result[v] = coords[v].lerp(average, .52 * weight)
        coords = result
    return coords


for i in range(1,6):
    segment = scene.objects[f'Plush{i:02}']
    assert segment.data.shape_keys is None
    basis = segment.shape_key_add(name='Basis',from_mix=False)
    center = sum((Vector(v) for v in segment.bound_box),Vector())/8
    plain = plain_fleece(segment.data, flowers[i-1])
    for name, gain, length, fade in [('Hatchling',-.055,.978,1),('Young',-.027,.99,.55),('Adult',.065,1.04,0)]:
        key = segment.shape_key_add(name=name,from_mix=False)
        # Keep the underside seated. The rig controls length and leg contacts.
        for point, base, smooth in zip(key.data, basis.data, plain):
            p = base.co.lerp(smooth, fade)
            delta = p - center
            delta.z = max(0,delta.z)*.68
            point.co = p + delta*gain + axis * delta.dot(axis) * (length-1-gain)
        key.value = 0
assert bpy.context.scene == scene and set(bpy.context.selected_objects)=={rig}
assert all(im.packed_file for im in bpy.data.images if im.source=='FILE' and im.users>0)
bpy.ops.wm.save_as_mainfile(filepath=str(out/'leaf_growth.blend'),compress=True,copy=True)
assert bpy.context.scene == scene and set(bpy.context.selected_objects)=={rig}
bpy.ops.export_scene.gltf(filepath=str(out/'leaf.glb'), **options)
print('COMPLETE',out)
