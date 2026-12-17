"""Write STEP assembly (Fusion 360), per-part STL (printing) and tessellated meshes (for Blender/Unity)."""
import os, json, struct
import numpy as np
import cadquery as cq
from model import PARTS, C, GROUP_PIVOT

OUT = "/home/claude/d3/out"
os.makedirs(f"{OUT}/STL_print", exist_ok=True)
os.makedirs(f"{OUT}/mesh", exist_ok=True)

GROUP_ORDER = ["Body", "Electronics", "Track_L", "Track_R", "Neck_Pan", "Head"]

# ---------------- STEP assembly (names + colours preserved; Fusion imports as components)
root = cq.Assembly(name="PerceptBot_D3")
subs = {g: cq.Assembly(name=g) for g in GROUP_ORDER}
for p in PARTS:
    r, g, b = C[p["color"]]
    subs[p["group"]].add(p["shape"], name=p["name"], color=cq.Color(r, g, b, 1.0))
from model import GROUP_PARENT
for g in GROUP_ORDER:                      # nested: Neck_Pan contains Head (pan carries tilt)
    if g not in GROUP_PARENT:
        (root if g != "Head" else None)
for g in ["Head"]:
    subs[GROUP_PARENT[g]].add(subs[g], name=g)
for g in GROUP_ORDER:
    if g not in GROUP_PARENT:
        root.add(subs[g], name=g)
root.save(f"{OUT}/PerceptBot_D3.step", "STEP")
print("STEP written", os.path.getsize(f"{OUT}/PerceptBot_D3.step") // 1024, "KB")

# ---------------- printable parts as STL (mm, print-ready orientation left to slicer)
for p in PARTS:
    if p["printable"]:
        cq.exporters.export(p["shape"], f"{OUT}/STL_print/{p['name']}.stl", tolerance=0.02, angularTolerance=0.1)

# ---------------- meshes for Blender
index = []
for p in PARTS:
    vs, tris = p["shape"].tessellate(0.04, 0.2)
    v = np.array([[q.x, q.y, q.z] for q in vs], dtype=np.float32)
    f = np.array(tris, dtype=np.int32)
    np.savez_compressed(f"{OUT}/mesh/{p['name']}.npz", v=v, f=f)
    index.append(dict(name=p["name"], group=p["group"], color=p["color"], rgb=C[p["color"]],
                      pivot=p["pivot"], printable=p["printable"], note=p["note"], tris=len(f)))
json.dump(dict(parts=index, group_pivot=GROUP_PIVOT), open(f"{OUT}/mesh/index.json", "w"), indent=1)
print("meshes:", len(index), "total tris:", sum(i["tris"] for i in index))
