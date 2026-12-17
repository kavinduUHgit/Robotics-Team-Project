"""Independent check of the exported FBX (minimal binary FBX parser, no Blender):
axes/units, model transforms (pivots) and where the front/top/right parts end up."""
import struct, zlib, sys
import numpy as np

def parse(path):
    d = open(path, "rb").read()
    assert d[:20] == b"Kaydara FBX Binary  "
    ver = struct.unpack_from("<I", d, 23)[0]
    w = 8 if ver >= 7500 else 4
    fmt = "Q" if w == 8 else "I"

    def prop(o):
        t = chr(d[o]); o += 1
        if t == "Y": return struct.unpack_from("<h", d, o)[0], o + 2
        if t == "C": return bool(d[o]), o + 1
        if t == "I": return struct.unpack_from("<i", d, o)[0], o + 4
        if t == "F": return struct.unpack_from("<f", d, o)[0], o + 4
        if t == "D": return struct.unpack_from("<d", d, o)[0], o + 8
        if t == "L": return struct.unpack_from("<q", d, o)[0], o + 8
        if t in "SR":
            n = struct.unpack_from("<I", d, o)[0]; o += 4
            raw = d[o:o + n]; return (raw.decode("utf8", "replace") if t == "S" else raw), o + n
        if t in "fdlib":
            n, enc, cl = struct.unpack_from("<III", d, o); o += 12
            raw = d[o:o + cl]; o += cl
            if enc: raw = zlib.decompress(raw)
            dt = {"f": "<f4", "d": "<f8", "l": "<i8", "i": "<i4", "b": "u1"}[t]
            return np.frombuffer(raw, dt), o
        raise ValueError(t)

    def node(o):
        end, nprop, plen = struct.unpack_from("<" + fmt * 3, d, o); o += 3 * w
        if end == 0: return None, o
        nl = d[o]; o += 1
        name = d[o:o + nl].decode(); o += nl
        props = []
        for _ in range(nprop):
            v, o = prop(o); props.append(v)
        kids = []
        while o < end:
            k, o = node(o)
            if k is None: break
            kids.append(k)
        return dict(name=name, props=props, kids=kids), end

    o, top = 27, []
    while o < len(d) - 200:
        n, o = node(o)
        if n is None: break
        top.append(n)
    return ver, top

def kid(n, name): return [k for k in n["kids"] if k["name"] == name]

def p70(n):
    out = {}
    for pp in kid(n, "Properties70"):
        for p in pp["kids"]:
            out[p["props"][0]] = p["props"][4:]
    return out

if __name__ == "__main__":
    ver, top = parse(sys.argv[1])
    T = {n["name"]: n for n in top}
    gs = p70(T["GlobalSettings"])
    print("FBX version", ver)
    for k in ("UpAxis", "UpAxisSign", "FrontAxis", "FrontAxisSign", "CoordAxis", "CoordAxisSign", "UnitScaleFactor"):
        print(f"  {k} = {gs.get(k)}")
    obj = T["Objects"]
    models = {}
    for m in kid(obj, "Model"):
        nm = m["props"][1].split("\x00")[0]
        pr = p70(m)
        models[m["props"][0]] = dict(name=nm, T=pr.get("Lcl Translation", [0, 0, 0]),
                                     R=pr.get("Lcl Rotation", [0, 0, 0]), S=pr.get("Lcl Scaling", [1, 1, 1]))
    geos = {}
    for g in kid(obj, "Geometry"):
        v = kid(g, "Vertices")
        if v: geos[g["props"][0]] = v[0]["props"][0].reshape(-1, 3)
    # connections: child -> parent
    par, geo_of = {}, {}
    for c in kid(T["Connections"], "C"):
        if c["props"][0] == "OO":
            ch, pa = c["props"][1], c["props"][2]
            if ch in geos: geo_of[pa] = ch
            elif ch in models: par[ch] = pa
    def world(mid):
        t = np.zeros(3)
        while mid in models:
            m = models[mid]
            assert np.allclose(m["R"], 0, atol=1e-3), (m["name"], m["R"])
            t += np.array(m["T"]) * np.array(m["S"])
            mid = par.get(mid)
        return t
    rots = [m["name"] for m in models.values() if not np.allclose(m["R"], 0, atol=1e-3)]
    print("models:", len(models), "| models with non-zero rotation:", rots or "none")
    scale = models[[k for k, m in models.items() if m["name"] == "PerceptBot_D3"][0]]["S"]
    print("root scale:", scale)
    def report(name):
        mid = [k for k, m in models.items() if m["name"] == name][0]
        v = geos[geo_of[mid]] + world(mid)
        # Unity converts FBX (RH) to LH by negating X
        u = v * np.array([-1, 1, 1])
        lo, hi = u.min(0), u.max(0)
        print(f"  {name:22s} local pos {np.round(np.array(models[mid]['T']),4)}  Unity-bounds x[{lo[0]:+.4f},{hi[0]:+.4f}] y[{lo[1]:+.4f},{hi[1]:+.4f}] z[{lo[2]:+.4f},{hi[2]:+.4f}]")
    for n in ("Sensor_Visor", "Face_Glass", "Track_Cover_R", "Track_Cover_L", "Speaker_28mm", "Sprocket_R_Front", "Screen_Shell", "Hull_Bottom"):
        report(n)
    for n in ("Sprocket_R_Front", "Neck_Pan", "Head_Tilt"):
        mid = [k for k, m in models.items() if m["name"] == n][0]
        print(f"  pivot {n}: Unity world {np.round(world(mid) * np.array([-1, 1, 1]), 4)}")
