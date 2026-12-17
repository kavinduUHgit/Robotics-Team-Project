"""PerceptBot D3 blueprint: 4 x A3 PDF sheets (+ PNG previews) generated from the CAD model."""
import json, math, os
import numpy as np
import cairocffi as cairo
import cadquery as cq
from model import PARTS, P
import model as M
HL, Z1, HALL = M.hl, M.z1, M.SZ1 + 0.5
from hlr import project_poly as project

OUT = "/home/claude/d3/out"
MM = 72 / 25.4
W, H = 420 * MM, 297 * MM
BG = (0.043, 0.20, 0.36); GRID = (0.09, 0.27, 0.45); GRID2 = (0.12, 0.32, 0.52)
LINE = (0.92, 0.96, 1.0); DIM = (0.55, 0.87, 1.0); TXT = (0.93, 0.97, 1.0); ACC = (1.0, 0.48, 0.10)
MUTED = (0.62, 0.76, 0.9)
FONT, MONO = "DejaVu Sans", "DejaVu Sans Mono"
mass = json.load(open(f"{OUT}/mass.json"))
shape = {p["name"]: p["shape"] for p in PARTS}

# ---------------------------------------------------------------- drawing primitives
class Sheet:
    def __init__(self, ctx, number, title, scale_txt):
        self.c = ctx; self.n = number; self.title = title; self.scale_txt = scale_txt

    def background(self):
        c = self.c
        c.set_source_rgb(*BG); c.paint()
        for i in range(0, 421, 5):
            c.set_source_rgb(*(GRID2 if i % 25 == 0 else GRID)); c.set_line_width(0.5 if i % 25 == 0 else 0.25)
            c.move_to(i * MM, 0); c.line_to(i * MM, H); c.stroke()
        for j in range(0, 298, 5):
            c.set_source_rgb(*(GRID2 if j % 25 == 0 else GRID)); c.set_line_width(0.5 if j % 25 == 0 else 0.25)
            c.move_to(0, j * MM); c.line_to(W, j * MM); c.stroke()
        c.set_source_rgb(*LINE); c.set_line_width(1.6)
        c.rectangle(10 * MM, 10 * MM, 400 * MM, 277 * MM); c.stroke()
        c.set_line_width(0.5); c.rectangle(12 * MM, 12 * MM, 396 * MM, 273 * MM); c.stroke()

    def title_block(self):
        c = self.c
        x0, y0, w, h = 238, 249, 170, 36
        c.set_source_rgba(*BG, 0.92); c.rectangle(x0 * MM, y0 * MM, w * MM, h * MM); c.fill()
        c.set_source_rgb(*LINE); c.set_line_width(1.0); c.rectangle(x0 * MM, y0 * MM, w * MM, h * MM); c.stroke()
        c.set_line_width(0.4)
        for yy in (y0 + 13, y0 + 24):
            c.move_to(x0 * MM, yy * MM); c.line_to((x0 + w) * MM, yy * MM); c.stroke()
        for xx in (x0 + 110, x0 + 140):
            c.move_to(xx * MM, (y0 + 13) * MM); c.line_to(xx * MM, (y0 + h) * MM); c.stroke()
        text(c, x0 + 3, y0 + 6.2, "PERCEPTBOT D3", 6.2, bold=True, color=TXT)
        text(c, x0 + 66, y0 + 6.2, "DESK COMPANION ROBOT", 3.4, color=ACC, bold=True)
        text(c, x0 + 3, y0 + 10.8, "7COM2041 AI Robotics Team Project  ·  University of Hertfordshire", 2.6, color=MUTED)
        text(c, x0 + 3, y0 + 17.5, self.title, 3.6, bold=True)
        text(c, x0 + 3, y0 + 21.6, "CadQuery/OpenCascade → STEP (Fusion 360) · FBX/GLB (Unity)", 2.4, color=MUTED)
        text(c, x0 + 113, y0 + 17, "SCALE", 2.2, color=MUTED); text(c, x0 + 113, y0 + 21.6, self.scale_txt, 3.2, bold=True)
        text(c, x0 + 143, y0 + 17, "SHEET", 2.2, color=MUTED); text(c, x0 + 143, y0 + 21.6, f"{self.n} / 4", 3.2, bold=True)
        text(c, x0 + 3, y0 + 29, "UNITS mm  ·  THIRD-ANGLE PROJECTION  ·  REV C  ·  2026-12-16", 2.5, color=TXT)
        text(c, x0 + 3, y0 + 33.4, "GENERAL TOL. ±0.2 (FDM PRINTED PARTS ±0.3)", 2.3, color=MUTED)
        text(c, x0 + 113, y0 + 29, "MASS (calc.)", 2.2, color=MUTED); text(c, x0 + 113, y0 + 33.4, f"{mass['mass_g']:.0f} g", 3.0, bold=True)
        text(c, x0 + 143, y0 + 29, "DRAWN", 2.2, color=MUTED); text(c, x0 + 143, y0 + 33.4, "M1 / M4", 3.0, bold=True)


def text(c, x, y, s, size, bold=False, color=TXT, anchor="l", font=FONT, mono=False):
    c.select_font_face(MONO if mono else font, cairo.FONT_SLANT_NORMAL,
                       cairo.FONT_WEIGHT_BOLD if bold else cairo.FONT_WEIGHT_NORMAL)
    c.set_font_size(size * MM)
    xb, yb, ew, eh, xa, ya = c.text_extents(s)
    dx = {"l": 0, "c": -ew / 2 - xb, "r": -ew - xb}[anchor]
    c.set_source_rgb(*color); c.move_to(x * MM + dx, y * MM); c.show_text(s); c.new_path()
    return xa / MM


def wrap(c, x, y, s, size, width, leading=1.35, **kw):
    c.select_font_face(FONT, cairo.FONT_SLANT_NORMAL, cairo.FONT_WEIGHT_NORMAL); c.set_font_size(size * MM)
    words, line, yy = s.split(), "", y
    for w_ in words:
        t = (line + " " + w_).strip()
        if c.text_extents(t)[4] / MM > width and line:
            text(c, x, yy, line, size, **kw); yy += size * leading; line = w_
        else:
            line = t
    if line: text(c, x, yy, line, size, **kw); yy += size * leading
    return yy


class View:
    """2D model coords (mm) -> page coords. origin = page mm of model (0,0)."""
    def __init__(self, c, ox, oy, scale):
        self.c, self.ox, self.oy, self.s = c, ox, oy, scale
    def p(self, x, y):
        return ((self.ox + x * self.s) * MM, (self.oy - y * self.s) * MM)
    def lines(self, polys, color=LINE, width=0.55, dash=None):
        c = self.c; c.set_source_rgb(*color); c.set_line_width(width)
        c.set_line_join(cairo.LINE_JOIN_ROUND); c.set_line_cap(cairo.LINE_CAP_ROUND)
        c.set_dash(dash or [])
        for pl in polys:
            c.move_to(*self.p(*pl[0]))
            for q in pl[1:]: c.line_to(*self.p(*q))
            c.stroke()
        c.set_dash([])
    def arrow(self, x0, y0, x1, y1, size=1.6):
        c = self.c; (a, b), (e, f) = self.p(x0, y0), self.p(x1, y1)
        ang = math.atan2(f - b, e - a); L = size * MM
        c.move_to(e, f); c.line_to(e - L * math.cos(ang - 0.35), f - L * math.sin(ang - 0.35))
        c.line_to(e - L * math.cos(ang + 0.35), f - L * math.sin(ang + 0.35)); c.close_path(); c.fill()
    def hdim(self, x0, x1, y_feat, y_dim, label=None, above=False):
        c = self.c; c.set_source_rgb(*DIM); c.set_line_width(0.3)
        for x in (x0, x1):
            c.move_to(*self.p(x, y_feat)); c.line_to(*self.p(x, y_dim + (1.5 if y_dim > y_feat else -1.5) / self.s)); c.stroke()
        c.move_to(*self.p(x0, y_dim)); c.line_to(*self.p(x1, y_dim)); c.stroke()
        self.arrow(x1, y_dim, x0, y_dim); self.arrow(x0, y_dim, x1, y_dim)
        lab = label or f"{abs(x1 - x0):.1f}".rstrip("0").rstrip(".")
        px, py = self.p((x0 + x1) / 2, y_dim)
        text(c, px / MM, py / MM - 1.0, lab, 2.8, color=DIM, anchor="c", bold=True)
    def vdim(self, y0, y1, x_feat, x_dim, label=None):
        c = self.c; c.set_source_rgb(*DIM); c.set_line_width(0.3)
        for y in (y0, y1):
            c.move_to(*self.p(x_feat, y)); c.line_to(*self.p(x_dim + (1.5 if x_dim > x_feat else -1.5) / self.s, y)); c.stroke()
        c.move_to(*self.p(x_dim, y0)); c.line_to(*self.p(x_dim, y1)); c.stroke()
        self.arrow(x_dim, y1, x_dim, y0); self.arrow(x_dim, y0, x_dim, y1)
        lab = label or f"{abs(y1 - y0):.1f}".rstrip("0").rstrip(".")
        px, py = self.p(x_dim, (y0 + y1) / 2)
        c.save(); c.translate(px - 1.0 * MM, py); c.rotate(-math.pi / 2)
        text(c, 0, 0, lab, 2.8, color=DIM, anchor="c", bold=True); c.restore()
    def label(self, x, y, s, size=3.2):
        px, py = self.p(x, y); text(self.c, px / MM, py / MM, s, size, bold=True, anchor="c")
    def leader(self, ax, ay, tx, ty, s, size=2.5, side="r"):
        """anchor (model mm) -> text at page mm (tx, ty)."""
        c = self.c; a = self.p(ax, ay)
        c.set_source_rgb(*ACC); c.arc(a[0], a[1], 0.55 * MM, 0, 2 * math.pi); c.fill()
        c.set_line_width(0.35); c.move_to(*a)
        elbow = ((tx - (3 if side == "r" else -3)) * MM, (ty - 0.9) * MM)
        c.line_to(*elbow); c.line_to((tx - (0.8 if side == "r" else -0.8)) * MM, (ty - 0.9) * MM); c.stroke()
        text(c, tx, ty, s, size, anchor="l" if side == "r" else "r")


VIEWS = {  # name: (view_dir towards viewer, drawing x dir, 3D->2D)
    "front": ((0, 1, 0), (-1, 0, 0), lambda x, y, z: (-x, z)),
    "right": ((1, 0, 0), (0, 1, 0), lambda x, y, z: (y, z)),
    "top":   ((0, 0, 1), (1, 0, 0), lambda x, y, z: (x, y)),
    "rear":  ((0, -1, 0), (1, 0, 0), lambda x, y, z: (x, z)),
    "iso":   ((-1, 1.2, 0.9), (-1.2, -1, 0), None),
}
EXT = [p["shape"] for p in PARTS if p["group"] in ("Body", "Track_L", "Track_R", "Head", "Neck_Pan")
       and not p["name"].startswith("Touch_Pad") and p["name"] not in ("Pan_Servo", "Tilt_Servo")]

def draw_view(c, name, ox, oy, s, shapes=EXT, hidden=False, width=0.5):
    vd, xd, _ = VIEWS[name]
    vis, hid = project(shapes, vd, xd, hidden=hidden)
    v = View(c, ox, oy, s)
    if hidden: v.lines(hid, color=MUTED, width=0.25, dash=[1.2 * MM, 0.8 * MM])
    v.lines(vis, width=width)
    return v

def view_title(c, x, y, s1, s2):
    text(c, x, y, s1, 3.6, bold=True, anchor="c"); text(c, x, y + 4.2, s2, 2.4, color=MUTED, anchor="c")

def centreline(v, x0, y0, x1, y1):
    c = v.c; c.set_source_rgb(*ACC); c.set_line_width(0.25); c.set_dash([4 * MM, 1 * MM, 0.8 * MM, 1 * MM])
    c.move_to(*v.p(x0, y0)); c.line_to(*v.p(x1, y1)); c.stroke(); c.set_dash([])

# ================================================================= SHEET 1: general arrangement
def fit_lines(c, polys, x0, y0, x1, y1, width=0.42):
    pts = np.vstack(polys); mn, mx = pts.min(0), pts.max(0)
    sc = min((x1 - x0) / (mx[0] - mn[0]), (y1 - y0) / (mx[1] - mn[1]))
    cx, cy = (mn + mx) / 2
    View(c, (x0 + x1) / 2 - cx * sc, (y0 + y1) / 2 + cy * sc, sc).lines(polys, width=width)

def sheet1(c):
    sh = Sheet(c, 1, "GENERAL ARRANGEMENT", "4 : 5"); sh.background()
    s = 0.8
    HY, HZ, PY = P["hinge_y"], P["hinge_z"], P["pan_y"]
    # TOP VIEW (front of robot up)
    v = draw_view(c, "top", 82, 84, s)
    v.hdim(-61.2, 61.2, HL, HL + 8); v.vdim(-HL, HL, -61.2, -73)
    centreline(v, 0, -HL - 6, 0, HL + 6); centreline(v, -66, 0, 66, 0)
    view_title(c, 82, 20, "TOP VIEW", "front of robot ↑")
    # FRONT VIEW
    v = draw_view(c, "front", 82, 252, s)
    v.hdim(-61.2, 61.2, 0, -9); v.hdim(-40.5, 40.5, 4, -19, "81 hull")
    v.vdim(0, HALL, -61.2, -73); v.vdim(0, Z1, 61.2, 71)
    v.hdim(-35, 35, M.SZ1, M.SZ1 + 7, "70 screen")
    centreline(v, 0, -4, 0, M.SZ1 + 5)
    view_title(c, 82, 139, "FRONT VIEW", "")
    # RIGHT SIDE VIEW
    v = draw_view(c, "right", 200, 252, s)
    v.hdim(-HL, HL, 0, -9); v.hdim(-P["axle_y"], P["axle_y"], 16, -19, f"{2 * P['axle_y']:.0f} axle centres")
    v.hdim(M.SB, M.SF, M.SZ1, M.SZ1 + 7, "9.5")
    v.vdim(0, HZ, HY, -HL - 10, f"{HZ:.1f} tilt axis")
    centreline(v, PY, Z1 - 6, PY, M.SZ1 + 4)
    px_, py_ = v.p(PY, 104); text(c, px_ / MM - 1.5, py_ / MM, "PAN AXIS ±90°", 2.4, color=ACC, bold=True, anchor="r")
    c.set_source_rgb(*ACC); c.set_line_width(0.35)
    cx, cy = v.p(HY, HZ); r = 40 * s * MM
    c.arc(cx, cy, 1.0 * MM, 0, 2 * math.pi); c.stroke()
    c.set_dash([1.5 * MM, 1 * MM])
    for a_ in (-20, 30):
        c.move_to(cx, cy); c.line_to(cx + r * math.cos(math.radians(a_)), cy - r * math.sin(math.radians(a_))); c.stroke()
    c.set_dash([])
    c.arc(cx, cy, r * 0.92, math.radians(-30), math.radians(20)); c.stroke()
    text(c, cx / MM + 35, cy / MM - 4, "TILT", 2.5, color=ACC, bold=True)
    text(c, cx / MM + 35, cy / MM - 0.8, "−20° … +30°", 2.5, color=ACC)
    view_title(c, 200, 139, "RIGHT SIDE VIEW", "")
    # REAR VIEW
    v = draw_view(c, "rear", 322, 236, 0.6)
    v.leader(10, HALL, 365, 160, "mic mute button", 2.4)
    v.leader(22, M.SZ1, 365, 166, "2× MEMS mic ports", 2.4)
    v.leader(12.2, P["pan_z"] + 12, 365, 186, "tilt servo inside arm", 2.4)
    v.leader(-6, 30, 365, 214, "Ø28 speaker grille", 2.4)
    v.leader(16.5, 30, 365, 220, "USB-C (PD 9 V)", 2.4)
    view_title(c, 322, 148, "REAR VIEW", "scale 3 : 5")
    # ISO
    vis, _ = project(EXT, VIEWS["iso"][0], VIEWS["iso"][1])
    fit_lines(c, vis, 262, 32, 392, 128)
    view_title(c, 327, 21, "ISOMETRIC", "front-left, not to scale")
    notes = [f"OVERALL  {2 * HL:.0f} L × 122.4 W × {HALL:.1f} H mm", f"HULL     81→73 tapered, {2 * HL:.0f} long, {Z1:.0f} high",
             f"TRACKS   Ø32 over lugs, {2 * P['axle_y']:.0f} mm centres, 12 wide", "SCREEN   70 × 52 × 9.5, edge-to-edge glass",
             "NECK     front-mounted, pan ±90° + tilt −20…+30°"]
    for i, n in enumerate(notes):
        text(c, 150, 40 + i * 5, n, 2.5, mono=True, color=TXT if i == 0 else MUTED, bold=(i == 0))
    sh.title_block()

# ================================================================= SHEET 2: internal layout (1:1)
def sheet2(c):
    sh = Sheet(c, 2, "INTERNAL LAYOUT · SECTIONS A-A / B-B", "1 : 1"); sh.background()
    # SECTION A-A (cut at X = 0, looking from +X)
    cut = cq.Workplane().box(400, 400, 400).translate((-200 + 0.2, 0, 100)).val()
    parts = []
    for p in PARTS:
        if p["name"].startswith("Touch_Pad_Side"): continue
        try:
            s_ = p["shape"].intersect(cut)
            if s_.Volume() > 1e-3: parts.append(s_)
        except Exception:
            pass
    vis, _ = project(parts, (1, 0, 0), (0, 1, 0))
    v = View(c, 126, 205, 1.0); v.lines(vis, width=0.45)
    view_title(c, 126, 30, "SECTION A-A", "cut on centreline X = 0, viewed from robot's right · front →")
    L = [  # (Y, Z) anchor -> label; body/rear items on the left, head/front items on the right
        ((-10, 45.3), "AI HAT+ 2 (Hailo-10H, 8 GB)", "l"), ((-10, 33), "Pi 5 active cooler", "l"),
        ((-24, Z1 - 1), "cooling vents", "l"), ((10, 15.75), "2S 18650 pack · 7.2 V 25 Wh", "l"),
        ((-HL + 3, 30), "Ø28 speaker (rear-firing)", "l"), ((-P["axle_y"], 16), "N20 drive motor + encoder", "l"),
        ((-HL + 8, 6.8), "MAX98357A I2S amp", "l"),
        ((M.SF - 2.2, 92), "2.42\" OLED behind cover glass", "r"), ((M.SF - 4, M.CZ), "8 MP IMX219 camera", "r"),
        ((M.SB + 3.6, M.SZ1 - 2.5), "2× MEMS mics (top edge)", "r"), ((M.HY, M.HZ_), "tilt hinge · micro servo in arm", "r"),
        ((M.PY + 5, 52), "pan servo in slim pocket", "r"), ((40, 27.7), "Raspberry Pi 5 · 8 GB", "r"),
        ((HL - 1.8, 32), "front sensor board: ToF, IR, LEDs", "r"), ((47, 6.8), "cliff ToF sensors (×4)", "r"),
        ((47, 5), "pogo charge contacts", "r"),
    ]
    left = sorted([q for q in L if q[2] == "l"], key=lambda q: -q[0][1])
    right = sorted([q for q in L if q[2] == "r"], key=lambda q: -q[0][1])
    for items, side, tx in ((left, "l", 56), (right, "r", 196)):
        ys = np.linspace(66, 200, len(items))
        for ((ay, az), s_, _), ty in zip(items, ys):
            v.leader(ay, az, tx, ty, s_, 2.4, side=side)
    # SECTION B-B (cut at Z = 44, looking down)
    cut2 = cq.Workplane().box(400, 400, 200).translate((0, 0, 44 - 100)).val()
    parts = []
    for p in PARTS:
        try:
            s_ = p["shape"].intersect(cut2)
            if s_.Volume() > 1e-3: parts.append(s_)
        except Exception:
            pass
    vis, _ = project(parts, (0, 0, 1), (1, 0, 0))
    v = View(c, 330, 115, 1.0); v.lines(vis, width=0.45)
    view_title(c, 330, 30, "SECTION B-B", "cut at Z = 44 mm, viewed from above · front ↑")
    L2 = [((-10, 5), "Raspberry Pi 5 + active cooler"), ((-34.5, 10), "MotionBoard: RP2040 · DRV8833 · IMU"),
          ((35, 5), "PowerBoard: 2S BMS · charger · 5 V 5 A buck"), ((-25, -P["axle_y"]), "N20 motor + encoder"),
          ((50, P["axle_y"]), "track pod (idler sprocket below)"), ((0, HL - 2.6), "ToF / IR / LED sensor board"),
          ((-6, -HL + 4), "Ø28 speaker"), ((16.5, -HL + 2.5), "USB-C input"), ((-24.5, 41.5), "M2.5 standoffs, 58 × 49 pattern")]
    for i, ((ax, ay), s_) in enumerate(L2, 1):
        px, py = v.p(ax, ay)
        c.set_source_rgb(*ACC); c.arc(px, py, 2.1 * MM, 0, 2 * math.pi); c.fill()
        text(c, px / MM, py / MM + 1.0, str(i), 2.6, bold=True, color=BG, anchor="c")
        col, row = (i - 1) // 5, (i - 1) % 5
        lx, ly = 262 + col * 76, 200 + row * 5.6
        c.set_source_rgb(*ACC); c.arc((lx + 1.5) * MM, (ly - 0.9) * MM, 2.0 * MM, 0, 2 * math.pi); c.fill()
        text(c, lx + 1.5, ly + 0.1, str(i), 2.5, bold=True, color=BG, anchor="c")
        text(c, lx + 5, ly, s_, 2.4)
    cg = mass["cg"]
    notes = ["A-A: vertical cut on the robot's centreline.  B-B: horizontal cut just below the AI HAT.",
             "The battery sits low (Z 6-25 mm) to keep the centre of gravity low:"]
    for i, n in enumerate(notes):
        text(c, 16, 226 + i * 4.6, n, 2.4, color=MUTED)
    text(c, 16, 236, f"CG = ({cg[0]:.1f}, {cg[1]:.1f}, {cg[2]:.1f}) mm  ·  mass ≈ {mass['mass_g']:.0f} g", 2.7, bold=True, color=ACC)
    text(c, 16, 241.5, "Automated CAD checks: zero interferences; screen clear of the body for pan ±90° × tilt −20°…+30°.", 2.4, color=MUTED)
    sh.title_block()

# ================================================================= SHEET 3: renders + callouts
def place_png(c, path, x, y, w):
    img = cairo.ImageSurface.create_from_png(path)
    sc = w * MM / img.get_width()
    c.save(); c.translate(x * MM, y * MM); c.scale(sc, sc); c.set_source_surface(img, 0, 0); c.paint(); c.restore()
    c.set_source_rgb(*LINE); c.set_line_width(0.6); c.rectangle(x * MM, y * MM, w * MM, img.get_height() * sc); c.stroke()
    return sc / MM, img.get_height() * sc / MM

def sheet3(c):
    sh = Sheet(c, 3, "INDUSTRIAL DESIGN · FEATURES", "NTS"); sh.background()
    anc = json.load(open(f"{OUT}/renders/anchors.json"))
    x0, y0, w = 62, 18, 200
    k, h = place_png(c, f"{OUT}/renders/01_hero.png", x0, y0, w)
    call = [("oled", "Thin OLED face", "2.42\" OLED behind edge-to-edge glass"),
            ("camera", "8 MP camera", "IMX219 · face tracking · VLM"),
            ("shutter", "Privacy shutter", "top-edge slider covers the lens"),
            ("mic", "Dual MEMS microphones", "top edge · sound direction"),
            ("mute", "Hardware mic mute", "+ red privacy LED"),
            ("neck", "2-axis neck", "pan ±90° · tilt −20°/+30°"),
            ("vents", "Cooling vents", "Pi 5 active cooler airflow"),
            ("touch_top", "Top touch pad", "capacitive, under the shell"),
            ("ledbar", "RGB LED bar", "8× WS2812 status light"),
            ("tof", "8×8 ToF depth sensor", "VL53L5CX, 4 m, 63° FoV"),
            ("headlight", "LED headlights", "camera fill light"),
            ("obstacle", "IR obstacle sensors", "near-field, dark objects"),
            ("side_touch", "Side touch pads", "pat / stroke reactions"),
            ("track", "Rubber tracks", "N20 + encoders, zero-radius turns"),
            ("cliff", "4× cliff sensors", "VL6180X under every corner"),
            ("pogo", "Dock contacts", "pogo pins, auto-charging")]
    cxm = 800
    L = sorted([cc for cc in call if anc["hero"][cc[0]][0] < cxm], key=lambda cc: anc["hero"][cc[0]][1])
    R = sorted([cc for cc in call if anc["hero"][cc[0]][0] >= cxm], key=lambda cc: anc["hero"][cc[0]][1])
    for side, items, tx in (("l", L, 58), ("r", R, 267)):
        n = len(items); ys = np.linspace(26, 150, n) if n > 1 else [90]
        for (key, t1, t2), ty in zip(items, ys):
            ax, ay = anc["hero"][key]; px, py = x0 + ax * k, y0 + ay * k
            c.set_source_rgb(*ACC); c.arc(px * MM, py * MM, 0.8 * MM, 0, 2 * math.pi); c.fill()
            c.set_line_width(0.4); c.move_to(px * MM, py * MM)
            ex = tx + (2 if side == "l" else -2)
            c.line_to(ex * MM, ty * MM); c.line_to(tx * MM, ty * MM); c.stroke()
            if side == "l":
                text(c, tx - 1, ty + 0.4, t1, 2.7, bold=True, anchor="r"); text(c, tx - 1, ty + 3.8, t2, 2.2, color=MUTED, anchor="r")
            else:
                text(c, tx + 1, ty + 0.4, t1, 2.7, bold=True); text(c, tx + 1, ty + 3.8, t2, 2.2, color=MUTED)
    text(c, x0, y0 + h + 6, "PerceptBot D3: a desk companion with on-device AI (Raspberry Pi 5 + Hailo-10H): sees, listens, talks and drives on tracks, with no cloud required.",
         2.8, bold=True)
    # right column
    k2, h2 = place_png(c, f"{OUT}/renders/04_exploded.png", 318, 18, 88)
    text(c, 318, 18 + h2 + 4, "EXPLODED: shells, sensor board, AI HAT, tracks, neck, screen", 2.3, color=MUTED)
    k3, h3 = place_png(c, f"{OUT}/renders/03_xray.png", 318, 18 + h2 + 8, 88)
    text(c, 318, 18 + h2 + 8 + h3 + 4, "X-RAY: internal layout", 2.3, color=MUTED)
    k4, h4 = place_png(c, f"{OUT}/renders/02_rear.png", 62, 182, 82)
    text(c, 62, 182 + h4 + 4, "REAR: slim neck arm (tilt servo inside), speaker grille, USB-C", 2.3, color=MUTED)
    # palette
    pal = [("Lunar White", (0.925, 0.92, 0.905)), ("Graphite", (0.18, 0.19, 0.21)), ("Signal Orange", ACC),
           ("Smoked visor", (0.04, 0.045, 0.06)), ("Rubber", (0.06, 0.06, 0.065))]
    text(c, 152, 188, "COLOUR & MATERIAL", 3.0, bold=True)
    for i, (n, col) in enumerate(pal):
        yy = 193 + i * 7
        c.set_source_rgb(*col); c.rectangle(152 * MM, yy * MM, 9 * MM, 5 * MM); c.fill()
        c.set_source_rgb(*LINE); c.set_line_width(0.3); c.rectangle(152 * MM, yy * MM, 9 * MM, 5 * MM); c.stroke()
        text(c, 164, yy + 3.6, n, 2.5)
    mats = ["Shells: PETG or PLA+, 0.2 mm layers, 3 walls", "Visors: 1.5 mm smoked acrylic (IR-transparent)",
            "Tracks: TPU 95A print or moulded silicone", "Sprockets: PETG; brass M2 inserts", "Accent: orange PLA, multi-colour print or paint"]
    for i, m in enumerate(mats):
        text(c, 194, 193 + i * 7 + 3.6, m, 2.4, color=MUTED)
    sh.title_block()

# ================================================================= SHEET 4: specification
def table(c, x, y, cols, rows, size=2.35, head=True, lh=4.4):
    c.set_line_width(0.3)
    yy = y
    for r_i, row in enumerate(rows):
        xx = x
        for (w, txt) in zip(cols, row):
            text(c, xx, yy, txt, size, bold=(head and r_i == 0), color=(ACC if head and r_i == 0 else TXT if (xx == x) else MUTED))
            xx += w
        if head and r_i == 0:
            c.set_source_rgb(*DIM); c.move_to(x * MM, (yy + 1.4) * MM); c.line_to((x + sum(cols)) * MM, (yy + 1.4) * MM); c.stroke()
        yy += lh
    return yy

def sheet4(c):
    sh = Sheet(c, 4, "SPECIFICATION · COMPUTE · POWER · BOM", "NTS"); sh.background()
    text(c, 16, 22, "KEY SPECIFICATIONS", 3.4, bold=True)
    spec = [("Size", f"{2 * HL:.0f} L × 122.4 W × {HALL:.1f} H mm (LOOI L-01: 110 × 98 × 110)"),
            ("Mass", f"≈ {mass['mass_g']:.0f} g calculated (LOOI: 400 g)"),
            ("Drive", "twin rubber tracks, 2× N20 150 rpm + 12 CPR encoders"),
            ("Speed", "≈ 0.24 m/s top, zero-radius turns"),
            ("Neck", "pan ±90° + tilt −20°…+30°, 2 micro digital servos"),
            ("Battery", "2S 18650 (7.2 V, ≈25 Wh), BMS, dock + USB-C PD"),
            ("Runtime", "≈ 3 h companion idle · ≈ 1.5 h continuous AI chat"),
            ("Screen", "70 × 52 × 9.5 mm; 2.42\" OLED 128×64 behind cover glass"),
            ("Audio", "2× I2S MEMS mics (44 mm apart), 28 mm 2 W speaker"),
            ("Vision", "8 MP IMX219 spy camera (8.5 mm module), CSI")]
    yy = 28
    for k_, v_ in spec:
        text(c, 16, yy, k_, 2.5, bold=True); text(c, 36, yy, v_, 2.4, color=MUTED); yy += 4.6

    text(c, 16, yy + 5, "ON-DEVICE AI (NO CLOUD)", 3.4, bold=True); yy += 11
    ai = [("Brain", "Raspberry Pi 5, 8 GB (16 GB option), active cooler"),
          ("NPU", "AI HAT+ 2: Hailo-10H 40 TOPS INT4 + 8 GB RAM"),
          ("LLM", "Gemma 3 1B / Llama 3.2 1B / Qwen2.5 1.5B, Q4"),
          ("", "llama.cpp on the Pi CPU ≈ 10-11 tokens/s"),
          ("Vision", "YOLO face/person/hand on Hailo (>30 fps), VLM option"),
          ("Speech", "openWakeWord → whisper.cpp (base.en) → LLM → Piper TTS"),
          ("Echo", "WebRTC AEC so it can hear you while it talks"),
          ("Real-time", "RP2040 MCU: motor PID, cliff/ToF safety veto, IMU")]
    for k_, v_ in ai:
        text(c, 16, yy, k_, 2.5, bold=True); text(c, 36, yy, v_, 2.4, color=MUTED); yy += 4.6
    wrap(c, 16, yy + 3, "Why the split: benchmarks show the Pi 5 CPU decodes 1-1.5B LLMs at about 10 tok/s, often faster than the Hailo-10H, "
         "so the LLM runs on the CPU and the NPU takes vision. The MCU keeps safety independent of Linux.", 2.3, 105, color=MUTED)

    # power budget
    x2 = 140
    text(c, x2, 22, "POWER BUDGET (5 V rail via 90 % buck)", 3.4, bold=True)
    rows = [("Load", "Idle (W)", "AI chat (W)"), ("Raspberry Pi 5", "3.5", "8.0"), ("AI HAT+ 2 (Hailo-10H)", "1.5", "2.5"),
            ("Camera + OLED", "0.4", "0.5"), ("Audio (amp, mics)", "0.2", "0.8"), ("Motors + servos (avg)", "0.4", "1.0"),
            ("MCU, sensors, LEDs", "0.5", "0.6"), ("Total at battery", "7.2", "14.9"), ("Runtime (21 Wh usable)", "≈ 2.9 h", "≈ 1.4 h")]
    table(c, x2, 28, (60, 24, 24), rows)
    wrap(c, x2, 72, "LOOI quotes 5 h, but it uses your phone and the cloud for its AI. D3 runs everything locally, so it autonomously "
         "docks to recharge (pogo contacts) when the battery gets low.", 2.3, 105, color=MUTED)

    # sensors vs LOOI
    text(c, x2, 92, "SENSOR SUITE vs LOOI", 3.4, bold=True)
    rows = [("D3 sensor", "LOOI equivalent", "Use"), ("VL53L5CX 8×8 ToF", "3D ToF", "obstacles, depth"),
            ("2× VCNL4040 IR", "obstacle sensors", "near / dark objects"), ("4× VL6180X ToF", "cliff sensors", "desk-edge safety"),
            ("4× capacitive pads", "front + side touch", "pat, stroke, poke"), ("ICM-42688 IMU", "IMU", "pick-up, tilt, bumps"),
            ("2× N20 encoders", "-", "odometry, stall detect"), ("IMX219 8 MP camera", "phone camera", "faces, objects, VLM"),
            ("2× MEMS mics", "phone mics", "voice, sound direction"), ("RGB bar + headlights", "RGB bar + lights", "status, fill light")]
    table(c, x2, 98, (38, 32, 36), rows, size=2.25, lh=4.3)

    # BOM
    x3 = 262
    text(c, x3, 22, "BILL OF MATERIALS (electronics)", 3.4, bold=True)
    rows = [("Item", "Qty", "Interface"), ("Raspberry Pi 5 8 GB + Active Cooler", "1", "-"),
            ("Raspberry Pi AI HAT+ 2", "1", "PCIe"), ("RP2040 module (e.g. RP2040-Zero)", "1", "UART"),
            ("DRV8833 dual motor driver", "1", "PWM"), ("N20 6 V 150 rpm + encoder", "2", "PWM / QEI"),
            ("Micro digital servo (ES9051 class)", "2", "PWM"), ("2.42\" OLED panel SSD1309 + FPC", "1", "SPI"),
            ("IMX219 8 MP spy camera", "1", "CSI"), ("ICS-43434 / INMP441 mic", "2", "I2S"),
            ("MAX98357A amp + 28 mm 2 W speaker", "1", "I2S"), ("VL53L5CX ToF 8×8", "1", "I2C"),
            ("VL6180X ToF (cliff)", "4", "I2C+XSHUT"), ("VCNL4040 IR proximity", "2", "I2C mux"),
            ("ICM-42688-P IMU", "1", "SPI"), ("MPR121 touch (4 pads)", "1", "I2C"),
            ("WS2812B-2020 LEDs", "8", "1-wire"), ("18650 3500 mAh cell", "2", "-"),
            ("2S BMS + 2S charger (USB-C PD)", "1", "-"), ("5 V 5 A buck (Pi 5 rated)", "1", "-"),
            ("Pogo pins + dock pads", "2", "-"), ("M2/M2.5 inserts, screws", "set", "-")]
    yy = table(c, x3, 28, (90, 12, 26), rows, size=2.2, lh=4.15)
    text(c, x3, yy + 2, "Prices are left for M2 (costing) to fill in from current suppliers.", 2.2, color=MUTED)

    # files
    text(c, 16, 150, "DELIVERED FILES & HOW TO USE THEM", 3.4, bold=True)
    files = [("PerceptBot_D3.step", f"Fusion 360: Upload/Open. {len(PARTS)} named components in 6 groups (Body, Electronics, Track_L/R, Neck_Pan > Head), mm, colours."),
             ("PerceptBot_D3.fbx", "Unity: drag into Assets. 1 unit = 1 m, +Y up, +Z forward, zero rotations. Sprocket_* spin about local X; Neck_Pan turns about local Y (look around); Head_Tilt nods about local X."),
             ("PerceptBot_D3.glb", "glTF 2.0 for Unity glTFast, three.js, Blender, web viewers. Same hierarchy and pivots."),
             ("PerceptBot_D3.obj/.mtl", "Universal fallback (no hierarchy)."),
             ("PerceptBot_D3.blend", "Blender scene with materials, pivots and the head-tilt empty."),
             ("STL_print/*.stl", f"{sum(p['printable'] for p in PARTS)} printable parts (hull, pods, sprockets, neck, screen shell, shutter) at 1:1 in mm."),
             ("renders/*.png", "hero, rear, x-ray and exploded product renders.")]
    yy = 156
    for f_, d_ in files:
        text(c, 16, yy, f_, 2.4, bold=True, mono=True)
        yy = wrap(c, 62, yy, d_, 2.3, 170, color=MUTED) + 0.8
    text(c, 16, yy + 4, "UNITY SIMULATION NOTE", 3.0, bold=True, color=ACC)
    wrap(c, 16, yy + 9, "Simulate each track as two driven wheels (ArticulationBody revolute joints on the Sprocket_* pivots, "
         f"radius 16 mm, {2 * P['axle_y']:.0f} mm apart) and scroll a texture on Track_Belt_* for the visual. Set the root mass to "
         f"{mass['mass_g'] / 1000:.2f} kg with the centre of mass at ({mass['cg'][0]/1000:.3f}, {mass['cg'][2]/1000:.3f}, {mass['cg'][1]/1000:.3f}) m in Unity axes.", 2.3, 205, color=MUTED)
    sh.title_block()

# ================================================================= main
if __name__ == "__main__":
    pdf = cairo.PDFSurface(f"{OUT}/PerceptBot_D3_Blueprint.pdf", W, H)
    c = cairo.Context(pdf)
    for i, fn in enumerate((sheet1, sheet2, sheet3, sheet4), 1):
        fn(c); c.show_page()
        # PNG preview of each sheet
        png = cairo.ImageSurface(cairo.FORMAT_RGB24, int(W * 2), int(H * 2))
        cc = cairo.Context(png); cc.scale(2, 2); fn(cc); png.write_to_png(f"{OUT}/blueprint_sheet{i}.png")
        print("sheet", i)
    pdf.finish()
