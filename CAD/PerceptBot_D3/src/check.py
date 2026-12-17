"""Interference check, head-tilt sweep, mass and centre of gravity."""
import itertools, math, json
import cadquery as cq
from model import PARTS, P, GROUP_PIVOT

DENS = {"printed": 1.24e-3}   # g/mm^3 PLA/PETG (solid walls)

def bb(s):
    b = s.BoundingBox(); return (b.xmin, b.xmax, b.ymin, b.ymax, b.zmin, b.zmax)

def overlap(a, b, tol=0.05):
    return all(a[2*i] < b[2*i+1] - tol and b[2*i] < a[2*i+1] - tol for i in range(3))

ALLOW = {  # intended contacts (shaft in bore, standoff in hole, pads on shells etc.)
}

def clashes(parts, min_vol=0.5):
    out = []
    boxes = [bb(p["shape"]) for p in parts]
    for i, j in itertools.combinations(range(len(parts)), 2):
        if not overlap(boxes[i], boxes[j]):
            continue
        try:
            v = parts[i]["shape"].intersect(parts[j]["shape"]).Volume()
        except Exception as e:
            v = -1
        if v > min_vol or v < 0:
            out.append((parts[i]["name"], parts[j]["name"], round(v, 2)))
    return out

if __name__ == "__main__":
    res = clashes(PARTS)
    print("CLASHES (static):", len(res))
    for r in res: print("  ", r)

    # pan / tilt sweep: moving parts vs fixed parts, and screen vs neck
    from model import GROUP_PIVOT as GPV
    head = [p for p in PARTS if p["group"] == "Head"]
    neckp = [p for p in PARTS if p["group"] == "Neck_Pan"]
    fixed = [p for p in PARTS if p["group"] not in ("Head", "Neck_Pan") and bb(p["shape"])[5] > 50]
    pp, hp = cq.Vector(*GPV["Neck_Pan"]), cq.Vector(*GPV["Head"])
    names_mov = {p["name"] for p in head + neckp}
    bad = []
    for tilt in (-20, 0, 30):
        th = [dict(p, shape=p["shape"].rotate(hp, hp + cq.Vector(1, 0, 0), tilt)) for p in head]
        hits = [x for x in clashes(th + neckp) if (x[0] in {h["name"] for h in head}) != (x[1] in {h["name"] for h in head})]
        if hits: bad.append(("tilt-vs-neck", tilt, hits))
        for pan in (-90, -45, 0, 45, 90):
            mov = [dict(p, shape=p["shape"].rotate(pp, pp + cq.Vector(0, 0, 1), pan)) for p in th + neckp]
            hits = [x for x in clashes(mov + fixed) if (x[0] in names_mov) != (x[1] in names_mov)]
            if hits: bad.append((tilt, pan, hits))
    print("PAN/TILT SWEEP (tilt -20/0/+30 x pan -90..90):", "all clear" if not bad else bad)

    # mass + CG
    tot, mom = 0.0, cq.Vector(0, 0, 0)
    rows = []
    for p in PARTS:
        s = p["shape"]
        m = p["mass_g"]
        if m is None:
            m = s.Volume() * (DENS["printed"] if p["printable"] or p["color"] in ("Visor_Smoke",) else 1.0e-3)
            if p["color"] == "Copper": m = s.Volume() * 8.9e-3
        c = cq.Shape.centerOfMass(s)
        tot += m; mom += c * m
        rows.append((p["name"], round(m, 1)))
    cg = mom / tot
    print(f"TOTAL MASS {tot:.0f} g, CG = ({cg.x:.1f}, {cg.y:.1f}, {cg.z:.1f}) mm")
    for r in sorted(rows, key=lambda r: -r[1])[:12]: print("  ", r)
    json.dump(dict(mass_g=tot, cg=[cg.x, cg.y, cg.z], parts=rows), open("../out/mass.json", "w"), indent=1)
