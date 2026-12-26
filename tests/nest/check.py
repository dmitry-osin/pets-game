"""Verify the closed meshes and the recorded hatch03 poses in background Blender."""
import struct
import sys
from pathlib import Path

import bmesh
import bpy
import numpy as np
from mathutils.bvhtree import BVHTree


def check_source(path, names):
    bpy.ops.wm.open_mainfile(filepath=str(path), load_ui=False, use_scripts=False)
    assert {obj.name for obj in bpy.context.selected_objects} == names
    for obj in bpy.context.selected_objects:
        bm = bmesh.new()
        bm.from_mesh(obj.data)
        bmesh.ops.triangulate(bm, faces=bm.faces[:])
        bm.faces.ensure_lookup_table()
        assert all(edge.is_manifold for edge in bm.edges)
        assert bm.calc_volume(signed=True) > 0
        tree = BVHTree.FromBMesh(bm)
        hits = [(i, j) for i, j in tree.overlap(tree)
                if i < j and not set(bm.faces[i].verts).intersection(bm.faces[j].verts)]
        print(obj.name, len(bm.faces), "triangles, intersections", len(hits))
        assert not hits
        bm.free()


def read_mesh(stream):
    count, = struct.unpack("<I", stream.read(4))
    assert 0 < count <= 1500000 and count % 3 == 0
    points = np.fromfile(stream, dtype="<f4", count=count * 3).reshape(count, 3)
    assert np.isfinite(points).all()
    triangles = np.arange(count).reshape(-1, 3)
    return BVHTree.FromPolygons(points.tolist(), triangles.tolist(), all_triangles=True)


def check_opening(path):
    samples, conflicts = [], []
    with path.open("rb") as stream:
        while marker := stream.read(4):
            frame, = struct.unpack("<I", marker)
            samples.append(frame)
            top, bottom, baby = [read_mesh(stream) for _ in range(3)]
            for label, a, b in [("top", top, baby), ("bottom", bottom, baby), ("caps", top, bottom)]:
                hits = a.overlap(b)
                if hits:
                    conflicts.append((frame, label, len(hits)))
    print("Sampled frames", samples, "intersections", conflicts, flush=True)
    assert 0 < samples[0] <= 65 and samples[-1] >= 235
    assert samples[:191-samples[0]] == list(range(samples[0], 191))
    assert not conflicts


assert bpy.app.background and not bpy.data.filepath
sources = Path(__file__).resolve().parents[2] / "art/blender/nest"
check_source(sources / "egg.blend", {"EggTop", "EggBottom"})
check_source(sources / "nest.blend", {"MossNest"})
check_opening(Path(sys.argv[-1]) / "opening.bin")
