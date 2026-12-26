"""Adapt the two approved Rodin GLBs in Blender 5.3, retaining the packed originals."""
from pathlib import Path
import hashlib
import math
import sys

import bmesh
import bpy
from mathutils.bvhtree import BVHTree


hashes = {
    "butterfly": "d467bf5c68d582223f1a300167d152e593cc21576cf0dbab6febf24c1b7ac385",
    "chrysalis": "1585d64b199fa78b67f919bfa6147ec331be57eec1e0a2e3445b54d3037939fa",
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


def slice_mesh(label,planes,ratio=1.,hull=False,cap=True):
    mesh=low.data.copy()
    bm=bmesh.new()
    bm.from_mesh(mesh)
    for co,normal in planes:
        bmesh.ops.bisect_plane(bm,geom=bm.verts[:]+bm.edges[:]+bm.faces[:],
            plane_co=co,plane_no=normal,dist=.000001,clear_inner=True)
    if cap:
        bmesh.ops.remove_doubles(bm,verts=bm.verts[:],dist=.00025)
    else:
        for v in bm.verts:
            if v.is_boundary:
                assert abs(v.co.x)<.001
                v.co.x=0
        bmesh.ops.remove_doubles(bm,verts=[v for v in bm.verts if v.is_boundary],dist=.00025)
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
    if cap: bmesh.ops.holes_fill(bm,edges=[e for e in bm.edges if e.is_boundary],sides=0)
    bmesh.ops.triangulate(bm,faces=bm.faces[:])
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:])
    if hull:
        points=[v.co.copy() for v in bm.verts]
        bm.clear()
        for p in points: bm.verts.new(p)
        bmesh.ops.convex_hull(bm,input=bm.verts[:])
        bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context="VERTS")
        bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:])
    bm.to_mesh(mesh)
    bm.free()
    obj=bpy.data.objects.new(label,mesh)
    scene.collection.objects.link(obj)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active=obj
    if label in ("Wing","Thorax"):
        # Resample the cut plane and soften the fused shoulder.
        obj.data.remesh_voxel_size=.009 if label=="Wing" else .012
        bpy.ops.object.voxel_remesh()
        soft=obj.modifiers.new("Soften","SMOOTH")
        soft.iterations=5
        bpy.ops.object.modifier_apply(modifier=soft.name)
        ratio=min(1., (8500 if label=="Wing" else 2300)/len(obj.data.loop_triangles))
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


def butterfly():
    # Keep one scalloped wing pair clear of the fused arm and mirror it at runtime.
    wing=slice_mesh("Wing", [((.265,0,0),(1,0,0)),((0,.069,0),(0,1,0))])
    def fan(x,y,z):
        root=smooth(.265,.485,x)
        return ((x-.265)*(2.36+.14*smooth(.0,.32,-z)),(y-.121)*.96+.054*root,
                (z+.065)*(1.36 if z>-.065 else 1.23)*(.15+.85*root))
    reshape(wing,fan)
    body=slice_mesh("Thorax", [((0,0,.165),(0,0,-1)),((0,0,-.55),(0,0,1)),
        ((0,.119,0),(0,-1,0)),((.229,0,0),(-1,0,0)),((-.229,0,0),(1,0,0))],.62)
    reshape(body,lambda x,y,z:(x*.81,(y+.06)*.88+.106,z*.93-.344))
    arm=slice_mesh("Hand", [((.255,0,0),(1,0,0)),((0,.055,0),(0,-1,0)),
        ((0,0,-.345),(0,0,1)),((0,0,.13),(0,0,-1))],.5,hull=True)
    reshape(arm,lambda x,y,z:((x-.27)*.62,(y+.025)*.96,(z-.059)*.58))
    foot=slice_mesh("Foot", [((.055,0,0),(1,0,0)),((0,0,-.675),(0,0,-1))],.52,hull=True)
    reshape(foot,lambda x,y,z:((x-.18)*.75,y*.77,(z+.68)*1.1))
    return [wing,body,arm,foot]


def chrysalis():
    # The unsealed cut is the opening. Matched seam vertices on the two halves.
    def pearl(x,y,z):
        bulge=1+.24*smooth(-.35,.39,z)*(1-smooth(.40,.81,z))
        neck=smooth(.41,.94,z)
        return (x*1.86*bulge,y*1.91*bulge+.68*neck,(z-.94)*1.31-.23*neck)
    reshape(low,pearl)
    pieces=[]
    for side,label in [(-1,"LeftValve"),(1,"RightValve")]:
        obj=slice_mesh(label,[((0,0,0),(side,0,0))],cap=False)
        obj.data.shade_smooth()
        pieces.append(obj)
    return pieces


assert bpy.app.background and not bpy.data.filepath
assert sys.argv[-3]=="--"
root=Path(sys.argv[-1]).resolve()
name=sys.argv[-2]
source=root/(name+".glb")
assert hashlib.sha256(source.read_bytes()).hexdigest()==hashes[name]
out=root/"candidates"
out.mkdir(exist_ok=True)
assert not any((out/(name+suffix)).exists() for suffix in (".glb",".blend"))
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(source),merge_vertices=True)
raw=bpy.context.object
scene=bpy.context.scene
raw.name="Rodin_"+name
assert raw.type=="MESH" and len(raw.data.polygons)==500000
for image in bpy.data.images:
    if not image.packed_file: image.pack()
low=raw.copy()
low.data=raw.data.copy()
scene.collection.objects.link(low)
low.name="Reduced"
bm=bmesh.new()
bm.from_mesh(low.data)
bmesh.ops.remove_doubles(bm,verts=bm.verts[:],dist=.00005)
print("RAW",sum(not e.is_manifold for e in bm.edges))
bm.to_mesh(low.data)
bm.free()
low.data.materials.clear()
for layer in list(low.data.uv_layers): low.data.uv_layers.remove(layer)
bpy.ops.object.select_all(action="DESELECT")
low.select_set(True)
bpy.context.view_layer.objects.active=low
dec=low.modifiers.new("Reduce","DECIMATE")
dec.ratio=.064 if name=="butterfly" else .032
bpy.ops.object.modifier_apply(modifier=dec.name)
repair(low.data)
parts=butterfly() if name=="butterfly" else chrysalis()
for ob in [low,raw]:
    ob.hide_set(True)
    ob.hide_render=True
bpy.ops.object.select_all(action="DESELECT")
for ob in parts:
    ob.select_set(True)
    ob.data.name=ob.name
    bm=bmesh.new()
    bm.from_mesh(ob.data)
    print("PART",ob.name,len(ob.data.loop_triangles),tuple(round(i,3) for i in ob.dimensions),
          sum(not e.is_manifold for e in bm.edges),round(bm.calc_volume(signed=True),5),flush=True)
    assert all(e.is_manifold or (name=="chrysalis" and e.is_boundary and all(abs(v.co.x)<.00001 for v in e.verts)) for e in bm.edges)
    bm.free()
bpy.context.view_layer.objects.active=parts[0]
assert set(bpy.context.selected_objects)==set(parts) and bpy.context.scene==scene
bpy.ops.wm.save_as_mainfile(filepath=str(out/(name+'.blend')),compress=True)
bpy.ops.export_scene.gltf(filepath=str(out/(name+'.glb')),export_format='GLB',use_selection=True,
    use_active_scene=True,export_animations=False,export_cameras=False,export_lights=False,export_yup=True)
