"""Inspect the two editable source files in an isolated Blender process."""
from pathlib import Path
import sys

import bmesh
import bpy
from mathutils.bvhtree import BVHTree


def inspect(path, parts, opening=False):
    bpy.ops.wm.open_mainfile(filepath=str(path),load_ui=False,use_scripts=False)
    assert {obj.name for obj in bpy.context.selected_objects}==set(parts)
    rims=[]
    for part in bpy.context.selected_objects:
        bm=bmesh.new()
        bm.from_mesh(part.data)
        bmesh.ops.triangulate(bm,faces=bm.faces[:])
        bm.faces.ensure_lookup_table()
        bvh=BVHTree.FromBMesh(bm)
        contacts=[(i,j) for i,j in bvh.overlap(bvh)
                  if i<j and not set(bm.faces[i].verts).intersection(bm.faces[j].verts)]
        rim=[v for v in bm.verts if v.is_boundary]
        print(part.name,len(bm.faces),"triangles, intersections",len(contacts),"rim",len(rim),flush=True)
        assert not contacts and bm.calc_volume(signed=True)>0
        assert all(e.is_manifold or (opening and e.is_boundary) for e in bm.edges)
        if opening:
            assert rim and all(abs(v.co.x)<.00001 for v in rim)
            rims.append(sorted((round(v.co.y,5),round(v.co.z,5)) for v in rim))
        bm.free()
    if opening:
        assert rims[0]==rims[1]


assert bpy.app.background and not bpy.data.filepath
if "--" in sys.argv:
    change=butterfly=Path(sys.argv[-1])
else:
    root=Path(__file__).resolve().parents[2]/"art/blender"
    change,butterfly=root/"change",root/"butterfly"
inspect(change/"chrysalis.blend",["LeftValve","RightValve"],True)
inspect(butterfly/"butterfly.blend",["Wing","Hand","Foot","Thorax"])
