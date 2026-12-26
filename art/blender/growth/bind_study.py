"""Bind the three reduced source meshes to the original LeafRig without changing day seven."""
from pathlib import Path
import sys
import bpy
from math import cos, sin, sqrt
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

# Length, longitudinal offset, lateral offset, segment anchors, foot heights and head centre.
# Measurements are in the aligned study frame (metres, Z up).
FORMS = {
    1: (.65, -.18, -.03, [-.255, -.115, .055, .27, .45], .085, (-.28, 0, .62)),
    4: (.82, -.065, -.11, [-.38, .055, .23, .41, .746], .101, (-.50, 0, .83)),
    10: (1.07, .015, -.115, [-.65, -.09, .27, .62, 1.06], .128, (-.74, -.025, 1.04)),
}
# Eyes from left to right on the reference, lips and base of the leaf stalks.
FEATURES = {
    1: ((-.62, .006, .738), (-.28, -.39, .623), (-.511, -.212, .49), 1.007),
    4: ((-.835, -.157, .94), (-.412, -.4, .835), (-.739, -.39, .679), 1.25),
    10: ((-1.144, -.261, 1.20), (-.602, -.497, 1.061), (-.969, -.469, .895), 1.59),
}
AXES = Matrix(((.8, -.6, 0), (.6, .8, 0), (0, 0, 1)))


def smooth(start, end, value):
    t = max(0., min(1., (value - start) / (end - start)))
    return t * t * (3 - 2 * t)


def weights(p, day):
    scale, _, _, centres, foot, head = FORMS[day]
    x, y, z = p
    near = y < (.01 if day == 1 else .08)
    side = 'R' if near else 'L'
    top = FEATURES[day][3]
    eye = Vector(head)
    # The cheek bulges farther from the skull than the neck. Blend only
    # through the sloping collar, never through an eyelid or a lip.
    collar = (z - .42*(x-eye.x) - .18*y) / top
    h = smooth(.23, .42, collar) * smooth(.52, .33, (x-eye.x)/top)
    left, right, lips, _ = FEATURES[day]
    span = (Vector(left)-Vector(right)).length
    face = min((p-Vector(anchor)).length for anchor in (left, right, lips))
    h = max(h, smooth(.56, .44, face / span))
    leaf = smooth(top-.023, top+.06, z)
    if z > top-.045:
        h = 1.
    groups = {}
    if h:
        groups['Skull'] = h * (1-leaf)
        groups['Antenna'+('R' if x < eye.x+.05 else 'L')] = leaf
    if h == 1:
        return groups
    toe = 1-smooth(foot*.93, foot*2.08, z)
    toe *= smooth(.03, .17, abs(y - (.02 if day == 1 else .08))/scale)
    choices = (0, 2, 4) if day == 1 else (0, 1, 3, 4)
    leg = min(choices, key=lambda i: abs(centres[i]-x))
    index = (0, 1, 1, 3, 4)[leg]
    # The waving paw travels a full metre. A fused ankle cannot follow that arc.
    # This side retains the planted shoulder. A separate paw performs the wave.
    if index == 0 and not near:
        toe = 0
    groups[f'Step{index+1:02}{side}'] = (1-h)*toe
    i = next((i for i in range(4) if centres[i+1] >= x), 3)
    t = smooth(centres[i], centres[i+1], x)
    groups[f'Body{i+1:02}'] = (1-h)*(1-toe)*(1-t)
    groups[f'Body{i+2:02}'] = (1-h)*(1-toe)*t
    return groups


def expressions(p, day):
    left, right, mouth, top = FEATURES[day]
    u, v, lips = Vector(left), Vector(right), Vector(mouth)
    axis = (v-u).normalized()
    outward = axis.cross(Vector((0,0,1))).normalized()
    up = outward.cross(axis)
    span = (v-u).length
    delta = p - (u if (p-u).length < (p-v).length else v)
    width = delta.dot(axis)
    height = delta.dot(up)
    eye = smooth(.44, .22, delta.length/span)
    if eye:
        yield 'Blink', up * (-height - .035*span) * .22 * eye
        for key, direction in [('Left', -axis), ('Right', axis), ('Up', up), ('Down', -up)]:
            yield 'Look'+key, direction * (.053*span*eye)
    brow = smooth(.28, .12, (delta-up*span*.39).length/span)
    if brow:
        yield 'Lift', up * (.063*span*brow)
    delta = p-lips
    mouth = smooth(.43, .22, delta.length/span)
    if mouth:
        x = axis * delta.dot(axis)
        y = up * delta.dot(up)
        for key, change in [('Smile', x*.18 + up*.23*x.length), ('Surprise', y*.28-x*.13),
                            ('Nibble', y*.37), ('Chew', -y*.48), ('Lick', up*.05*span-y*.12),
                            ('Sip', -x*.34-y*.47+outward*.045*span)]:
            yield key, change*mouth
    cheek = smooth(.60, .30, delta.length/span)
    if cheek:
        yield 'Puff', outward * (.053*span*cheek)


def accessibility(mesh):
    # Local, cosine-weighted hemisphere. Use only short rays to keep moving
    # limbs free from large baked shadows cast by their neighbours.
    tree = BVHTree.FromPolygons([v.co for v in mesh.vertices],
                                [p.vertices[:] for p in mesh.polygons], all_triangles=True)
    samples = []
    for i in range(32):
        r = sqrt((i+.5)/32)
        samples.append(Vector((r*cos(i*2.399963), r*sin(i*2.399963), sqrt(1-r*r))))
    for vertex in mesh.vertices:
        rot = Vector((0,0,1)).rotation_difference(vertex.normal)
        origin = vertex.co + vertex.normal*.002
        hits = 0.
        for ray in samples:
            dist = tree.ray_cast(origin, rot @ ray, .22)[3]
            if dist is not None:
                hits += 1 - dist/.22
        yield max(.52, 1-hits/32)


def soften_lids(mesh, coords, day, blink):
    # Relax the sculpted eye rims only in the closed shape. UV seams share
    # neighbours so the two sides of each seam travel together.
    left, right = map(Vector, FEATURES[day][:2])
    span = (right-left).length
    ids = {}
    welded = [ids.setdefault(tuple(v.co), i) for i, v in enumerate(mesh.vertices)]
    near = {}
    for i in ids.values():
        dist = min((coords[i]-left).length, (coords[i]-right).length) / span
        if dist < .37:
            near[i] = smooth(.37, .255, dist)
    links = {i: set() for i in near}
    for edge in mesh.edges:
        a, b = (welded[i] for i in edge.vertices)
        if a in links: links[a].add(b)
        if b in links: links[b].add(a)
    points = [v.co.copy() for v in blink.data]
    for _ in range(18):
        step = {i: points[i].lerp(sum((points[j] for j in js), Vector()) / len(js), .58*near[i])
                for i, js in links.items()}
        for i, p in step.items():
            points[i] = p
    for i, j in enumerate(welded):
        if j in near:
            blink.data[i].co = points[j]


def bind(rig, folder, day):
    scale, along, lateral, _, _, _ = FORMS[day]
    bpy.ops.import_scene.gltf(filepath=str(folder / f'study{day}.glb'))
    obj, = bpy.context.selected_objects
    assert obj.type == 'MESH' and len(obj.data.loop_triangles) == 50000
    mesh = obj.data
    coords = [obj.matrix_world @ v.co for v in mesh.vertices]
    obj.matrix_world = Matrix.Identity(4)
    offset = Vector((along, lateral, 0))
    groups = {b.name: obj.vertex_groups.new(name=b.name) for b in rig.data.bones}
    for v, p in zip(mesh.vertices, coords):
        rest = p/scale + offset
        if day == 1:
            # Give the last body marker room under the short tail in the crawl.
            rest.x += .093 * smooth(.14, .57, p.x)
        v.co = AXES @ rest
        influence = weights(p, day)
        assert abs(sum(influence.values())-1)<.00001
        for bone, amount in influence.items():
            if amount > 0:
                groups[bone].add([v.index], amount, 'REPLACE')
    # Store immutable coordinates for fine fleece and eyelid shading in the game.
    # UV channels follow the moving skin and stay independent of the source atlas.
    detail = mesh.uv_layers.new(name='Surface')
    features = mesh.color_attributes.new(name='Features', type='FLOAT_COLOR', domain='POINT')
    mesh.color_attributes.active_color = features
    u, v, _, _ = FEATURES[day]
    u, v = Vector(u), Vector(v)
    across = (v-u).normalized()
    up = across.cross(Vector((0,0,1))).normalized().cross(across)
    span = (u-v).length
    occlusion = list(accessibility(mesh))
    for i, p in enumerate(coords):
        d = p - (u if (p-u).length < (p-v).length else v)
        # Sample the original yellow/sage alternation along the rest spine.
        bands = {1: [.03,.28,.66], 4: [-.215,.107,.415,.745], 10: [-.395,.094,.556,1.005]}[day]
        yellow = 1.
        for j, centre in enumerate(bands):
            yellow += (1 if j % 2 else -1) * smooth(centre-.067,centre+.067,p.x)
        head = smooth(.41,.19,(p-Vector(FORMS[day][5])).length / FEATURES[day][3])
        yellow = max(yellow, smooth(.42,.65,p.z/FEATURES[day][3]),head)
        features.data[i].color = (
            max(0, min(1, .5+d.dot(across)/span)),
            max(0, min(1, .5+d.dot(up)/span)),
            1. if d.length < .43*span else .72*occlusion[i],
            yellow)
    for loop in mesh.loops:
        p = coords[loop.vertex_index]
        detail.data[loop.index].uv = (p.x + .57*p.y, p.z - .31*p.y)
    mesh.update()
    obj.shape_key_add(name='Basis', from_mix=False)
    keys = {}
    for i, p in enumerate(coords):
        for key, change in expressions(p, day):
            if key not in keys:
                keys[key] = obj.shape_key_add(name=key, from_mix=False)
                keys[key].value = 0
            keys[key].data[i].co += AXES @ (change / scale)
    assert len(keys) == 13
    soften_lids(mesh, coords, day, keys['Blink'])
    obj.parent = rig
    mod = obj.modifiers.new('LeafRig', 'ARMATURE')
    mod.object = rig
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    # Keep the control meshes for inspection, but show only the candidate on open.
    for other in bpy.context.scene.objects:
        if other.type == 'MESH' and other != obj:
            other.hide_set(True)
            other.hide_render = True
    bpy.context.view_layer.update()
    assert bpy.context.scene.name == 'Leaf' and set(bpy.context.selected_objects) == {obj, rig}
    out = folder / f'age{day}'
    bpy.ops.wm.save_as_mainfile(filepath=str(out)+'.blend', compress=True, copy=True)
    assert bpy.context.scene.name == 'Leaf' and set(bpy.context.selected_objects) == {obj, rig}
    bpy.ops.export_scene.gltf(filepath=str(out)+'.glb', export_format='GLB', use_active_scene=True,
                             use_selection=True, export_animations=False, export_yup=True, export_vertex_color='ACTIVE')
    lips = AXES @ (Vector(FEATURES[day][2])/scale+offset)
    print('DAY', day, 'mouth', tuple(lips), 'export', out)


if __name__ == '__main__':
    source = Path(__file__).resolve().with_name('leaf_growth.blend')
    assert bpy.app.background and Path(bpy.data.filepath).resolve() == source
    args = sys.argv[sys.argv.index('--')+1:]
    bind(bpy.context.scene.objects['LeafRig'], Path(args[0]).resolve(), int(args[1]))
