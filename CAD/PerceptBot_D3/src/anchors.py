"""Project CAD anchor points into the hero/rear render cameras (pixel coords) for callouts.
Anchors on the neck/screen follow the same pan/tilt pose as the render."""
import json, sys, os
import bpy
from mathutils import Vector
from bpy_extras.object_utils import world_to_camera_view
sys.path.insert(0, os.path.dirname(__file__))
import render as R
import model_dims as D

GP = json.load(open("/home/claude/d3/out/mesh/index.json"))["group_pivot"]
TOP = D.SZ1 + 0.5
HERO = {
    "oled": ("Head", (0, D.SF - 1.2, D.OZ0 + 18.5)), "camera": ("Head", (0, D.SF, D.CZ)),
    "shutter": ("Head", (-6, D.SB + 5, TOP)), "mic": ("Head", (-22, D.SB + 4.75, D.SZ1)), "mute": ("Head", (10, D.SB + 5, TOP)),
    "neck": ("Neck_Pan", (-17, D.PY, D.PZ + 1)), "vents": ("Body", (0, -24, D.Z1)), "touch_top": ("Body", (0, -3, D.Z1)),
    "tof": ("Body", (0, D.HL, 32)), "ledbar": ("Body", (8, D.HL, 39)), "headlight": ("Body", (-11, D.HL, 32)),
    "obstacle": ("Body", (-19, D.HL, 32)), "cliff": ("Body", (-20, D.HL - 1, 6)), "track": ("Body", (-57.5, 36, 16)),
    "side_touch": ("Body", (-61.2, 10, 28)), "pogo": ("Body", (-8, D.HL - 1, 5)),
}
REAR = {"speaker": ("Body", (-6, -D.HL, 30)), "usb": ("Body", (16.5, -D.HL, 30)), "mute": ("Head", (10, D.SB + 5, TOP)),
        "mic": ("Head", (22, D.SB + 4.75, D.SZ1)), "arm": ("Neck_Pan", (12.2, D.PY + 5, D.PZ + 12)),
        "turret": ("Neck_Pan", (17, D.PY, D.PZ + 1))}

def world(groups, g, p):
    if g in ("Head", "Neck_Pan"):
        return groups[g].matrix_world @ (R.mm(*p) - R.mm(*GP[g]))
    return R.mm(*p)

def proj(cam, groups, pts):
    bpy.context.view_layer.update()
    s = bpy.context.scene; W, H = s.render.resolution_x, s.render.resolution_y
    out = {}
    for k, (g, p) in pts.items():
        co = world_to_camera_view(s, cam, world(groups, g, p))
        out[k] = (co.x * W, (1 - co.y) * H)
    return out

res = {}
_, groups, _ = R.build(tilt_deg=8, pan_deg=14); cam = R.camera((0.30, -0.36, 0.20), (0.0, -0.008, 0.062), lens=66)
res["hero"] = proj(cam, groups, HERO)
_, groups, _ = R.build(tilt_deg=4); cam = R.camera((-0.30, 0.34, 0.19), (0.0, 0.0, 0.06), lens=60)
res["rear"] = proj(cam, groups, REAR)
json.dump(res, open("/home/claude/d3/out/renders/anchors.json", "w"), indent=1)
print({k: [round(c) for c in v] for k, v in res["hero"].items()})
