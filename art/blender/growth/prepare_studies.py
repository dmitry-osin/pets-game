"""Prepare isolated, editable age studies from the author's OBJ and two Rodin GLBs."""
import bpy
import bmesh
from math import radians
from mathutils import Matrix, Vector


def newborn_material(folder):
    mat = bpy.data.materials.new('NewbornCoat')
    nodes = mat.node_tree.nodes
    shader = nodes.get('Principled BSDF')
    for index, (suffix, socket) in enumerate([('diffuse', 'Base Color'), ('roughness', 'Roughness'),
                                               ('metallic', 'Metallic'), ('normal', 'Normal')]):
        image = bpy.data.images.load(folder + '/texture_' + suffix + '.png')
        if index:
            image.colorspace_settings.name = 'Non-Color'
        image.pack()
        tex = nodes.new('ShaderNodeTexImage')
        tex.image = image
        tex.location = (-820, 350-310*index)
        value = tex.outputs['Color']
        if socket == 'Normal':
            normal = nodes.new('ShaderNodeNormalMap')
            normal.location = (-480, -550)
            mat.node_tree.links.new(value, normal.inputs['Color'])
            value = normal.outputs['Normal']
        mat.node_tree.links.new(value, shader.inputs[socket])
    return mat


def topology(mesh):
    bm = bmesh.new()
    bm.from_mesh(mesh)
    before = len(bm.verts)
    boundaries = sum(e.is_boundary for e in bm.edges)
    bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=.000002)
    print('Welded', before-len(bm.verts), 'vertices, boundaries', boundaries, '->',
          sum(e.is_boundary for e in bm.edges), 'non-manifold', sum(not e.is_manifold for e in bm.edges))
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()


def study(ref, day, folder):
    original = next(o for o in ref.objects if o.type == 'MESH')
    assert len(original.data.loop_triangles) == (1000000 if day == 1 else 500000)
    assert len(original.data.uv_layers) == 1
    scene = bpy.data.scenes.new('AgeStudy%02d' % day)
    window = bpy.context.window
    previous = window.scene
    window.scene = scene
    try:
        obj = original.copy()
        obj.data = original.data.copy()
        obj.name = obj.data.name = 'LeafDay%02d' % day
        scene.collection.objects.link(obj)
        bpy.context.view_layer.objects.active = obj
        obj.select_set(True)
        if day == 1:
            obj.data.materials.append(newborn_material(folder + '/newborn'))
        assert len(obj.material_slots) == 1
        for node in obj.active_material.node_tree.nodes:
            if node.type == 'TEX_IMAGE' and not node.image.packed_file:
                node.image.pack()
        # Align the three sources to X (head at -X) and put the soles at z=0.
        rotation = Matrix.Rotation(radians(0 if day == 10 else -90), 4, 'Z')
        obj.data.transform(rotation @ original.matrix_world)
        obj.matrix_world = Matrix.Identity(4)
        obj.data.update()
        bpy.context.view_layer.update()
        low, high = Vector(obj.bound_box[0]), Vector(obj.bound_box[6])
        print('Day', day, 'bounds', tuple(low), tuple(high))
        size = {1: 1.55, 4: 2.08, 10: 2.81}[day] / (high.x-low.x)
        obj.data.transform(Matrix.Scale(size, 4) @ Matrix.Translation(Vector((0, 0, -low.z))))
        obj.data.update()
        topology(obj.data)
        for f in obj.data.polygons:
            f.use_smooth = True
        mod = obj.modifiers.new('Gameplay density', 'DECIMATE')
        mod.ratio = 50000 / len(obj.data.loop_triangles)
        mod.use_collapse_triangulate = True
        bpy.context.view_layer.update()
        assert window.scene == scene and list(bpy.context.selected_objects) == [obj]
        result = obj.evaluated_get(bpy.context.evaluated_depsgraph_get())
        print('Gameplay', tuple(result.dimensions), len(result.data.loop_triangles), 'triangles')
        assert len(result.data.loop_triangles) <= 50000
        path = folder + '/study%d' % day
        if bpy.app.background:
            bpy.ops.wm.save_as_mainfile(filepath=path + '.blend', compress=True, copy=True)
        assert window.scene == scene and list(bpy.context.selected_objects) == [obj]
        bpy.ops.export_scene.gltf(filepath=path + '.glb', export_format='GLB', use_active_scene=True,
                                  use_selection=True, export_animations=False, export_apply=True, export_yup=True)
        print('EXPORTED', day)
    finally:
        window.scene = previous


def build():
    import hashlib
    from pathlib import Path
    import sys
    from zipfile import ZipFile

    assert bpy.app.background and not bpy.data.filepath
    archive, young, adult, dest = map(Path, sys.argv[sys.argv.index('--') + 1:])
    for file, digest in [
        (archive, '767285d0a2cb9db714b774c18316a08ae03e981aa0a58ceac5f00eb83947654f'),
        (young, 'b3e0ee9be9686b43d41da389d3f3659a14b38f1110bbe8cdc025201c9ff7a90d'),
        (adult, '548363a522ee532172dae16c72afbc435276a5ecc9f75481ca1aba7429749e0f'),
    ]:
        assert hashlib.sha256(file.read_bytes()).hexdigest() == digest, file.name
    dest = dest.resolve()
    dest.mkdir()
    folder = dest / 'newborn'
    folder.mkdir()
    with ZipFile(archive) as source:
        for name in ['base.obj', 'texture_diffuse.png', 'texture_normal.png',
                     'texture_metallic.png', 'texture_roughness.png']:
            (folder / name).write_bytes(source.read(name))
    for day, path in [(1, folder / 'base.obj'), (4, young), (10, adult)]:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        ref = bpy.context.scene
        ref.name = 'Original'
        if day == 1:
            bpy.ops.wm.obj_import(filepath=str(path), forward_axis='NEGATIVE_Z', up_axis='Y')
        else:
            bpy.ops.import_scene.gltf(filepath=str(path))
        study(ref, day, str(dest))
    print('COMPLETE', dest)


if __name__ == '__main__':
    build()
