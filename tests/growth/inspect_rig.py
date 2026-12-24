"""Run in Blender background mode on the editable copy. No file writes."""
from pathlib import Path
import math
import bpy
import bmesh

source = Path(__file__).resolve().parents[2] / 'art/blender/growth/leaf_growth.blend'
assert bpy.app.background and Path(bpy.data.filepath).resolve() == source
scene = bpy.context.scene
rig = scene.objects['LeafRig']
parts = [scene.objects[f'Plush{i:02}'] for i in range(1, 6)]
keys = ('Basis', 'Hatchling', 'Young', 'Adult')

# Compare with the open seam edges of the original plush segments.
borders = []
for part, expected in zip(parts, (137, 267, 262, 250, 118)):
    mesh = bmesh.new()
    mesh.from_mesh(part.data)
    assert sum(not e.is_manifold for e in mesh.edges) == expected
    assert tuple(part.data.shape_keys.key_blocks.keys()) == keys
    borders.append({tuple(v.co): v.index for v in mesh.verts if v.is_boundary})
    assert len(borders[-1]) == expected
    mesh.free()

pairs = []
for a, b in zip(borders, borders[1:]):
    pairs.append([(a[p], b[p]) for p in a.keys() & b.keys()])
assert [len(seam) for seam in pairs] == [137, 130, 132, 118]

animation = rig.animation_data_create()
graph = bpy.context.evaluated_depsgraph_get()
samples = 0
for key in keys:
    for part in parts:
        for shape in part.data.shape_keys.key_blocks[1:]:
            shape.value = 1.0 if shape.name == key else 0.0
    for name in ('Nest-loop', 'Crawl-loop', 'Carry-loop', 'BallNose', 'WakeStretch', 'GreetingWave'):
        action = bpy.data.actions[name]
        animation.action = action
        animation.action_slot = action.slots[0]
        first, last = map(int, action.frame_range)
        positions = []
        # Nest-loop crosses its neutral pose at the start, middle and end.
        for step in range(5):
            frame = first + (last - first) * step // 4
            scene.frame_set(frame)
            pose = rig.evaluated_get(graph).pose
            positions.append(tuple(round(value, 6) for b in pose.bones for row in b.matrix for value in row))
            surfaces = []
            for part in parts:
                vertices = part.evaluated_get(graph).data.vertices
                assert len(vertices) == len(part.data.vertices)
                assert all(math.isfinite(v.co.length_squared) for v in vertices)
                surfaces.append(vertices)
            for i, seam in enumerate(pairs):
                left, right = surfaces[i:i+2]
                gap = max((left[a].co - right[b].co).length for a, b in seam)
                assert gap < 1e-6, (key, name, frame, 'seam', i+1, gap)
            samples += 1
        assert len(set(positions)) > 1, (key, name)
print('PASS', samples, 'evaluated poses, 517 matching seam pairs per pose')
