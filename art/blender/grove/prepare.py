"""Build the five grove assets from the approved Rodin GLBs in background Blender."""
import hashlib
import math
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree


hashes={
    "blossom": "1462B1F732444D94046E50018F6B391D792C2E2A96A030170906EBB2100E03B0",
    "cradle": "C2035E914F532C6A59F2E5B6CE434037D82F5FE3CE87DD80547C9D136BD0F3FC",
    "dew": "88E95DF19C29C32C0A0C7D7FB7BFD4FB91D21C4815A01231F10C122A7ECB2667",
    "star": "F1BA45333150019006F617ACE72468AC28C36582C9088135C7C1BD2882706D98",
    "tree": "520633C4C4678A2A8ABDFFB105D4760EDC82BE06A7E35D25F1475C27385BA6D6"
}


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
    assert not conflicts, f"Residual intersections: {len(conflicts)}"
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()


def bake():
    # Project onto a new atlas. Collapsing half a million faces directly
    # would interpolate across tens of thousands of original UV seams.
    mesh = low.data
    for layer in list(mesh.uv_layers): mesh.uv_layers.remove(layer)
    mesh.uv_layers.new(name="GroveUV")
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(61), island_margin=.0025)
    bpy.ops.object.mode_set(mode="OBJECT")
    mat = bpy.data.materials.new(name.title()+"Paint")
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
    width = 2048 if name == 'tree' else 1024 if name in ('blossom','cradle') else 512
    for channel, size, mode in [(name.title()+"Colour",width,"DIFFUSE"),(name.title()+"Relief",max(512,width//2),"NORMAL")]:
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
    repair(mesh)
    print("Baked",name,len(mesh.polygons),flush=True)


def slice_mesh(label,planes,ratio=1.):
    mesh=low.data.copy()
    bm=bmesh.new()
    bm.from_mesh(mesh)
    for co,normal in planes:
        bmesh.ops.bisect_plane(bm,geom=bm.verts[:]+bm.edges[:]+bm.faces[:],
            plane_co=co,plane_no=normal,dist=.000001,clear_inner=True)
    bmesh.ops.remove_doubles(bm,verts=bm.verts[:],dist=.00025)
    # Discard fragments of neighbouring details.
    unseen=set(bm.verts)
    pieces=[]
    while unseen:
        stack=[unseen.pop()]
        group=set(stack)
        while stack:
            for edge in stack.pop().link_edges:
                for v in edge.verts:
                    if v in unseen:
                        unseen.remove(v)
                        group.add(v)
                        stack.append(v)
        pieces.append(group)
    kept=max(pieces,key=len)
    bmesh.ops.delete(bm,geom=[v for v in bm.verts if v not in kept],context="VERTS")
    bmesh.ops.holes_fill(bm,edges=[e for e in bm.edges if e.is_boundary],sides=0)
    bmesh.ops.triangulate(bm,faces=bm.faces[:])
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:])
    if label in ("Petal","Pollen"):
        points=[v.co.copy() for v in bm.verts]
        bm.clear()
        for p in points: bm.verts.new(p)
        hull=bmesh.ops.convex_hull(bm,input=bm.verts[:])
        bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context="VERTS")
        bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:])
    bm.to_mesh(mesh)
    bm.free()
    obj=bpy.data.objects.new(label,mesh)
    scene.collection.objects.link(obj)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active=obj
    if ratio<1:
        mod=obj.modifiers.new("Reduce","DECIMATE")
        mod.ratio=ratio
        bpy.ops.object.modifier_apply(modifier=mod.name)
    return obj


def reshape(o,fn):
    for v in o.data.vertices:
        v.co=fn(*v.co)
    o.data.update()
    repair(o.data)
    o.data.shade_smooth()
    return o


def tree(x,y,z):
    canopy=smooth(-.32,.08,z)
    feet=1.-smooth(-.9,-.6,z)
    # Keep the front pair of roots either side of the nest.
    splay=math.tanh(7*x)*max(0.,-y)*feet*.86
    return (x*(2.14+canopy*1.35)+splay, y*(1.12+.27*canopy)+.10, (z+.93)*2.46+.33*canopy)


def leaf(x,y,z):
    # Compress the raised central patch below the contact surface.
    return (1.29*(x-.05),z*1.45,-.040+.040*math.tanh((.05-y)*34.))


def blossom():
    # Reuse the lower left petal five times around the original pollen centre.
    petal=slice_mesh("Petal",[((0,-.113,0),(0,-1,0)),((-.032,0,0),(-1,0,0)),((0,0,.417),(0,0,-1))],.64)
    center=slice_mesh("Pollen",[((0,0,.415),(0,0,1)),((0,0,.63),(0,0,-1)),
        ((-.10,0,0),(1,0,0)),((.10,0,0),(-1,0,0)),((0,-.05,0),(0,-1,0))],.48)
    # Soften the cut borders of the pollen and the outer lobe.
    for obj in [center,petal]:
        bm=bmesh.new()
        bm.from_mesh(obj.data)
        bmesh.ops.subdivide_edges(bm,edges=bm.edges[:],cuts=1,use_grid_fill=True)
        for i in range(3):
            bmesh.ops.smooth_vert(bm,verts=bm.verts[:],factor=.57,use_axis_x=True,use_axis_y=True,use_axis_z=True)
        bm.to_mesh(obj.data)
        bm.free()
    def pollen(x,y,z):
        direction=Vector((x,y+.096,z-.522))
        point=direction.lerp(direction.normalized()*.118,.83)
        return point.x*1.14,point.y*.86-.108,point.z*1.14
    reshape(center,pollen)
    def face(x,y,z):
        dx,dz=x,z-.525
        return (-.84*(dx-dz)*.707,(y+.124)*1.58,-.775*(dx+dz)-.034)
    reshape(petal,face)
    petals=[petal]
    for i in range(1,5):
        ob=petal.copy()
        scene.collection.objects.link(ob)
        ob.rotation_euler.y=math.tau*i/5
        petals.append(ob)
    bpy.ops.object.select_all(action="DESELECT")
    for ob in petals+[center]: ob.select_set(True)
    bpy.context.view_layer.objects.active=center
    bpy.ops.object.join()
    center.name="Bloom"
    center.data.materials.clear()
    pink=bpy.data.materials.new("PetalPink")
    pink.diffuse_color=(1.,.24,.39,1)
    center.data.materials.append(pink)
    bud=slice_mesh("Bud",[((-.26,0,0),(-1,0,0)),((0,0,-.04),(0,0,1)),((0,0,.195),(0,0,-1))],.5)
    reshape(bud,lambda x,y,z:((x+.355)*1.3,y-.055,(z-.063)*1.6))
    stem=slice_mesh("BloomTwig",[((0,0,.128),(0,0,-1))],.75)
    reshape(stem,lambda x,y,z:(x*.92,y+.06,(z-.128)*.72-.11))
    return [center,stem,bud]


def star():
    stick=slice_mesh("Wood",[((0,0,-.78),(0,0,-1))],.50)
    # A reusable length of the twig, with ends on the local Y axis in Godot.
    bm=bmesh.new()
    bm.from_mesh(stick.data)
    bmesh.ops.subdivide_edges(bm,edges=bm.edges[:],cuts=1,use_grid_fill=True)
    for i in range(3):
        bmesh.ops.smooth_vert(bm,verts=bm.verts[:],factor=.5,use_axis_x=True,use_axis_y=True,use_axis_z=True)
    bm.to_mesh(stick.data)
    bm.free()
    reshape(stick,lambda x,y,z:(x+.017,y,(z+.865)*5.88))
    reshape(low,lambda x,y,z:(x,y+.035,(z-.49)*(.65+.35*smooth(-.21,.13,z))))
    return [low,stick]


def dew():
    # Cut the woody fork on the diagonal, above the widest arc of the drop.
    right=slice_mesh("DewSprig",[((-.30,0,0),(1,0,-.39))],.87)
    other=slice_mesh("SecondLeaf",[((.079,0,0),(1,0,0))],.7)
    reshape(right,lambda x,y,z:((x+.09)*.75,y*.79,(z+.34)*.78))
    reshape(other,lambda x,y,z:(-.69*(x-.06),.07-y*.69,(z+.36)*.68))
    bpy.ops.object.select_all(action="DESELECT")
    right.select_set(True)
    bpy.context.view_layer.objects.active=right
    collar=right.modifiers.new("Leaf collar","BOOLEAN")
    collar.operation="UNION"
    collar.solver="EXACT"
    collar.object=other
    bpy.ops.object.modifier_apply(modifier=collar.name)
    other.hide_set(True)
    other.hide_render=True
    repair(right.data)
    right.data.shade_smooth()
    right.name="DewLeaves"
    return [right]


def prepare(name):
    if name=="tree": return [reshape(low,tree)]
    if name=="cradle": return [reshape(low,leaf)]
    if name=="star": return star()
    if name=="blossom": return blossom()
    return dew()


assert bpy.app.background and not bpy.data.filepath
assert sys.argv[-3] == '--' and sys.argv[-2] in hashes
root=Path(sys.argv[-1]).resolve()
name=sys.argv[-2]
out=root/'candidates'
out.mkdir(exist_ok=True)
assert not any((out/(name+suffix)).exists() for suffix in ('.glb','.blend'))

source = root / (name + ".glb")
assert hashlib.sha256(source.read_bytes()).hexdigest().upper() == hashes[name]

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
low.name = name.title()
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
dec.ratio = dict(tree=.128,blossom=.023,dew=.022,star=.013,cradle=.014)[name]
bpy.ops.object.modifier_apply(modifier=dec.name)
low.data.shade_smooth()

bake()
raw.hide_set(True)
raw.hide_render=True
select(low)
parts=prepare(name)
if low not in parts:
    low.hide_set(True)
    low.hide_render=True
bpy.ops.object.select_all(action="DESELECT")
for ob in parts:
    ob.select_set(True)
    ob.data.name=ob.name
    bm=bmesh.new()
    bm.from_mesh(ob.data)
    assert all(e.is_manifold for e in bm.edges) and bm.calc_volume(signed=True)>0
    print("PART",ob.name,len(ob.data.loop_triangles),tuple(round(i,3) for i in ob.dimensions),
        sum(not e.is_manifold for e in bm.edges),round(bm.calc_volume(signed=True),5),flush=True)
    bm.free()
bpy.context.view_layer.objects.active=parts[0]
assert set(bpy.context.selected_objects)==set(parts) and bpy.context.scene==scene
bpy.ops.wm.save_as_mainfile(filepath=str(out/(name+'.blend')),compress=True)
bpy.ops.export_scene.gltf(filepath=str(out/(name+'.glb')),export_format='GLB',use_selection=True,
    use_active_scene=True,export_animations=False,export_cameras=False,export_lights=False,export_yup=True)
