"""
PerceptBot D3 - parametric CAD model (CadQuery / OpenCascade).

CAD axes:  X = robot right, Y = robot front, Z = up.  Units: millimetres.
Origin:    centre of the footprint, on the ground (Z = 0).

Every part is a named solid with a colour, a group (sub-assembly) and an optional pivot,
so the same data can be written to STEP (Fusion 360) and to FBX/GLB (Unity) with pivots.
"""
import math, json, sys
import cadquery as cq
from cadquery import Vector as V

# ----------------------------------------------------------------------------- parameters
P = dict(
    # hull (main body)
    hull_w=80.0, hull_l=108.0, hull_z0=4.0, hull_z1=55.0, wall=2.0, split_z=31.0,
    # tracks
    axle_y=36.0, axle_z=16.0, track_r=16.0, belt_t=2.8, belt_x0=44.0, belt_w=12.0,
    # neck (pan) + screen head (tilt)
    pan_y=26.0, pan_z=62.7,                 # pan axis (vertical) through (0, pan_y), turret seat height
    hinge_y=36.0, hinge_z=86.2,             # tilt axis (along X)
    scr_w=70.0, scr_h=52.0, scr_d=9.5, scr_z0=70.2, scr_back=44.0,
)

C = {  # colours (r,g,b) 0-1  -> also become material names
    "Shell_LunarWhite": (0.925, 0.92, 0.905),
    "Shell_Graphite":   (0.18, 0.19, 0.21),
    "Accent_Orange":    (1.0, 0.478, 0.102),
    "Visor_Smoke":      (0.04, 0.045, 0.06),
    "Rubber_Black":     (0.06, 0.06, 0.065),
    "Sprocket_Grey":    (0.35, 0.36, 0.38),
    "Steel":            (0.70, 0.71, 0.73),
    "PCB_Green":        (0.10, 0.42, 0.22),
    "PCB_Black":        (0.07, 0.07, 0.08),
    "PCB_Blue":         (0.12, 0.31, 0.64),
    "Chip_Black":       (0.05, 0.05, 0.05),
    "Aluminium":        (0.78, 0.79, 0.80),
    "Battery_Wrap":     (0.17, 0.44, 0.82),
    "Copper":           (0.72, 0.45, 0.20),
    "Gold":             (0.85, 0.68, 0.25),
    "Speaker_Black":    (0.10, 0.10, 0.11),
    "Servo_Blue":       (0.15, 0.30, 0.70),
    "OLED_Glass":       (0.02, 0.02, 0.03),
    "LED_White":        (0.95, 0.95, 0.90),
    "LED_RGB":          (0.55, 0.85, 1.0),
    "Lens_Glass":       (0.05, 0.08, 0.12),
}

PARTS = []   # dicts: name, group, shape, color, pivot(optional), printable, mass_g(optional)


def add(name, group, shape, color, pivot=None, printable=False, mass_g=None, note=""):
    if isinstance(shape, cq.Workplane):
        shape = shape.val() if len(shape.vals()) == 1 else cq.Compound.makeCompound(shape.vals())
    assert shape.isValid(), name
    PARTS.append(dict(name=name, group=group, shape=shape, color=color, pivot=pivot,
                      printable=printable, mass_g=mass_g, note=note))


# ----------------------------------------------------------------------------- helpers
def box(x0, x1, y0, y1, z0, z1):
    return cq.Workplane("XY").box(x1 - x0, y1 - y0, z1 - z0).translate(
        ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2))


def rbox(x0, x1, y0, y1, z0, z1, rv=0.0, rt=0.0, rb=0.0):
    b = box(x0, x1, y0, y1, z0, z1)
    if rv > 0: b = b.edges("|Z").fillet(rv)
    if rt > 0: b = b.faces(">Z").edges().fillet(rt)
    if rb > 0: b = b.faces("<Z").edges().fillet(rb)
    return b


def cyl(r, p0, p1):
    p0, p1 = V(*p0), V(*p1)
    d = p1 - p0
    return cq.Workplane("XY").add(cq.Solid.makeCylinder(r, d.Length, p0, d.normalized()))


def cylx(r, x0, x1, y, z): return cyl(r, (x0, y, z), (x1, y, z))
def cyly(r, y0, y1, x, z): return cyl(r, (x, y0, z), (x, y1, z))
def cylz(r, z0, z1, x, y): return cyl(r, (x, y, z0), (x, y, z1))


def mirror_x(wp):
    return wp.mirror("YZ")


# ============================================================================= BODY / HULL
hw, hl = P["hull_w"] / 2, P["hull_l"] / 2
z0, z1, t = P["hull_z0"], P["hull_z1"], P["wall"]
def tapered(w0, w1, l, r0, r1, za, zb, rt, rb):
    """Rounded-rectangle loft: sides lean inward (w0 at za -> w1 at zb), soft top and bottom edges."""
    s0 = cq.Sketch().rect(w0, l).vertices().fillet(r0)
    s1 = cq.Sketch().rect(w1, l).vertices().fillet(r1)
    b = cq.Workplane("XY", origin=(0, 0, za)).placeSketch(s0, s1.moved(cq.Location(cq.Vector(0, 0, zb - za)))).loft()
    if rt > 0: b = b.faces(">Z").edges().fillet(rt)
    if rb > 0: b = b.faces("<Z").edges().fillet(rb)
    return b

outer = tapered(81, 73, P["hull_l"], 16, 14, z0, z1, rt=10, rb=3)
inner = tapered(77, 69, P["hull_l"] - 2 * t, 14, 12, z0 + t, z1 - t, rt=8, rb=1)
hull = outer.cut(inner)

cuts = []
# axle holes through side walls (rear = drive shafts, front = idler stubs)
for ys in (-P["axle_y"], P["axle_y"]):
    cuts.append(cylx(2.0, -hw - 1, hw + 1, ys, P["axle_z"]))
# front sensor window
cuts.append(cq.Workplane("XZ", origin=(0, hl + 2, 32)).slot2D(54, 18).extrude(6))
# top vent slots in front of the head (over the Pi active cooler)
for i in range(6):
    yc = -36 + i * 5
    cuts.append(rbox(-15, 15, yc - 1.25, yc + 1.25, z1 - 4, z1 + 1, rv=1.2))
# neck cable pass-through
cuts.append(box(-5.75, 5.75, P["pan_y"] - 6.05, P["pan_y"] + 17.05, z1 - 4, z1 + 1).edges("|Z").fillet(1.5))  # pan-servo pocket
# rear speaker grille (centre X -6, Z 30) + USB-C opening
SPK_X, SPK_Z, USB_X = -6.0, 30.0, 16.5
for ring, n in ((0, 1), (5, 7), (10, 12)):
    for k in range(n):
        a = 2 * math.pi * k / n
        cuts.append(cyly(1.0, -hl - 1, -hl + 4, SPK_X + ring * math.cos(a), SPK_Z + ring * math.sin(a)))
cuts.append(box(USB_X - 4.9, USB_X + 4.9, -hl - 1, -hl + 4, 30 - 1.9, 30 + 1.9).edges("|Y").fillet(1.8))
# belly: cliff-sensor windows, pogo-pin holes, cooling intake slots
for xs in (-20, 20):
    for ys in (-47, 47):
        cuts.append(box(xs - 2, xs + 2, ys - 1.5, ys + 1.5, z0 - 1, z0 + 3))
for xs in (-8, 8):
    cuts.append(cylz(1.6, z0 - 1, z0 + 3, xs, 47))
for xs in (-29, 29):
    for k in range(4):
        yc = -6 + k * 9
        cuts.append(rbox(xs - 4, xs + 4, yc - 1.2, yc + 1.2, z0 - 1, z0 + 3, rv=1.1))
for c in cuts:
    hull = hull.cut(c)

# internal Pi standoffs (part of the lower hull) - Pi 5 holes 58 x 49 mm
PI_Y0, PI_Y1, PI_Z = -40.0, 45.0, 27.0
pi_holes = [(sx * 24.5, y) for sx in (-1, 1) for y in (PI_Y1 - 3.5, PI_Y1 - 3.5 - 58)]
for (x, y) in pi_holes:
    hull = hull.union(cylz(2.6, z0 + 1, PI_Z, x, y).cut(cylz(1.25, z0 + 1, PI_Z + 1, x, y)))

hull_bottom = hull.intersect(box(-100, 100, -100, 100, -10, P["split_z"]))
hull_top = hull.intersect(box(-100, 100, -100, 100, P["split_z"], 100))
add("Hull_Bottom", "Body", hull_bottom, "Shell_Graphite", printable=True)
add("Hull_Top", "Body", hull_top, "Shell_LunarWhite", printable=True)

# front sensor visor (smoked) sitting in the window
add("Sensor_Visor", "Body", cq.Workplane("XZ", origin=(0, hl - 0.2, 32)).slot2D(53.6, 17.6).extrude(1.8), "Visor_Smoke",
    note="tinted PC/acrylic, IR transparent")

# ----------------------------------------------------------------------------- track covers
def track_cover(sign):
    """Soft capsule fender over the track (LOOI-style side pod), hollow underneath so the track runs inside."""
    pod = cq.Workplane("YZ", origin=(39.2, 0, 23)).slot2D(94, 30).extrude(61.2 - 39.2)
    pod = pod.faces(">X").edges().fillet(6.5).faces("<X").edges().fillet(1.0)
    pod = pod.cut(box(30.0, 58.4, -70, 70, -5, 34.6))
    groove = cq.Workplane("YZ", origin=(61.2 - 0.7, 0, 23)).slot2D(58, 3.2).extrude(2)
    pod = pod.cut(groove)
    strip = cq.Workplane("YZ", origin=(61.2 - 0.7, 0, 23)).slot2D(57.6, 2.8).extrude(0.6)
    pad = box(58.0, 58.2, -22, 22, 14, 30)
    if sign < 0:
        pod, strip, pad = mirror_x(pod), mirror_x(strip), mirror_x(pad)
    return pod, strip, pad

for s, tag in ((-1, "L"), (1, "R")):
    cov, strip, pad = track_cover(s)
    add(f"Track_Cover_{tag}", "Body", cov, "Shell_Graphite", printable=True)
    add(f"Accent_Strip_{tag}", "Body", strip, "Accent_Orange", printable=True)
    add(f"Touch_Pad_Side_{tag}", "Body", pad, "Copper", note="capacitive touch foil")

# ============================================================================= ELECTRONICS (in body)
# --- Raspberry Pi 5 (8 GB)
pi = box(-28, 28, PI_Y0, PI_Y1, PI_Z, PI_Z + 1.5)
for (x, y) in pi_holes:
    pi = pi.cut(cylz(1.35, PI_Z - 1, PI_Z + 3, x, y))
pi = pi.union(box(-20, -4, PI_Y0 - 2, PI_Y0 + 19, PI_Z + 1.5, PI_Z + 15))      # Ethernet
pi = pi.union(box(-2, 11, PI_Y0 - 2, PI_Y0 + 15, PI_Z + 1.5, PI_Z + 17.5))     # USB stack
pi = pi.union(box(13, 26, PI_Y0 - 2, PI_Y0 + 15, PI_Z + 1.5, PI_Z + 17.5))     # USB stack
pi = pi.union(box(22.5, 27.5, -10.5, 38.5, PI_Z + 1.5, PI_Z + 10))                   # GPIO header
add("RaspberryPi5_8GB", "Electronics", pi, "PCB_Green", mass_g=46,
    note="Broadcom BCM2712, 4x Cortex-A76 @2.4GHz, 8GB (16GB option)")
cooler = box(-22, 18, -14, 32, PI_Z + 1.5, PI_Z + 11)
for k in range(9):
    cooler = cooler.cut(box(-22 + 2 + k * 4, -22 + 3.5 + k * 4, -14, 6, PI_Z + 5, PI_Z + 12))
cooler = cooler.cut(cylz(13, PI_Z + 6, PI_Z + 12, -2, 18)).union(cylz(4, PI_Z + 6, PI_Z + 10.5, -2, 18))
add("Pi5_Active_Cooler", "Electronics", cooler, "Aluminium", mass_g=21)
# standoffs 16 mm for the HAT
for (x, y) in pi_holes:
    add(f"HAT_Standoff_{'L' if x < 0 else 'R'}{'F' if y > 0 else 'B'}", "Electronics",
        cylz(2.5, PI_Z + 1.5, PI_Z + 17.5, x, y).cut(cylz(1.2, PI_Z, PI_Z + 18, x, y)), "Steel", mass_g=1)
HZ = PI_Z + 17.5
hat = box(-28.25, 28.25, PI_Y1 - 65, PI_Y1, HZ, HZ + 1.5)
for (x, y) in pi_holes:
    hat = hat.cut(cylz(1.35, HZ - 1, HZ + 3, x, y))
hat = hat.union(box(-9, 9, 0, 18, HZ + 1.5, HZ + 3))               # Hailo-10H + 8GB RAM
hat = hat.union(box(-11, 11, -2, 20, HZ + 3, HZ + 7.5))            # heatsink
for k in range(6):
    hat = hat.cut(box(-11 + 1.2 + k * 3.6, -11 + 2.8 + k * 3.6, -2, 20, HZ + 4.5, HZ + 8))
add("AI_HAT_Plus_2", "Electronics", hat, "PCB_Black", mass_g=24,
    note="Raspberry Pi AI HAT+ 2: Hailo-10H 40 TOPS INT4 + 8GB, PCIe; vision + VLM offload")

# --- battery 2S1P 18650
bat = cyly(9.25, -22, 43, -9.6, 15.75).union(cyly(9.25, -22, 43, 9.6, 15.75))
add("Battery_2S_18650", "Electronics", bat, "Battery_Wrap", mass_g=96,
    note="2x 18650 3500mAh (e.g. Samsung 35E) in series = 7.2V / 25 Wh")
add("Battery_Strap", "Electronics", box(-19.5, 19.5, 8, 14, 25.05, 25.75), "PCB_Black", mass_g=1)

# --- N20 gear motors with magnetic encoders (rear, drive)
def n20(sign):
    y, z = -P["axle_y"], P["axle_z"]
    m = box(27.7, 36.7, y - 6, y + 6, z - 5, z + 5)              # gearbox
    m = m.union(box(12.7, 27.7, y - 6, y + 6, z - 5, z + 5).edges("|X").fillet(2.2))  # can
    m = m.union(cylx(6, 9.7, 12.7, y, z))                         # encoder disc
    shaft = cylx(1.5, 36.7, 50, y, z)
    if sign < 0:
        m, shaft = mirror_x(m), mirror_x(shaft)
    return m, shaft
for s, tag in ((-1, "L"), (1, "R")):
    m, sh = n20(s)
    add(f"Motor_N20_{tag}", "Electronics", m, "Steel", mass_g=11,
        note="N20 6V 150RPM micro gear motor with 12CPR magnetic encoder")
    add(f"Drive_Shaft_{tag}", "Electronics", sh, "Steel", mass_g=1)
    add(f"Idler_Axle_{tag}", "Electronics",
        cylx(1.5, 38.5 * s if s > 0 else -50, 50 if s > 0 else -38.5, P["axle_y"], P["axle_z"]), "Steel", mass_g=1)

# --- side boards
def side_board(sign, name, comps):
    b = box(34.4, 36.0, -12, 36, 8, 28)
    for c in comps:
        b = b.union(c)
    if sign < 0:
        b = mirror_x(b)
    return b
power = side_board(1, "PowerBoard", [box(28.4, 34.4, -9, 14, 10, 26),           # 5V 5A buck
                                     box(31.4, 34.4, 18, 26, 12, 20),            # BMS / charger IC
                                     box(30.4, 34.4, 28, 34, 20, 26)])           # battery connector
add("PowerBoard", "Electronics", power, "PCB_Blue", mass_g=9,
    note="2S BMS + 2S charger (dock pogo / USB-C PD 9V) + 5V 5A buck for Pi 5")
motion = side_board(-1, "MotionBoard", [box(30.9, 34.4, 14, 32, 9.5, 26),      # RP2040 module
                                        box(31.9, 34.4, -8, 8, 12, 24),        # DRV8833
                                        box(33.4, 34.4, 0, 3, 25, 27)])        # ICM-42688 IMU
add("MotionBoard", "Electronics", motion, "PCB_Blue", mass_g=8,
    note="RP2040 real-time MCU (safety veto, motors, encoders, cliff/ToF), DRV8833, 6-axis IMU")

# --- rear: speaker, amp, USB-C
spk = cyly(14, -hl + t, -hl + t + 4.5, SPK_X, SPK_Z).union(cyly(7, -hl + t + 4.5, -hl + t + 8, SPK_X, SPK_Z))
add("Speaker_28mm", "Electronics", spk, "Speaker_Black", mass_g=7, note="28mm 8ohm 2W full-range, rear-firing")
add("Amp_MAX98357A", "Electronics", box(-10, 8, -hl + t + 2, -hl + t + 11, z0 + t, z0 + t + 1.6).union(
    box(-4, 2, -hl + t + 4.5, -hl + t + 8.5, z0 + t + 1.6, z0 + t + 2.6)), "PCB_Black", mass_g=2, note="I2S class-D 3W")
usb = box(USB_X - 4.5, USB_X + 4.5, -hl + t, -hl + t + 1.6, 24, 36).union(box(USB_X - 4.4, USB_X + 4.4, -hl + 0.6, -hl + t, 30 - 1.6, 30 + 1.6))
add("USB_C_Port", "Electronics", usb, "Steel", mass_g=2)

# --- front sensor board (ToF 8x8, obstacle IR, headlights, RGB bar)
FY = hl - t - 2.6          # PCB back face
fs = box(-24, 24, FY, FY + 1.6, 22, 42)
fs_parts = [
    (box(-3.2, 3.2, FY + 1.6, FY + 2.4, 30.5, 33.5), "VL53L5CX 8x8 multizone ToF (4 m, 63 deg)"),
]
add("Front_Sensor_Board", "Electronics", fs, "PCB_Black", mass_g=4)
add("ToF_VL53L5CX", "Electronics", box(-3.2, 3.2, FY + 1.6, FY + 2.4, 30.5, 33.5), "Chip_Black",
    note="8x8 multizone time-of-flight, 4 m range, 63 deg FoV")
for xs, tag in ((-19, "L"), (19, "R")):
    add(f"Obstacle_IR_{tag}", "Electronics", box(xs - 2, xs + 2, FY + 1.6, FY + 2.4, 31, 33), "Chip_Black",
        note="VCNL4040 IR proximity (near obstacles, dark objects)")
for xs, tag in ((-11, "L"), (11, "R")):
    add(f"Headlight_{tag}", "Electronics", box(xs - 1.5, xs + 1.5, FY + 1.6, FY + 2.4, 30.5, 33.5), "LED_White",
        note="white LED for camera fill light")
add("RGB_LED_Bar", "Electronics", box(-15, 15, FY + 1.6, FY + 2.4, 38, 40), "LED_RGB",
    note="8x WS2812B-2020 behind diffuser")

# --- belly: cliff sensors and pogo contacts
for xs in (-20, 20):
    for ys in (-47, 47):
        tag = ("F" if ys > 0 else "R") + ("L" if xs < 0 else "R")
        add(f"Cliff_ToF_{tag}", "Electronics",
            box(xs - 3, xs + 3, ys - 3, ys + 3, z0 + t + 0.4, z0 + t + 2.0).union(
                box(xs - 1.4, xs + 1.4, ys - 1.0, ys + 1.0, z0 + t - 0.6, z0 + t + 0.4)),
            "PCB_Black", mass_g=1, note="VL6180X short-range ToF cliff sensor")
for xs, tag in ((-8, "N"), (8, "P")):
    add(f"Pogo_{tag}", "Electronics", cylz(1.25, z0 - 0.8, z0 + 8, xs, 47).union(
        box(xs - 2.5, xs + 2.5, 45.5, 50.5, z0 + 4, z0 + 8)), "Gold", mass_g=1,
        note="spring pogo charging contact (dock)")
add("Touch_Pad_Top", "Body", box(-15, 15, -10, 5, z1 - t - 0.25, z1 - t - 0.05), "Copper",
    note="capacitive touch foil under the shell")

# ============================================================================= TRACKS
def sprocket():
    x0, w = P["belt_x0"], P["belt_w"]
    rs = P["track_r"] - P["belt_t"] - 0.1
    s = cylx(rs, x0, x0 + w, 0, 0)
    s = s.union(cylx(15.0, x0 - 1.2, x0, 0, 0)).union(cylx(15.0, x0 + w, x0 + w + 1.2, 0, 0))
    s = s.union(cylx(4.0, 41.0, x0 - 1.2, 0, 0))
    for k in range(5):
        a = 2 * math.pi * k / 5
        s = s.cut(cylx(2.6, x0 - 2, x0 + w + 2, 7.5 * math.cos(a), 7.5 * math.sin(a)))
    for k in range(14):   # grip teeth on the rim (visual)
        a = 2 * math.pi * k / 14
        tooth = box(x0 + 1, x0 + w - 1, -0.8, 0.8, rs - 0.6, rs + 0.0)
        s = s.union(tooth.rotate((0, 0, 0), (1, 0, 0), math.degrees(a)))
    s = s.cut(cylx(1.5, 30, 70, 0, 0))
    return s

def belt():
    x0, w = P["belt_x0"], P["belt_w"]
    R, r = P["track_r"] - 0.9, P["track_r"] - P["belt_t"]
    L = 2 * P["axle_y"]
    b = (cq.Workplane("YZ", origin=(x0, 0, P["axle_z"])).slot2D(L + 2 * R, 2 * R).extrude(w))
    b = b.cut(cq.Workplane("YZ", origin=(x0 - 1, 0, P["axle_z"])).slot2D(L + 2 * r, 2 * r).extrude(w + 2))
    # tread lugs around the outside
    per = 2 * L + 2 * math.pi * R
    n = 40
    for k in range(n):
        s = per * k / n
        if s < L:                       # bottom run, moving +Y
            y, z, ang = -L / 2 + s, P["axle_z"] - R, 0
        elif s < L + math.pi * R:       # front arc
            a = (s - L) / R
            y, z, ang = L / 2 + R * math.sin(a), P["axle_z"] - R * math.cos(a), math.degrees(a)
        elif s < 2 * L + math.pi * R:   # top run, moving -Y
            y, z, ang = L / 2 - (s - L - math.pi * R), P["axle_z"] + R, 180
        else:
            a = (s - 2 * L - math.pi * R) / R
            y, z, ang = -L / 2 - R * math.sin(a), P["axle_z"] + R * math.cos(a), 180 + math.degrees(a)
        lug = box(x0 + 0.5, x0 + w - 0.5, -0.9, 0.9, -0.9, 0.05)   # protrudes 0.9 mm outside R
        lug = lug.rotate((0, 0, 0), (1, 0, 0), ang).translate((0, y, z))
        b = b.union(lug)
    return b

for s, tag in ((-1, "L"), (1, "R")):
    bl = belt()
    if s < 0: bl = mirror_x(bl)
    add(f"Track_Belt_{tag}", f"Track_{tag}", bl, "Rubber_Black", mass_g=9, note="moulded silicone/TPU track, 40 lugs")
    for ys, pos in ((-P["axle_y"], "Rear"), (P["axle_y"], "Front")):
        sp = sprocket().translate((0, ys, P["axle_z"]))
        if s < 0: sp = mirror_x(sp)
        add(f"Sprocket_{tag}_{pos}", f"Track_{tag}", sp, "Sprocket_Grey", printable=True,
            pivot=(s * (P["belt_x0"] + P["belt_w"] / 2), ys, P["axle_z"]),
            note="drive" if pos == "Rear" else "idler")

# ============================================================================= NECK (pan) + SCREEN HEAD (tilt)
PY, PZ = P["pan_y"], P["pan_z"]          # pan axis and turret seat
HY, HZ_ = P["hinge_y"], P["hinge_z"]     # tilt hinge axis

# fixed base puck on the hull top, houses the pan servo
# pan servo lies with its body running forward from the axis (clear of the AI HAT heatsink);
# a slim pocket below the shell holds it, a 17.5 mm collar above the shell carries the turret
SY0, SY1 = PY - 4.5, PY + 15.5                    # servo body extent along Y
pocket_b = box(-5.65, 5.65, SY0 - 1.45, SY1 + 1.45, 46.4, z1 + 1.0).edges("|Z").fillet(1.4)
pocket_b = pocket_b.cut(box(-4.45, 4.45, SY0 - 0.25, SY1 + 0.25, 47.6, z1 + 2)).cut(cylz(2.5, 45, 48, 0, PY + 8))
collar = cylz(17.5, z1 + 0.05, PZ - 0.5, 0, PY).faces(">Z").edges().fillet(1.2).cut(cylz(16.3, z1 - 1, PZ + 1, 0, PY))
base = pocket_b.union(collar)
add("Neck_Base", "Body", base, "Shell_Graphite", printable=True, note="servo pocket + collar, fixed to Hull_Top")
add("Pan_Servo", "Body", box(-4.25, 4.25, SY0, SY1, 47.7, PZ - 1.6).union(
    cylz(2.2, PZ - 1.6, PZ - 0.6, 0, PY)), "Servo_Blue", mass_g=4.3,
    note="micro digital servo (ES9051 class, 4.3 g) - pan +/-90 deg")

# rotating turret + slim arm leaning forward to the tilt hinge
dy, dz = HY - PY, HZ_ - (PZ + 3)
L_arm = math.hypot(dy, dz); ang = math.degrees(math.atan2(dy, dz))   # lean forward from vertical
turret = cylz(17.0, PZ, PZ + 3, 0, PY).edges().fillet(1.2)
arm = box(-12, 12, -6.5, 6.5, 0, L_arm).edges("|Z").fillet(4.5)
arm = arm.rotate((0, 0, 0), (1, 0, 0), -ang).translate((0, PY, PZ + 3))
knuckle = cylx(7.0, -12, 12, HY, HZ_).edges().fillet(1.5)
neck = turret.union(arm).union(knuckle)
# pocket for the tilt servo (shaft on the hinge axis, body running down the arm)
pocket = box(-7.3, 11.1, -4.4, 4.4, -16.0, 4.9).rotate((0, 0, 0), (1, 0, 0), -ang).translate((0, HY, HZ_))
neck = neck.cut(pocket).cut(cylz(4.5, PZ - 1, PZ + 4, 0, PY))
neck = cq.Workplane("XY").add(neck.cut(cylx(1.0, -13, -7.9, HY, HZ_)).cut(cylx(2.3, 10.9, 12.6, HY, HZ_)).val().fix())   # pin bore (fix: coaxial boolean)
add("Neck_Arm", "Neck_Pan", neck, "Shell_LunarWhite", printable=True, note="turret + arm + hinge knuckle (pans)")
tsrv = box(-7.0, 10.8, -4.25, 4.25, -15.5, 4.5).rotate((0, 0, 0), (1, 0, 0), -ang).translate((0, HY, HZ_))
tsrv = tsrv.union(cylx(2.2, 10.8, 13.0, HY, HZ_))
add("Tilt_Servo", "Neck_Pan", tsrv, "Servo_Blue", mass_g=4.3,
    note="micro digital servo (ES9051 class) - tilt -25/+30 deg")

# screen head: thin rounded slab, full-front smoked glass, hinge lugs on the back
SW, SH, SD, SZ0, SB = P["scr_w"], P["scr_h"], P["scr_d"], P["scr_z0"], P["scr_back"]
SF = SB + SD                                  # front face Y
SZ1 = SZ0 + SH
slab = box(-SW / 2, SW / 2, SB, SF, SZ0, SZ1).edges("|Y").fillet(9.0)
slab = slab.faces(">Y").edges().fillet(2.2).faces("<Y").edges().fillet(3.5)
glass_r = box(-SW / 2 + 0.8, SW / 2 - 0.8, SF - 1.2, SF + 1, SZ0 + 0.8, SZ1 - 0.8).edges("|Y").fillet(8.2)
cavity = box(-SW / 2 + 2.0, SW / 2 - 2.0, SB + 1.4, SF - 1.0, SZ0 + 2.0, SZ1 - 2.0).edges("|Y").fillet(7.0)
shell = slab.cut(glass_r).cut(cavity)
for xs in (-12.6, 12.6):                      # hinge lugs hugging the knuckle
    side = (xs + 1.5) if xs > 0 else (xs - 1.5)
    lug = box(min(xs, side) - 0.0, max(xs, side), HY, SB + 1, HZ_ - 7, HZ_ + 7).union(
        cylx(7.0, min(xs, side), max(xs, side), HY, HZ_))
    shell = shell.union(lug.edges("|X").fillet(1.0) if False else lug)
shell = shell.cut(cylx(1.0, -14.5, -12.0, HY, HZ_)).cut(cylx(2.25, 12.4, 13.4, HY, HZ_))  # pin bore (L) + servo spline (R)
shell = shell.cut(cylz(0.7, SZ1 - 3, SZ1 + 1, -22, (SB + SF) / 2)).cut(cylz(0.7, SZ1 - 3, SZ1 + 1, 22, (SB + SF) / 2))
shell = shell.cut(box(7, 13, SB + 2.5, SB + 7.5, SZ1 - 3, SZ1 + 1))  # mute button slot
shell = shell.cut(box(-9, -3, SB + 3.5, SB + 6.5, SZ1 - 3, SZ1 + 1))  # privacy shutter slot
add("Screen_Shell", "Head", shell, "Shell_Graphite", printable=True, note="thin screen housing with hinge lugs")
add("Face_Glass", "Head", box(-SW / 2 + 0.85, SW / 2 - 0.85, SF - 1.15, SF - 0.05, SZ0 + 0.85, SZ1 - 0.85).edges("|Y").fillet(8.15),
    "Visor_Smoke", note="1.1 mm smoked cover glass, edge to edge")
OZ0 = SZ0 + 3.5
add("OLED_2in42_Panel", "Head", box(-30.25, 30.25, SF - 1.2 - 1.9, SF - 1.2, OZ0, OZ0 + 37.0), "OLED_Glass", mass_g=6,
    note="2.42in OLED glass panel 128x64 (SSD1309) on FPC")
add("Head_Driver_PCB", "Head", box(-27, 27, SB + 1.5, SB + 2.7, OZ0 + 2, OZ0 + 32).union(
    box(-10, 10, SB + 2.7, SB + 4.4, OZ0 + 10, OZ0 + 22)), "PCB_Black", mass_g=4,
    note="OLED driver + camera FPC adapter + mic/LED breakout")
CZ = SZ1 - 7.0
add("Camera_Spy_IMX219", "Head", box(-4.25, 4.25, SF - 6.2, SF - 2.2, CZ - 4.25, CZ + 4.25).union(
    box(-3.5, 3.5, SB + 2.7, SF - 6.2, CZ - 3.5, CZ + 3.5)), "Chip_Black", mass_g=2,
    note="8 MP IMX219 spy camera, 8.5 mm module on CSI FPC")
add("Camera_Lens", "Head", cyly(2.4, SF - 2.2, SF - 2.1, 0, CZ), "Lens_Glass")
for xs, tag in ((-22, "L"), (22, "R")):
    add(f"Mic_{tag}", "Head", box(xs - 4, xs + 4, SB + 1.6, SB + 5.6, SZ1 - 2.0 - 1.0, SZ1 - 2.0), "PCB_Black", mass_g=0.5,
        note="ICS-43434 I2S MEMS mic, 44 mm spacing (top edge ports)")
add("Mute_Button", "Head", box(7.4, 12.6, SB + 2.9, SB + 7.1, SZ1 - 2.6, SZ1 + 0.5).edges("|Z").fillet(1.2), "Accent_Orange",
    note="hardware mic mute + red LED")
add("Privacy_Shutter", "Head", box(-8.6, -3.4, SB + 3.9, SB + 6.1, SZ1 - 2.6, SZ1 + 0.5).edges("|Z").fillet(0.9).union(
    box(-8.6, -5.6, SB + 3.9, SF - 1.3, SZ1 - 3.2, SZ1 - 2.6)).union(
    box(-12.5, -5.6, SF - 2.0, SF - 1.3, CZ - 3.6, SZ1 - 2.6)), "Accent_Orange", printable=True,
    note="top-edge slider moves an opaque flag sideways over the lens")
add("Touch_Pad_Head", "Head", box(-24, 24, SB + 1.42, SB + 1.5, SZ0 + 8, SZ1 - 10), "Copper",
    note="capacitive pad on the back cover (pat the head)")
add("Hinge_Pin", "Head", cylx(1.0, -14.0, -8.1, HY, HZ_), "Steel", mass_g=0.5)

# ----------------------------------------------------------------------------- pivots / hierarchy
GROUP_PIVOT = {"Neck_Pan": (0.0, PY, PZ), "Head": (0.0, HY, HZ_)}
GROUP_PARENT = {"Head": "Neck_Pan"}

if __name__ == "__main__":
    print(len(PARTS), "parts")
