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
for part, expected in zip(parts, (137, 267, 262, 250, 118)):
    mesh = bmesh.new()
    mesh.from_mesh(part.data)
    assert sum(not e.is_manifold for e in mesh.edges) == expected
    assert tuple(part.data.shape_keys.key_blocks.keys()) == keys
    mesh.free()

animation = rig.animation_data_create()
graph = bpy.context.evaluated_depsgraph_get()
samples = 0
for key in keys:
    for part in parts:
        for shape in part.data.shape_keys.key_blocks[1:]:
            shape.value = 1.0 if shape.name == key else 0.0
    for name in ('Nest-loop', 'Crawl-loop', 'Carry-loop', 'BallNose', 'WakeStretch'):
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
            for part in parts:
                vertices = part.evaluated_get(graph).data.vertices
                assert len(vertices) == len(part.data.vertices)
                assert all(math.isfinite(v.co.length_squared) for v in vertices)
            samples += 1
        assert len(set(positions)) > 1, (key, name)
print('PASS', samples, 'evaluated poses, original seam counts')
