"""Check animated wing, face and chrysalis contacts in a Godot pose trace."""
from collections import Counter
from pathlib import Path
import struct
import sys

import bpy
import numpy as np
from mathutils.bvhtree import BVHTree


def mesh(stream):
    n, = struct.unpack("<I",stream.read(4))
    if n==0:
        return None
    assert n<2000000 and n%3==0
    points=np.fromfile(stream,dtype="<f4",count=n*3).reshape(n,3)
    assert np.isfinite(points).all()
    triangles=np.arange(n).reshape(-1,3)
    return BVHTree.FromPolygons(points.tolist(),triangles.tolist(),all_triangles=True)


def check_trace(folder):
    samples=Counter()
    closed=0
    clashes=[]
    with (folder/"wings.bin").open("rb") as stream:
        while marker:=stream.read(8):
            phase,t=struct.unpack("<If",marker)
            samples[phase]+=1
            face,left,right,chest,body,shell=[mesh(stream) for i in range(6)]
            assert face and body
            # ChangeStage adds the ten-second offset in single precision before SmoothStep.
            growing = phase>=8 or phase==7 and np.float32(10+t)>13
            assert all(bool(m)==growing for m in (chest,left,right)), ("growth",phase,t)
            if growing:
                assert left.overlap(chest) and right.overlap(chest), ("detached wing",phase,t)
            if phase in (6,7,8) or phase==9 and t<1:
                assert shell
                closed+=1
            for pair,a,b in [("left-face",left,face),("right-face",right,face),
                              ("shell-face",shell,face),("shell-chest",shell,chest),
                              ("shell-left",shell,left),("shell-right",shell,right),("shell-body",shell,body)]:
                if a and b and (hits:=a.overlap(b)):
                    clashes.append((phase,round(t,3),pair,len(hits)))
    print("Phases",dict(samples),"closed",closed,"collisions",len(clashes),flush=True)
    for pair in sorted({c[2] for c in clashes}):
        rows=[c for c in clashes if c[2]==pair]
        print(pair, len(rows),rows[:3],rows[-2:],flush=True)
    assert set(samples)==set(range(6,13)) and closed>=30 and samples[11]>=30
    assert not clashes


assert bpy.app.background and not bpy.data.filepath
check_trace(Path(sys.argv[-1]))
