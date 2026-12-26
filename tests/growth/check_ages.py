"""Blender background audit for the three playable versions of Leaf."""
from pathlib import Path
import math
import bpy
import bmesh

assert bpy.app.background and not bpy.data.filepath
root = Path(__file__).resolve().parents[2] / 'art/blender/growth'
for day in (1, 4, 10):
    path = root / f'age{day}.blend'
    bpy.ops.wm.open_mainfile(filepath=str(path), load_ui=False, use_scripts=False)
    scene = bpy.context.scene
    rig = scene.objects['LeafRig']
    obj = scene.objects[f'LeafDay{day:02d}']
    assert len(rig.data.bones) == 21 and len(bpy.data.actions) == 24
    assert len(obj.data.shape_keys.key_blocks) == 14
    assert set(bpy.context.selected_objects) == {obj, rig}
    assert [o for o in scene.objects if o.type == 'MESH' and not o.hide_get()] == [obj]
    assert len(obj.data.loop_triangles) == 50000
    assert all(n.image.packed_file for n in obj.active_material.node_tree.nodes if n.type == 'TEX_IMAGE')
    mesh = bmesh.new()
    mesh.from_mesh(obj.data)
    bmesh.ops.remove_doubles(mesh, verts=list(mesh.verts), dist=.000002)
    edges = sum(not e.is_manifold for e in mesh.edges)
    assert edges == 0, (day, 'non-manifold edges after UV weld', edges)
    mesh.free()
    # Painted eye and lip landmarks must move rigidly with the skull in the sleep pose.
    features = obj.data.color_attributes['Features'].data
    mouth = obj.data.shape_keys.key_blocks['Sip'].data
    skull = obj.vertex_groups['Skull'].index
    face = [v for v in obj.data.vertices if features[v.index].color[2] > .98 or
            (mouth[v.index].co-v.co).length > .032]
    assert len(face) > 400
    loose = [v for v in face if not any(w.group == skull and w.weight > .999 for w in v.groups)]
    print(day, len(loose), 'loose face vertices of', len(face))
    assert not loose, (day, 'face follows chest',len(loose))
    animation = rig.animation_data_create()
    graph = bpy.context.evaluated_depsgraph_get()
    for name in ('Nest-loop', 'Crawl-loop', 'Carry-loop', 'GreetingWave', 'WakeStretch'):
        action = bpy.data.actions[name]
        animation.action = action
        animation.action_slot = action.slots[0]
        start, end = map(int, action.frame_range)
        for i in range(5):
            scene.frame_set(start + (end-start)*i//4)
            posed = obj.evaluated_get(graph).data
            inverse = rig.evaluated_get(graph).pose.bones['Skull'].matrix.inverted()
            rest = rig.data.bones['Skull'].matrix_local.inverted()
            max_error = max(((inverse @ posed.vertices[v.index].co) - (rest @ v.co)).length for v in face)
            assert math.isfinite(max_error) and max_error < .00001, (day, name, i, max_error)
    print('PASS', day, '25 poses')
