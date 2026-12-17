"""Cycles renders of PerceptBot D3 (hero, rear, x-ray, exploded). Blender native space: Z up, robot faces -Y."""
import math, sys, os
import bpy
from mathutils import Vector
sys.path.insert(0, os.path.dirname(__file__))
import blender_build as bb

OUT = "/home/claude/d3/out/renders"
os.makedirs(OUT, exist_ok=True)

def mm(x, y, z):  # CAD mm -> blender m (std)
    return Vector((-x * 0.001, -y * 0.001, z * 0.001))

def setup(samples=64, res=(1600, 1100)):
    s = bpy.context.scene
    s.render.engine = "CYCLES"
    s.cycles.device = "CPU"
    s.cycles.samples = samples
    s.cycles.use_denoising = True
    s.cycles.max_bounces = 6
    s.render.resolution_x, s.render.resolution_y = res
    s.render.film_transparent = False
    s.view_settings.view_transform = "AgX"
    s.view_settings.look = "AgX - Punchy"; s.view_settings.exposure = -0.55
    w = bpy.data.worlds.new("W"); s.world = w; w.use_nodes = True
    bg = w.node_tree.nodes["Background"]; bg.inputs[0].default_value = (0.82, 0.83, 0.85, 1); bg.inputs[1].default_value = 0.4
    # floor
    bpy.ops.mesh.primitive_plane_add(size=4, location=(0, 0, -0.0005))
    fl = bpy.context.object; fm = bpy.data.materials.new("Floor"); fm.use_nodes = True
    b = fm.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (0.78, 0.78, 0.77, 1); b.inputs["Roughness"].default_value = 0.55
    fl.data.materials.append(fm)
    def area(name, loc, power, size, color=(1, 1, 1)):
        L = bpy.data.lights.new(name, "AREA"); L.energy = power; L.size = size; L.color = color
        o = bpy.data.objects.new(name, L); s.collection.objects.link(o); o.location = loc
        d = Vector((0, 0, 0.06)) - Vector(loc); o.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    area("Key", (0.35, -0.45, 0.55), 34, 0.35, (1.0, 0.97, 0.93))
    area("Fill", (-0.5, -0.25, 0.25), 9, 0.5, (0.9, 0.95, 1.0))
    area("Rim", (-0.1, 0.5, 0.45), 26, 0.3)

def glassify(name, tint):
    m = bpy.data.materials[name]; b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Transmission Weight"].default_value = 1.0
    b.inputs["Base Color"].default_value = (*tint, 1); b.inputs["Roughness"].default_value = 0.04
    b.inputs["IOR"].default_value = 1.49

def emissive(name, color, strength):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*color, 1)
    b.inputs["Emission Color"].default_value = (*color, 1); b.inputs["Emission Strength"].default_value = strength
    return m

def add_eyes(head_parent):
    """Render-only OLED eyes (soft rounded squares) on the panel, behind the cover glass; parented to the head."""
    import model_dims as D
    mat = emissive("Eyes", (0.25, 0.78, 1.0), 8.0)
    for xs in (-12.5, 12.5):
        bpy.ops.mesh.primitive_plane_add(size=1)
        e = bpy.context.object
        e.scale = (0.0150, 0.0175, 1)
        e.rotation_euler = (math.radians(90), 0, 0)
        e.location = mm(xs, D.SF - 1.18, D.OZ0 + 18.5)
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
        bev = e.modifiers.new("b", "BEVEL"); bev.width = 0.0068; bev.segments = 12; bev.affect = "VERTICES"
        e.data.materials.append(mat)
        mw = e.matrix_world.copy(); e.parent = head_parent; e.matrix_world = mw

def camera(loc, target, lens=50, name="Cam", ortho=None):
    c = bpy.data.cameras.new(name); c.lens = lens
    if ortho: c.type = "ORTHO"; c.ortho_scale = ortho
    o = bpy.data.objects.new(name, c); bpy.context.scene.collection.objects.link(o)
    o.location = loc; o.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.camera = o
    c.dof.use_dof = False
    return o

def render(fname):
    bpy.context.scene.render.filepath = f"{OUT}/{fname}"
    bpy.ops.render.render(write_still=True)

def ghost(names):
    g = bpy.data.materials.new("Ghost"); g.use_nodes = True
    b = g.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (0.9, 0.92, 0.95, 1)
    b.inputs["Alpha"].default_value = 0.13; b.inputs["Roughness"].default_value = 0.3
    for n in names:
        o = bpy.data.objects[n]; o.data.materials.clear(); o.data.materials.append(g)

def build(tilt_deg=0.0, pan_deg=0.0):
    bb.MODE = "std"
    root, groups, objs = bb.build()
    setup()
    glassify("Visor_Smoke", (0.08, 0.09, 0.11))
    bpy.data.materials["LED_RGB"].node_tree.nodes["Principled BSDF"].inputs["Emission Strength"].default_value = 2.5
    bpy.data.materials["LED_White"].node_tree.nodes["Principled BSDF"].inputs["Emission Strength"].default_value = 2.0
    add_eyes(groups["Head"])
    groups["Head"].rotation_euler.x = math.radians(-tilt_deg)     # +tilt = look up (Blender X = robot left)
    groups["Neck_Pan"].rotation_euler.z = math.radians(pan_deg)   # +pan = turn to robot's left
    bpy.context.view_layer.update()
    return root, groups, objs

if __name__ == "__main__":
    which = sys.argv[1:] or ["hero", "rear", "xray", "exploded"]
    if "hero" in which:
        build(tilt_deg=8, pan_deg=14)
        camera((0.30, -0.36, 0.20), (0.0, -0.008, 0.062), lens=66)
        render("01_hero.png")
    if "rear" in which:
        build(tilt_deg=4)
        camera((-0.30, 0.34, 0.19), (0.0, 0.0, 0.06), lens=60)
        render("02_rear.png")
    if "xray" in which:
        root, groups, objs = build()
        ghost(["Hull_Top", "Hull_Bottom", "Screen_Shell", "Track_Cover_L", "Track_Cover_R", "Neck_Base", "Neck_Arm",
               "Sensor_Visor", "Face_Glass", "Accent_Strip_L", "Accent_Strip_R"])
        for n in ("Eyes",):
            pass
        camera((0.27, -0.30, 0.30), (0.0, 0.0, 0.06), lens=58)
        render("03_xray.png")
    if "exploded" in which:
        root, groups, objs = build()
        off = {  # CAD-frame offsets in mm
            "Hull_Top": (0, 0, 46), "Touch_Pad_Top": (0, 0, 46), "Neck_Base": (0, 0, 46), "Pan_Servo": (0, 0, 40),
            "Track_Cover_L": (-42, 0, 0), "Accent_Strip_L": (-42, 0, 0), "Touch_Pad_Side_L": (-42, 0, 0),
            "Track_Cover_R": (42, 0, 0), "Accent_Strip_R": (42, 0, 0), "Touch_Pad_Side_R": (42, 0, 0),
            "AI_HAT_Plus_2": (0, 0, 24), "HAT_Standoff_LF": (0, 0, 12), "HAT_Standoff_LB": (0, 0, 12),
            "HAT_Standoff_RF": (0, 0, 12), "HAT_Standoff_RB": (0, 0, 12),
            "Sensor_Visor": (0, 28, 0), "Front_Sensor_Board": (0, 15, 0), "ToF_VL53L5CX": (0, 15, 0),
            "Obstacle_IR_L": (0, 15, 0), "Obstacle_IR_R": (0, 15, 0), "Headlight_L": (0, 15, 0),
            "Headlight_R": (0, 15, 0), "RGB_LED_Bar": (0, 15, 0),
        }
        for n, (x, y, z) in off.items():
            objs[n].location += Vector((-x, -y, z)) * 0.001
        groups["Track_L"].location += mm(-24, 0, 0); groups["Track_R"].location += mm(24, 0, 0)
        groups["Neck_Pan"].location += mm(0, 0, 66)
        groups["Head"].location += mm(0, 0, 22)
        for n, (x, y, z) in {"Face_Glass": (0, 20, 0), "OLED_2in42_Panel": (0, 11, 0), "Privacy_Shutter": (0, 0, 10),
                             "Mute_Button": (0, 0, 10)}.items():
            objs[n].location += Vector((-x, -y, z)) * 0.001
        for o in bpy.data.objects:
            if o.name.startswith("Plane") and o.parent and o.parent.name == "Head_Tilt":
                o.location += Vector((0, -0.011, 0))
        camera((0.40, -0.50, 0.33), (0.0, 0.0, 0.098), lens=52)
        bpy.context.scene.render.resolution_y = 1300
        render("04_exploded.png")
