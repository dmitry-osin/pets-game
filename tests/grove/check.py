"""Check Grove geometry, including the left edge of the dew drop, in Blender 5.3."""
from pathlib import Path
import sys

import bmesh
import bpy
from mathutils.bvhtree import BVHTree


def check_drop(mesh):
    # The old cut at x=-0.165 flattened all four sections of the droplet.
    arc = [min(v.co.x for v in mesh.verts if abs(v.co.z-z) < .015)
           for z in (-.05, -.10, -.15, -.20)]
    print("Dew silhouette", arc)
    assert max(arc) < -.172 and max(arc[1:3]) < min(arc[0],arc[3])-.003


def inspect(obj):
    mesh = bmesh.new()
    mesh.from_mesh(obj.data)
    bmesh.ops.triangulate(mesh, faces=mesh.faces[:])
    mesh.faces.ensure_lookup_table()
    tree = BVHTree.FromBMesh(mesh)
    hits = [(i,j) for i,j in tree.overlap(tree)
            if i < j and not set(mesh.faces[i].verts).intersection(mesh.faces[j].verts)]
    print(obj.name, len(mesh.faces), "triangles, intersections", len(hits))
    assert not hits and all(edge.is_manifold for edge in mesh.edges)
    assert mesh.calc_volume(signed=True) > 0
    if obj.name == "DewLeaves":
        check_drop(mesh)
    mesh.free()


assert bpy.app.background and not bpy.data.filepath
root = Path(__file__).resolve().parents[2] / "art/blender/grove"
if "--" in sys.argv:
    root = Path(sys.argv[-1]).resolve()

expected = {"tree": {"Tree"}, "blossom": {"Bloom", "BloomTwig", "Bud"},
            "dew": {"DewLeaves"}, "star": {"Star", "Wood"}, "cradle": {"Cradle"}}
for name, names in expected.items():
    bpy.ops.wm.open_mainfile(filepath=str(root / (name+".blend")), load_ui=False, use_scripts=False)
    assert {obj.name for obj in bpy.context.selected_objects} == names
    for part in bpy.context.selected_objects:
        inspect(part)
