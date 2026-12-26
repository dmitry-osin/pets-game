"""Adapt the two approved Rodin GLBs in a clean Blender 5.3 background process."""
from pathlib import Path
import math
import sys
import hashlib
import bpy
import bmesh
from mathutils.bvhtree import BVHTree

assert bpy.app.background and not bpy.data.filepath
root = Path(sys.argv[-1]).resolve()
assert sys.argv[-3] == "--" and sys.argv[-2] in {"egg", "nest"}
nest_job = sys.argv[-2] == "nest"
name = "nest" if nest_job else "egg"
source = root / (name + ".glb")
assert hashlib.sha256(source.read_bytes()).hexdigest() == (
    "551a13cfd106f3dd6f205b83786f50437cbcfb90c1cfe98d3396504225bb1f3d" if nest_job else
    "4dcf9e3f9fb91c52d715a71209ce916d4e252a9bd7bb83230dd12724f082be0e")
out = root / "candidates"
out.mkdir(exist_ok=True)
assert not any((out / (name + suffix)).exists() for suffix in ('.blend', '.glb'))
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(source), merge_vertices=True)
raw = bpy.context.object
scene = bpy.context.scene
raw.name = "Rodin_" + name
assert raw.type == "MESH" and len(raw.data.polygons) == 500000
for image in bpy.data.images:
    if not image.packed_file: image.pack()
low = raw.copy()
low.data = raw.data.copy()
scene.collection.objects.link(low)
low.name = "MossNest" if nest_job else "Shell"
bm = bmesh.new()
bm.from_mesh(low.data)
bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=.00005)
assert all(e.is_manifold for e in bm.edges)
bm.to_mesh(low.data)
bm.free()
low.data.update()


def select(obj):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
select(low)
dec = low.modifiers.new("Reduce", "DECIMATE")
dec.ratio = .08 if nest_job else .028
bpy.ops.object.modifier_apply(modifier=dec.name)
low.data.shade_smooth()


def smooth(a,b,x):
    t = min(1., max(0., (x-a)/(b-a)))
    return t*t*(3.-2.*t)


def repair(mesh):
    bm=bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.triangulate(bm,faces=bm.faces[:])
    bm.faces.ensure_lookup_table()
    for iteration in range(24):
        bm.normal_update()
        tree=BVHTree.FromBMesh(bm)
        conflicts=[(i,j) for i,j in tree.overlap(tree) if i<j and not set(bm.faces[i].verts).intersection(bm.faces[j].verts)]
        if not conflicts: break
        points={v for pair in conflicts for i in pair for v in bm.faces[i].verts}
        if iteration>4: points |= {e.other_vert(v) for v in points for e in v.link_edges}
        bmesh.ops.smooth_vert(bm,verts=list(points),factor=.54,use_axis_x=True,use_axis_y=True,use_axis_z=True)
    assert not conflicts
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()


def bake_nest():
    # Project onto a new atlas. Collapsing half a million faces directly
    # would interpolate across tens of thousands of original UV seams.
    mesh = low.data
    for layer in list(mesh.uv_layers): mesh.uv_layers.remove(layer)
    mesh.uv_layers.new(name="NestUV")
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(61), island_margin=.0025)
    bpy.ops.object.mode_set(mode="OBJECT")
    mat = bpy.data.materials.new("MossAndWillow")
    mat.use_nodes = True
    mesh.materials.clear()
    mesh.materials.append(mat)
    nodes = mat.node_tree.nodes
    surface = next(n for n in nodes if n.type=="BSDF_PRINCIPLED")
    surface.inputs["Roughness"].default_value=.85
    scene.render.engine = "CYCLES"
    scene.cycles.samples=1
    scene.render.bake.use_selected_to_active=True
    scene.render.bake.cage_extrusion=.012
    scene.render.bake.max_ray_distance=.038
    scene.render.bake.margin=6
    scene.render.bake.margin_type='EXTEND'
    raw.select_set(True)
    for channel, size, mode in [("NestColour",2048,"DIFFUSE"),("NestRelief",1024,"NORMAL")]:
        tex = nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.new(channel,size,size,alpha=False)
        if mode=="NORMAL": tex.image.colorspace_settings.name="Non-Color"
        nodes.active=tex
        print("Baking",channel,flush=True)
        bpy.ops.object.bake(type=mode,pass_filter={'COLOR'} if mode=="DIFFUSE" else set())
        tex.image.pack()
        if mode=="NORMAL":
            decode=nodes.new("ShaderNodeNormalMap")
            decode.inputs["Strength"].default_value=.66
            mat.node_tree.links.new(tex.outputs["Color"],decode.inputs["Color"])
            mat.node_tree.links.new(decode.outputs["Normal"],surface.inputs["Normal"])
        else:
            mat.node_tree.links.new(tex.outputs["Color"],surface.inputs["Base Color"])
    raw.select_set(False)
    # Raise the deep hollow to a shallow, moss-lined seat. Keep the underside.
    for v in mesh.vertices:
        x,y,z = v.co
        r = math.hypot(x,y)
        lift = 1.-smooth(.41,.545,r)
        floor = .111 + .04*(r/.45)**2
        height = (z+.4077)*(.75+.085*y)-.27
        if z < .225:
            inner = floor + (z+.3145)*(.11 if z>-.3145 else 3.9)
            height += lift * (inner-height) * (1.-smooth(.16,.225,z))
        v.co = x*1.14,y*.845,height
    mesh.update()
    repair(mesh)
    return [low]


def seam(x,y):
    angle = math.atan2(y,x)
    return .044*math.sin(11*angle+.48)+.014*math.sin(5*angle+.8)


def split(bm, height, bottom):
    bmesh.ops.bisect_plane(bm,geom=bm.verts[:]+bm.edges[:]+bm.faces[:],
        plane_co=(0,0,height),plane_no=(0,0,1),dist=.000001,
        clear_inner=bottom,clear_outer=not bottom)


def cut_egg():
    base=bmesh.new()
    base.from_mesh(low.data)
    # Remove the open rim at the pole, keeping the outer component.
    split(base,-.885,True)
    first=max(base.verts,key=lambda v:v.co.z)
    keep={first}
    todo=[first]
    while todo:
        current=todo.pop()
        for edge in current.link_edges:
            v=edge.other_vert(current)
            if v not in keep:
                keep.add(v)
                todo.append(v)
    print("outer",len(keep),len(base.verts),flush=True)
    bmesh.ops.delete(base,geom=[v for v in base.verts if v not in keep],context="VERTS")
    bmesh.ops.holes_fill(base,edges=[e for e in base.edges if e.is_boundary],sides=0)
    bmesh.ops.recalc_face_normals(base,faces=base.faces[:])
    assert all(e.is_manifold for e in base.edges)
    for v in base.verts:
        x,y,z = v.co
        v.co = x*.696,y*.696,(z+.885)*.627-.535
        v.co.z -= seam(v.co.x,v.co.y)
    base.to_mesh(low.data)
    base.free()
    low.hide_set(True)
    low.hide_render=True
    low.name="Continuous shell"
    parts=[]
    outside=bpy.data.materials.new("EggIvory")
    outside.diffuse_color=(1.,.844,.605,1.)
    inside=bpy.data.materials.new("EggLining")
    inside.diffuse_color=(.92,.687,.42,1.)
    for top in (True,False):
        mesh=bpy.data.meshes.new("ShellPart")
        bm=bmesh.new()
        bm.from_mesh(low.data)
        split(bm,0.,top)
        bmesh.ops.remove_doubles(bm,verts=[v for v in bm.verts if v.is_boundary],dist=.0006)
        for v in bm.verts: v.co.z+=seam(v.co.x,v.co.y)
        for f in bm.faces: f.smooth=True
        bm.to_mesh(mesh)
        bm.free()
        mesh.materials.append(outside)
        mesh.materials.append(inside)
        obj=bpy.data.objects.new("EggTop" if top else "EggBottom",mesh)
        scene.collection.objects.link(obj)
        select(obj)
        # One matched interior and rim per half, with a continuous exterior.
        wall=obj.modifiers.new("Ceramic wall","SOLIDIFY")
        wall.thickness=.0001
        count=len(mesh.vertices)
        wall.offset=-1.
        wall.material_offset=1
        wall.material_offset_rim=1
        bpy.ops.object.modifier_apply(modifier=wall.name)
        # A radial offset preserves the same profile at the two rims, even
        # on very narrow split faces where a normal offset can self-intersect.
        mesh=obj.data
        assert len(mesh.vertices)==2*count
        for i in range(count):
            mesh.vertices[i+count].co=mesh.vertices[i].co*.958
        for poly in mesh.polygons:
            if min(poly.vertices)<count<=max(poly.vertices): poly.use_smooth=False
        mesh.update()
        parts.append(obj)
    return parts


parts=bake_nest() if nest_job else cut_egg()
raw.hide_set(True)
raw.hide_render=True
bpy.ops.object.select_all(action="DESELECT")
for part in parts:
    part.data.name=part.name
    part.select_set(True)
    bm=bmesh.new()
    bm.from_mesh(part.data)
    print(part.name, len(part.data.loop_triangles),tuple(part.dimensions),sum(not e.is_manifold for e in bm.edges),"open edges",flush=True)
    assert all(e.is_manifold for e in bm.edges)
    bm.free()
bpy.context.view_layer.objects.active=parts[0]
assert set(bpy.context.selected_objects)==set(parts) and bpy.context.scene==scene
bpy.ops.wm.save_as_mainfile(filepath=str(out/(name+".blend")),compress=True)
bpy.ops.export_scene.gltf(filepath=str(out/(name+".glb")),export_format="GLB",use_selection=True,use_active_scene=True,export_animations=False,export_cameras=False,export_lights=False,export_yup=True)
