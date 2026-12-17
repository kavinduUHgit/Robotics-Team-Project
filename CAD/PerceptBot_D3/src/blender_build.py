"""Build the Unity-ready scene in Blender (bpy) from the tessellated CAD meshes, export FBX/GLB/OBJ, render views.

Conversion CAD (X right, Y front, Z up, mm) -> Blender (-x, -y, z) * 0.001, so the robot faces Blender -Y.
FBX export with forward=-Z, up=Y and baked transforms then gives Unity: +Z forward, +Y up, +X right, metres.
"""
import json, math, os, sys
import numpy as np
import bpy, bmesh
from mathutils import Vector, Matrix

OUT = "/home/claude/d3/out"
MESH = f"{OUT}/mesh"
idx = json.load(open(f"{MESH}/index.json"))

MODE = "fbx"

def cad2bl(p):
    if MODE == "std":   # native Blender: Z up, robot faces -Y (used for GLB/OBJ/.blend/renders)
        return Vector((-p[0] * 0.001, -p[1] * 0.001, p[2] * 0.001))
    """CAD (x right, y front, z up, mm) -> FBX/Unity-space data (x = -right, y = up, z = front, m).
    The root object carries +90 deg X so that the exporter's Blender->FBX conversion (-90 deg X) cancels it:
    the FBX root ends with identity, children keep clean local transforms, and in Blender's own world the
    robot stands upright facing -Y."""
    return Vector((-p[0] * 0.001, p[2] * 0.001, p[1] * 0.001))

# material look (roughness, metallic, specular-ish) per colour name
LOOK = {
    "Shell_LunarWhite": (0.45, 0.0), "Shell_Graphite": (0.5, 0.0), "Accent_Orange": (0.4, 0.0),
    "Visor_Smoke": (0.05, 0.0), "Rubber_Black": (0.85, 0.0), "Sprocket_Grey": (0.5, 0.0),
    "Steel": (0.3, 1.0), "PCB_Green": (0.45, 0.0), "PCB_Black": (0.45, 0.0), "PCB_Blue": (0.45, 0.0),
    "Chip_Black": (0.3, 0.0), "Aluminium": (0.35, 1.0), "Battery_Wrap": (0.3, 0.0), "Copper": (0.3, 1.0),
    "Gold": (0.25, 1.0), "Speaker_Black": (0.7, 0.0), "Servo_Blue": (0.4, 0.0), "OLED_Glass": (0.05, 0.0),
    "LED_White": (0.2, 0.0), "LED_RGB": (0.2, 0.0), "Lens_Glass": (0.02, 0.0),
}

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    s.unit_settings.system = "METRIC"; s.unit_settings.scale_length = 1.0

def material(name, rgb):
    m = bpy.data.materials.get(name)
    if m: return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*[c ** 2.2 for c in rgb], 1.0)   # sRGB -> linear
    r, met = LOOK.get(name, (0.5, 0.0))
    b.inputs["Roughness"].default_value = r
    b.inputs["Metallic"].default_value = met
    if name in ("LED_RGB", "LED_White"):
        b.inputs["Emission Color"].default_value = (*[c ** 2.2 for c in rgb], 1.0)
        b.inputs["Emission Strength"].default_value = 2.0
    m.diffuse_color = (*[c ** 2.2 for c in rgb], 1.0)
    return m

def empty(name, loc=(0, 0, 0), parent=None):
    e = bpy.data.objects.new(name, None)
    e.empty_display_size = 0.01
    bpy.context.scene.collection.objects.link(e)
    e.location = loc
    if parent: e.parent = parent
    return e

def build():
    reset()
    root = empty("PerceptBot_D3")
    if MODE == "fbx":
        root.rotation_euler = (math.radians(90), 0, 0)
    groups = {}
    gp = idx["group_pivot"]
    for g in ["Body", "Electronics", "Track_L", "Track_R"]:
        groups[g] = empty(g, parent=root)
    pan_piv, tilt_piv = cad2bl(gp["Neck_Pan"]), cad2bl(gp["Head"])
    groups["Neck_Pan"] = empty("Neck_Pan", loc=pan_piv, parent=root)                         # rotate about local up (Y in Unity)
    groups["Head"] = empty("Head_Tilt", loc=tilt_piv - pan_piv, parent=groups["Neck_Pan"])   # rotate about local X to tilt
    world_piv = {"Neck_Pan": pan_piv, "Head": tilt_piv}
    objs = {}
    for p in idx["parts"]:
        d = np.load(f"{MESH}/{p['name']}.npz")
        v, f = d["v"], d["f"]
        par = groups[p["group"]]
        origin_cad = p["pivot"] if p["pivot"] else gp.get(p["group"], (0, 0, 0))
        o_bl = cad2bl(origin_cad)
        vb = (np.column_stack([-v[:, 0], v[:, 2], v[:, 1]]) if MODE == "fbx" else
              np.column_stack([-v[:, 0], -v[:, 1], v[:, 2]])) * 0.001 - np.array(o_bl)
        me = bpy.data.meshes.new(p["name"])
        me.from_pydata(vb.tolist(), [], f.tolist())
        me.validate()
        bm = bmesh.new(); bm.from_mesh(me)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=2e-6)
        bm.to_mesh(me); bm.free()
        for poly in me.polygons: poly.use_smooth = True
        me.set_sharp_from_angle(angle=math.radians(32))
        me.materials.append(material(p["color"], p["rgb"]))
        ob = bpy.data.objects.new(p["name"], me)
        bpy.context.scene.collection.objects.link(ob)
        ob.parent = par
        # location relative to parent (parents of non-head groups sit at origin)
        ob.location = o_bl - world_piv.get(p["group"], Vector((0, 0, 0)))
        objs[p["name"]] = ob
    bpy.context.view_layer.update()
    return root, groups, objs

def export_fbx():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(filepath=f"{OUT}/PerceptBot_D3.fbx", use_selection=False,
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=False,
                             object_types={"EMPTY", "MESH"}, use_mesh_modifiers=True,
                             mesh_smooth_type="OFF", add_leaf_bones=False, bake_anim=False,
                             path_mode="AUTO")

def export_std():
    bpy.ops.export_scene.gltf(filepath=f"{OUT}/PerceptBot_D3.glb", export_format="GLB", export_yup=True,
                              export_apply=False)
    bpy.ops.wm.obj_export(filepath=f"{OUT}/PerceptBot_D3.obj", forward_axis="NEGATIVE_Z", up_axis="Y",
                          export_materials=True, export_object_groups=True, export_selected_objects=False)
    bpy.ops.wm.save_as_mainfile(filepath=f"{OUT}/PerceptBot_D3.blend")

if __name__ == "__main__":
    MODE = "fbx"; build(); export_fbx()
    MODE = "std"; build(); export_std()
    print("exported")
