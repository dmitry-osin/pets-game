"""Blender 5.3, background only. Build an editable copy and a candidate, never the live GLB."""
from pathlib import Path
import tempfile
import bmesh
import bpy
from mathutils import Vector, kdtree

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


def border(mesh):
    bm = bmesh.new()
    bm.from_mesh(mesh)
    points = {tuple(v.co) for v in bm.verts if v.is_boundary}
    bm.free()
    return points


segments = [scene.objects[f'Plush{i:02}'] for i in range(1,6)]
centers = [sum((Vector(v) for v in part.bound_box),Vector())/8 for part in segments]
edges = [border(part.data) for part in segments]
# Neighboring copies already share skin weights. Give them the same growth
# pivot too, easing back to each segment's own pivot over the next 7 cm.
seams = kdtree.KDTree(sum(map(len, edges))//2)
pivots = []
for i in range(4):
    shared = edges[i] & edges[i+1]
    assert len(shared) == (137,130,132,118)[i]
    pivots.append((centers[i] + centers[i+1]) * .5)
    for position in shared:
        seams.insert(position, i)
seams.balance()


for segment, center, flower in zip(segments, centers, flowers):
    assert segment.data.shape_keys is None
    basis = segment.shape_key_add(name='Basis',from_mix=False)
    plain = plain_fleece(segment.data, flower)
    controls = []
    for base, smooth in zip(basis.data, plain):
        _, seam, distance = seams.find(base.co)
        t = min(1, distance / .07)
        weight = t*t*(3-2*t)
        controls.append((base.co.lerp(smooth, weight), pivots[seam].lerp(center, weight)))
    for name, gain, length, fade in [('Hatchling',-.055,.978,1),('Young',-.027,.99,.55),('Adult',.065,1.04,0)]:
        key = segment.shape_key_add(name=name,from_mix=False)
        # Keep the underside seated. The rig controls length and leg contacts.
        for point, base, (smooth, pivot) in zip(key.data, basis.data, controls):
            p = base.co.lerp(smooth, fade)
            delta = p - pivot
            delta.z = max(0,delta.z)*.68
            point.co = p + delta*gain + axis * delta.dot(axis) * (length-1-gain)
        key.value = 0
assert bpy.context.scene == scene and set(bpy.context.selected_objects)=={rig}
assert all(im.packed_file for im in bpy.data.images if im.source=='FILE' and im.users>0)
bpy.ops.wm.save_as_mainfile(filepath=str(out/'leaf_growth.blend'),compress=True,copy=True)
assert bpy.context.scene == scene and set(bpy.context.selected_objects)=={rig}
bpy.ops.export_scene.gltf(filepath=str(out/'leaf.glb'), **options)
print('COMPLETE',out)
