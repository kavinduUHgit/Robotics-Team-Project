// Environment part of the DeskBuddy scene builder.
// Conventions: 1 unit = 1 m. Desk centred at the origin, top surface at y = 0.75.
// +X right, +Z back of the desk (wall), -Z the person's side.
//
// Prop layout: the positions in the brief were adjusted where props overlapped or left gaps of
// 0.10-0.15 m (wide enough for the 0.10 m robot to enter, too narrow to pass or turn). At robot height
// (< 7 cm above the desk) separate obstacles are now either >= 0.15 m apart or < 0.10 m (the robot
// cannot enter, so they act as one cluster). See PropLayout below.
using System.Collections.Generic;
using DeskBuddy.Testing;
using DeskBuddy.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using CameraSwitcher = DeskBuddy.UI.CameraSwitcher;
using Object = UnityEngine.Object;

namespace DeskBuddy.EditorTools
{
    public static partial class DeskBuddySceneBuilder
    {
        // Prop positions on the desk top (x, z) in metres, plus yaw in degrees.
        static class PropLayout
        {
            public static readonly Vector3 Monitor   = new Vector3( 0.00f, 0.25f,  0f);
            public static readonly Vector3 Keyboard  = new Vector3( 0.00f, -0.255f, 0f);  // brief: (0.05,-0.05) -> front edge, keeps the middle clear
            public static readonly Vector3 MousePad  = new Vector3( 0.42f, -0.24f, 0f);  // brief: (0.42,-0.05) -> moved with the keyboard
            public static readonly Vector3 Mug       = new Vector3( 0.39f, 0.22f,  0f);  // brief: (0.42,0.20) overlapped the dock -> clustered beside it
            public static readonly Vector3 Laptop    = new Vector3(-0.54f, 0.235f, 0f); // brief: (-0.45,0.22) -> on top of the book stack ("stacked")
            public static readonly Vector3 Books     = new Vector3(-0.54f, 0.235f, 0f);  // brief: (-0.60,0.20) hung off the desk edge
            public static readonly Vector3 Lamp      = new Vector3(-0.62f, 0.00f,  0f);
            public static readonly Vector3 Plant     = new Vector3(-0.315f, 0.285f, 0f);  // brief: (-0.25,0.26) -> clustered beside the laptop/books
            public static readonly Vector3 Notebook  = new Vector3(-0.47f, -0.22f, 12f); // brief: (-0.25,-0.18) overlapped the keyboard
            public static readonly Vector3 Phone     = new Vector3( 0.23f, 0.00f,  0f);  // brief: (0.28,-0.22) overlapped the keyboard
            public static readonly Vector3 PenCup    = new Vector3( 0.29f, 0.27f,  0f);  // brief: (0.25,0.27) -> 0.15 m from the monitor base
            public static readonly Vector3 Paper     = new Vector3( 0.00f, 0.06f, -8f);  // brief: (0.10,-0.25) was under the keyboard
            public static readonly Vector3 PaperBall = new Vector3(-0.30f, -0.02f, 0f);
            public static readonly Vector3 Eraser    = new Vector3( 0.12f, -0.10f, 20f);
            public static readonly Vector3 Dock      = new Vector3( 0.56f, 0.22f, 180f); // facing -Z
        }

        // ================================================================== entry
        static void BuildEnvironment()
        {
            DeleteRoot("Environment");
            DeleteRoot("Cameras");
            DeleteRoot("Systems");

            var env = new GameObject("Environment");
            var room = DBGeo.Empty("Room", env.transform, Vector3.zero);
            var desk = DBGeo.Empty("Desk", env.transform, Vector3.zero);
            var props = DBGeo.Empty("Props", env.transform, Vector3.zero);
            var lighting = DBGeo.Empty("Lighting", env.transform, Vector3.zero);

            BuildRoom(room.transform);
            BuildChair(room.transform);
            BuildDesk(desk.transform);
            var dock = BuildDock(env.transform);
            dock.transform.SetSiblingIndex(3);
            lighting.transform.SetAsLastSibling();
            var propGroups = BuildProps(props.transform);
            BuildLighting(lighting.transform);

            // layers / tags / static flags
            DBGeo.SetLayerRecursive(env, LayerEnv);
            DBGeo.SetTagRecursive(desk, "Desk");
            foreach (var p in propGroups) DBGeo.SetTagRecursive(p, "Obstacle");
            DBGeo.SetTagRecursive(dock, "Dock");
            var trig = dock.transform.Find("DockTrigger");
            if (trig) trig.gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
            MarkStatic(room); MarkStatic(desk); MarkStatic(props); MarkStatic(dock);

            // prefabs: one per prop group, plus the dock
            foreach (var p in propGroups) SavePrefab(p, "Prop_" + p.name);
            SavePrefab(dock, "Dock");

            BuildCameras();
            BuildSystems();
            // bake now: URP errors on a Baked probe that has no texture
            BakeReflectionProbes();
        }

        // ================================================================== room
        static void BuildRoom(Transform room)
        {
            var plaster = M("M_Wall_Plaster");
            GameObject Slab(string n, Vector3 c, Vector3 s, Material m, bool collider = true, float bevel = 0f)
            {
                var go = DBGeo.Part(n, room, DBGeo.BevelBox(s, bevel), m, c);
                if (collider) DBGeo.Box(go, Vector3.zero, s);
                return go;
            }

            Slab("Floor", new Vector3(0f, -0.01f, 0f), new Vector3(4f, 0.02f, 4f), M("M_Floor_Laminate"));

            const float H = 2.6f, wt = 0.1f;
            // back wall: interior face at z = 0.6
            Slab("Wall_Back", new Vector3(0f, H / 2f, 0.6f + wt / 2f), new Vector3(3.2f, H, wt), plaster);
            // right wall: interior face at x = 1.5
            Slab("Wall_Right", new Vector3(1.5f + wt / 2f, H / 2f, -0.7f), new Vector3(wt, H, 2.6f), plaster);
            // left wall (x = -1.5) with the window opening: z -0.6..0.6, y 0.9..2.0
            float wx = -1.5f - wt / 2f, z0 = -0.6f, z1 = 0.6f, y0 = 0.9f, y1 = 2.0f;
            Slab("Wall_Left_Front", new Vector3(wx, H / 2f, (-2f + z0) / 2f), new Vector3(wt, H, z0 + 2f), plaster);
            Slab("Wall_Left_BelowWindow", new Vector3(wx, y0 / 2f, 0f), new Vector3(wt, y0, z1 - z0), plaster);
            Slab("Wall_Left_AboveWindow", new Vector3(wx, (y1 + H) / 2f, 0f), new Vector3(wt, H - y1, z1 - z0), plaster);

            // skirting boards (10 cm)
            var sk = M("M_Skirting");
            Slab("Skirting_Back", new Vector3(0f, 0.05f, 0.6f - 0.006f), new Vector3(3.0f, 0.1f, 0.012f), sk, false, 0.002f);
            Slab("Skirting_Left", new Vector3(-1.5f + 0.006f, 0.05f, -0.7f), new Vector3(0.012f, 0.1f, 2.6f), sk, false, 0.002f);
            Slab("Skirting_Right", new Vector3(1.5f - 0.006f, 0.05f, -0.7f), new Vector3(0.012f, 0.1f, 2.6f), sk, false, 0.002f);

            // window: frame, mullion, glass, sill
            var win = DBGeo.Empty("Window", room, Vector3.zero).transform;
            var fm = M("M_Window_Frame");
            float ym = (y0 + y1) / 2f;
            void Frame(string n, Vector3 c, Vector3 s) => DBGeo.Part(n, win, DBGeo.BevelBox(s, 0.003f), fm, c);
            Frame("Frame_Top", new Vector3(wx, y1 - 0.03f, 0f), new Vector3(0.07f, 0.06f, z1 - z0));
            Frame("Frame_Bottom", new Vector3(wx, y0 + 0.03f, 0f), new Vector3(0.07f, 0.06f, z1 - z0));
            Frame("Frame_Front", new Vector3(wx, ym, z0 + 0.03f), new Vector3(0.07f, y1 - y0, 0.06f));
            Frame("Frame_Back", new Vector3(wx, ym, z1 - 0.03f), new Vector3(0.07f, y1 - y0, 0.06f));
            Frame("Frame_Mullion", new Vector3(wx, ym, 0f), new Vector3(0.06f, y1 - y0 - 0.1f, 0.05f));
            var glass = DBGeo.Part("Glass", win, DBGeo.BevelBox(new Vector3(0.006f, y1 - y0 - 0.1f, z1 - z0 - 0.1f), 0f),
                M("M_Window_Glass"), new Vector3(wx, ym, 0f));
            DBGeo.NoShadows(glass);
            Frame("Sill", new Vector3(-1.5f + 0.06f, y0 - 0.0125f, 0f), new Vector3(0.16f, 0.025f, z1 - z0 + 0.12f));

            // No visible ceiling. This shadow-only plane stops sunlight coming in over the left wall.
            var ceil = DBGeo.Part("Ceiling_ShadowOnly", room, DBGeo.BevelBox(new Vector3(3.2f, 0.05f, 2.7f), 0f), plaster,
                new Vector3(0f, H + 0.025f, -0.7f));
            ceil.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        }

        // ================================================================== desk
        static void BuildDesk(Transform desk)
        {
            var steel = M("M_Desk_Legs");
            // top: 1.4 x 0.7 x 0.03, top surface exactly at 0.75, 3 mm bevel
            var top = DBGeo.Part("DeskTop", desk, DBGeo.BevelBox(new Vector3(1.4f, 0.03f, 0.7f), 0.003f), M("M_Oak_Desk"),
                new Vector3(0f, DT - 0.015f, 0f));
            DBGeo.Box(top, Vector3.zero, new Vector3(1.4f, 0.03f, 0.7f), PM("PM_Wood_Desk"));

            // legs 0.05 x 0.05, outer faces inset 0.05 from the top's edges, on 10 mm rubber feet
            float legH = DT - 0.03f - 0.01f;
            for (int i = 0; i < 4; i++)
            {
                float x = (i % 2 == 0 ? -1f : 1f) * (0.7f - 0.05f - 0.025f);
                float z = (i < 2 ? -1f : 1f) * (0.35f - 0.05f - 0.025f);
                var leg = DBGeo.Part($"Leg_{i}", desk, DBGeo.BevelBox(new Vector3(0.05f, legH, 0.05f), 0.002f), steel,
                    new Vector3(x, 0.01f + legH / 2f, z));
                DBGeo.Box(leg, Vector3.zero, new Vector3(0.05f, legH, 0.05f));
                DBGeo.Part($"Foot_{i}", desk, DBGeo.BevelBox(new Vector3(0.056f, 0.01f, 0.056f), 0.002f), M("M_Rubber_Feet"),
                    new Vector3(x, 0.005f, z));
            }
            // steel frame under the top (side rails + back rail)
            float ry = DT - 0.03f - 0.02f;
            DBGeo.Part("Rail_Left", desk, DBGeo.BevelBox(new Vector3(0.03f, 0.04f, 0.5f), 0.002f), steel, new Vector3(-0.625f, ry, 0f));
            DBGeo.Part("Rail_Right", desk, DBGeo.BevelBox(new Vector3(0.03f, 0.04f, 0.5f), 0.002f), steel, new Vector3(0.625f, ry, 0f));
            DBGeo.Part("Rail_Back", desk, DBGeo.BevelBox(new Vector3(1.2f, 0.04f, 0.03f), 0.002f), steel, new Vector3(0f, ry, 0.275f));

            // cable tray (thin steel U) hanging under the back of the top
            var tray = DBGeo.Empty("CableTray", desk, new Vector3(0f, DT - 0.03f - 0.075f, 0.2f)).transform;
            DBGeo.Part("Tray_Bottom", tray, DBGeo.BevelBox(new Vector3(1.0f, 0.002f, 0.1f), 0f), steel, new Vector3(0f, -0.03f, 0f));
            DBGeo.Part("Tray_Front", tray, DBGeo.BevelBox(new Vector3(1.0f, 0.05f, 0.002f), 0f), steel, new Vector3(0f, -0.006f, -0.05f));
            DBGeo.Part("Tray_Back", tray, DBGeo.BevelBox(new Vector3(1.0f, 0.06f, 0.002f), 0f), steel, new Vector3(0f, -0.001f, 0.05f));
            for (int i = 0; i < 2; i++)
                DBGeo.Part($"Tray_Hanger_{i}", tray, DBGeo.BevelBox(new Vector3(0.02f, 0.045f, 0.002f), 0f), steel,
                    new Vector3(i == 0 ? -0.45f : 0.45f, 0.052f, 0.05f));
        }

        // ================================================================== chair
        static void BuildChair(Transform room)
        {
            var chair = DBGeo.Empty("Chair", room, new Vector3(0f, 0f, -0.62f), new Vector3(0f, 4f, 0f)).transform;
            var black = M("M_Plastic_Black_Matte");
            // 5-star base with casters
            for (int i = 0; i < 5; i++)
            {
                var rot = Quaternion.Euler(0f, i * 72f, 0f);
                var arm = DBGeo.Part($"BaseArm_{i}", chair, DBGeo.BevelBox(new Vector3(0.05f, 0.03f, 0.3f), 0.006f), black,
                    rot * new Vector3(0f, 0.075f, 0.15f), new Vector3(-6f, i * 72f, 0f));
                DBGeo.Box(arm, Vector3.zero, new Vector3(0.05f, 0.03f, 0.3f));
                var caster = DBGeo.Part($"Caster_{i}", chair, DBGeo.Primitive(PrimitiveType.Sphere), black,
                    rot * new Vector3(0f, 0.025f, 0.3f), Vector3.zero, Vector3.one * 0.05f);
                DBGeo.Sphere(caster, Vector3.zero, 0.5f);
            }
            var hub = DBGeo.Part("Hub", chair, DBGeo.Cylinder(0.05f, 0.06f), black, new Vector3(0f, 0.09f, 0f));
            DBGeo.Capsule(hub, Vector3.zero, 0.05f, 0.1f, 1);
            var lift = DBGeo.Part("GasLift", chair, DBGeo.Cylinder(0.022f, 0.3f), M("M_Aluminium_Brushed"), new Vector3(0f, 0.27f, 0f));
            DBGeo.Capsule(lift, Vector3.zero, 0.022f, 0.3f, 1);
            DBGeo.Part("SeatPan", chair, DBGeo.BevelBox(new Vector3(0.42f, 0.025f, 0.4f), 0.006f), black, new Vector3(0f, 0.43f, 0f));
            var seat = DBGeo.Part("Seat", chair, DBGeo.BevelBox(new Vector3(0.5f, 0.07f, 0.48f), 0.02f), M("M_Mousepad_Fabric"),
                new Vector3(0f, 0.475f, 0.01f));
            DBGeo.Box(seat, Vector3.zero, new Vector3(0.5f, 0.07f, 0.48f));
            DBGeo.Part("BackSupport", chair, DBGeo.BevelBox(new Vector3(0.06f, 0.32f, 0.03f), 0.006f), black,
                new Vector3(0f, 0.6f, -0.27f), new Vector3(-8f, 0f, 0f));
            var back = DBGeo.Part("Backrest", chair, DBGeo.BevelBox(new Vector3(0.46f, 0.5f, 0.06f), 0.02f), M("M_Mousepad_Fabric"),
                new Vector3(0f, 0.82f, -0.29f), new Vector3(-8f, 0f, 0f));
            DBGeo.Box(back, Vector3.zero, new Vector3(0.46f, 0.5f, 0.06f));
        }

        // ================================================================== props
        static GameObject PropRoot(string name, Transform parent, Vector3 layout)
        {
            return DBGeo.Empty(name, parent, new Vector3(layout.x, DT, layout.y), new Vector3(0f, layout.z, 0f));
        }

        static List<GameObject> BuildProps(Transform props)
        {
            var list = new List<GameObject>
            {
                BuildMonitor(props), BuildKeyboard(props), BuildMouseSet(props), BuildMug(props),
                BuildBooks(props), BuildLaptop(props), BuildLamp(props), BuildPlant(props),
                BuildNotebook(props), BuildPhone(props), BuildPenCup(props), BuildPaper(props),
                BuildPaperBall(props), BuildEraser(props), BuildCable(props)
            };
            return list;
        }

        static GameObject BuildMonitor(Transform parent)
        {
            var g = PropRoot("Monitor", parent, PropLayout.Monitor);
            var t = g.transform;
            var alu = M("M_Aluminium_Brushed");
            var baseGo = DBGeo.Part("Stand_Base", t, DBGeo.RoundedSlab(0.2f, 0.008f, 0.15f, 0.025f), alu, new Vector3(0f, 0.004f, 0.01f));
            DBGeo.Box(baseGo, Vector3.zero, new Vector3(0.2f, 0.008f, 0.15f), PM("PM_Plastic"));
            var neck = DBGeo.Part("Stand_Neck", t, DBGeo.BevelBox(new Vector3(0.05f, 0.24f, 0.016f), 0.003f), alu,
                new Vector3(0f, 0.125f, 0.055f), new Vector3(8f, 0f, 0f));
            DBGeo.Box(neck, Vector3.zero, new Vector3(0.05f, 0.24f, 0.016f));
            DBGeo.Part("Stand_Bracket", t, DBGeo.BevelBox(new Vector3(0.09f, 0.07f, 0.09f), 0.004f), alu, new Vector3(0f, 0.262f, 0.02f));
            // screen: 0.55 x 0.33 with a 1 cm bezel, bottom of the screen 0.12 m above the desk
            float sy = 0.12f + 0.165f;
            var panel = DBGeo.Part("Panel", t, DBGeo.BevelBox(new Vector3(0.57f, 0.35f, 0.018f), 0.003f), M("M_Plastic_Black_Matte"),
                new Vector3(0f, sy, -0.035f));
            DBGeo.Box(panel, Vector3.zero, new Vector3(0.57f, 0.35f, 0.018f));
            var scr = DBGeo.Part("Screen", t, DBGeo.Primitive(PrimitiveType.Quad), M("M_Screen_On"),
                new Vector3(0f, sy, -0.0445f), Vector3.zero, new Vector3(0.55f, 0.33f, 1f));
            DBGeo.NoShadows(scr);
            var glow = DBGeo.Empty("ScreenGlow", t, new Vector3(0f, sy - 0.02f, -0.16f));
            var l = glow.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = DeskBuddyMaterials.HexC("#CFE0FF");
            l.intensity = 0.35f;
            l.range = 0.7f;
            l.shadows = LightShadows.None;
            l.lightmapBakeType = LightmapBakeType.Realtime;
            return g;
        }

        static GameObject BuildKeyboard(Transform parent)
        {
            var g = PropRoot("Keyboard", parent, PropLayout.Keyboard);
            // tilted 3 deg (back edge higher), pivot on the front bottom edge
            var body = DBGeo.Empty("Body", g.transform, new Vector3(0f, 0.0124f, 0f), new Vector3(-3f, 0f, 0f)).transform;
            DBGeo.Part("Case", body, DBGeo.BevelBox(new Vector3(0.44f, 0.018f, 0.13f), 0.003f), M("M_Plastic_Black_Matte"), Vector3.zero);
            DBGeo.Box(body.gameObject, new Vector3(0f, 0.004f, 0f), new Vector3(0.44f, 0.026f, 0.13f), PM("PM_Plastic"));
            for (int i = 0; i < 2; i++)
                DBGeo.Part($"Foot_{i}", g.transform, DBGeo.BevelBox(new Vector3(0.03f, 0.007f, 0.012f), 0.001f), M("M_Rubber_Feet"),
                    new Vector3(i == 0 ? -0.19f : 0.19f, 0.0035f, 0.05f));

            // key layout in key units (u); negative = gap. Main block + nav cluster = 87 keys.
            const float u = 0.0185f, gap = 0.003f;
            var rows = new List<float[]>
            {
                new[] { 1f, -1f, 1, 1, 1, 1, -0.5f, 1, 1, 1, 1, -0.5f, 1, 1, 1, 1, -0.5f, 1, 1, 1 },
                new[] { 1f, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 2, -0.5f, 1, 1, 1 },
                new[] { 1.5f, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1.5f, -0.5f, 1, 1, 1 },
                new[] { 1.75f, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 2.25f },
                new[] { 2.25f, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 2.75f, -1.5f, 1 },
                new[] { 1.25f, 1.25f, 1.25f, 6.25f, 1.25f, 1.25f, 1.25f, 1.25f, -0.5f, 1, 1, 1 },
            };
            var caps = new List<Matrix4x4>();
            float totalW = 18.5f * u;
            float depth = 6.25f * u;
            var cap = new Vector3(u - gap, 0.008f, u - gap);
            for (int r = 0; r < rows.Count; r++)
            {
                float z = depth / 2f - u / 2f - (r == 0 ? 0f : (r + 0.25f) * u);
                float x = -totalW / 2f;
                foreach (var w in rows[r])
                {
                    if (w < 0f) { x += -w * u; continue; }
                    float cx = x + w * u / 2f;
                    var s = new Vector3((w * u - gap) / cap.x, 1f, 1f);
                    caps.Add(Matrix4x4.TRS(new Vector3(cx, 0.0125f, z - 0.002f), Quaternion.identity, s));
                    x += w * u;
                }
            }
            var mesh = DBGeo.CombinedKeycaps(caps, cap, 0.0015f, "Full87");
            DBGeo.Part($"Keycaps_{caps.Count}", body, mesh, M("M_Keycap_Grey"), Vector3.zero);
            return g;
        }

        static GameObject BuildMouseSet(Transform parent)
        {
            var g = PropRoot("MouseAndPad", parent, PropLayout.MousePad);
            var pad = DBGeo.Part("MousePad", g.transform, DBGeo.RoundedSlab(0.25f, 0.003f, 0.21f, 0.012f), M("M_Mousepad_Fabric"),
                new Vector3(0f, 0.0015f, 0f));
            DBGeo.Box(pad, Vector3.zero, new Vector3(0.25f, 0.003f, 0.21f), PM("PM_Plastic"));
            var mouse = DBGeo.Empty("Mouse", g.transform, new Vector3(0.01f, 0.003f, 0.01f), new Vector3(0f, -6f, 0f));
            // rounded shell: squashed sphere, only the top dome shows above the pad (0.04 m tall)
            DBGeo.Part("Shell", mouse.transform, DBGeo.Primitive(PrimitiveType.Sphere), M("M_Plastic_Black_Matte"), Vector3.zero,
                Vector3.zero, new Vector3(0.065f, 0.074f, 0.12f));
            DBGeo.Part("ScrollWheel", mouse.transform, DBGeo.Cylinder(0.006f, 0.005f, 20), M("M_Keycap_Grey"),
                new Vector3(0f, 0.036f, 0.03f), new Vector3(0f, 0f, 90f));
            DBGeo.Box(mouse, new Vector3(0f, 0.0185f, 0f), new Vector3(0.062f, 0.037f, 0.115f), PM("PM_Plastic"));
            return g;
        }

        static GameObject BuildMug(Transform parent)
        {
            var g = PropRoot("CoffeeMug", parent, PropLayout.Mug);
            var t = g.transform;
            const float r = 0.04f, h = 0.095f, wall = 0.004f;
            DBGeo.PartMulti("Body", t, DBGeo.Pipe(r, h, wall, 48, 1f, 1f, true),
                new[] { M("M_Ceramic_Mug"), M("M_Ceramic_Mug_Inside") }, new Vector3(0f, h / 2f, 0f));
            DBGeo.Part("Bottom", t, DBGeo.Cylinder(r - wall + 0.0005f, 0.008f, 48), M("M_Ceramic_Mug_Inside"), new Vector3(0f, 0.004f, 0f));
            DBGeo.Part("Coffee", t, DBGeo.Cylinder(r - wall + 0.0002f, 0.002f, 48), M("M_Coffee"), new Vector3(0f, h - 0.015f - 0.001f, 0f));
            // handle: ProBuilder torus (220 deg arc) facing +X
            const float major = 0.022f, tube = 0.0055f, arc = 220f;
            float cx = r + major * -Mathf.Cos(arc * 0.5f * Mathf.Deg2Rad) - 0.002f;
            DBGeo.Part("Handle", t, DBGeo.HandleTorus(major, tube, arc), M("M_Ceramic_Mug"), new Vector3(cx, 0.05f, 0f));
            DBGeo.Capsule(g, new Vector3(0f, h / 2f, 0f), r, h, 1, PM("PM_Ceramic"));
            DBGeo.Box(g, new Vector3(cx + major * 0.55f, 0.05f, 0f), new Vector3(major * 1.1f, (major + tube) * 2f, tube * 2f), PM("PM_Ceramic"));
            return g;
        }

        static GameObject BuildBooks(Transform parent)
        {
            var g = PropRoot("BookStack", parent, PropLayout.Books);
            var specs = new[]
            {
                (size: new Vector3(0.24f, 0.030f, 0.17f), mat: "M_Book_1", yaw: 2f, off: new Vector2(0.000f, 0.000f)),
                (size: new Vector3(0.23f, 0.028f, 0.16f), mat: "M_Book_2", yaw: -4f, off: new Vector2(0.006f, -0.004f)),
                (size: new Vector3(0.22f, 0.026f, 0.155f), mat: "M_Book_3", yaw: 5f, off: new Vector2(-0.004f, 0.005f)),
            };
            float y = 0f;
            for (int i = 0; i < specs.Length; i++)
            {
                var s = specs[i];
                var b = DBGeo.Empty($"Book_{i + 1}", g.transform, new Vector3(s.off.x, y, s.off.y), new Vector3(0f, s.yaw, 0f)).transform;
                var cover = M(s.mat);
                const float c = 0.0025f;
                DBGeo.Part("Cover_Bottom", b, DBGeo.BevelBox(new Vector3(s.size.x, c, s.size.z), 0.0008f), cover, new Vector3(0f, c / 2f, 0f));
                DBGeo.Part("Cover_Top", b, DBGeo.BevelBox(new Vector3(s.size.x, c, s.size.z), 0.0008f), cover, new Vector3(0f, s.size.y - c / 2f, 0f));
                // spine faces the person (-Z)
                DBGeo.Part("Spine", b, DBGeo.BevelBox(new Vector3(s.size.x, s.size.y, 0.004f), 0.001f), cover,
                    new Vector3(0f, s.size.y / 2f, -s.size.z / 2f + 0.002f));
                DBGeo.Part("Pages", b, DBGeo.BevelBox(new Vector3(s.size.x - 0.006f, s.size.y - 2f * c, s.size.z - 0.007f), 0.0005f),
                    M("M_Book_Pages"), new Vector3(0f, s.size.y / 2f, 0.0005f));
                DBGeo.Box(b.gameObject, new Vector3(0f, s.size.y / 2f, 0f), s.size, PM("PM_Paper"));
                y += s.size.y;
            }
            return g;
        }

        static float BookStackHeight => 0.030f + 0.028f + 0.026f;

        static GameObject BuildLaptop(Transform parent)
        {
            var g = PropRoot("Laptop", parent, PropLayout.Laptop);
            g.transform.localPosition += Vector3.up * BookStackHeight; // closed laptop lying on the book stack
            var alu = M("M_Aluminium_Brushed");
            DBGeo.Part("Base", g.transform, DBGeo.BevelBox(new Vector3(0.31f, 0.0095f, 0.22f), 0.002f), alu, new Vector3(0f, 0.00475f, 0f));
            DBGeo.Part("Seam", g.transform, DBGeo.BevelBox(new Vector3(0.305f, 0.0012f, 0.214f), 0f), M("M_Plastic_Black_Matte"),
                new Vector3(0f, 0.0098f, 0f));
            DBGeo.Part("Lid", g.transform, DBGeo.BevelBox(new Vector3(0.31f, 0.0075f, 0.22f), 0.002f), alu, new Vector3(0f, 0.01425f, 0f));
            DBGeo.Box(g, new Vector3(0f, 0.009f, 0f), new Vector3(0.31f, 0.018f, 0.22f), PM("PM_Plastic"));
            return g;
        }

        static GameObject BuildLamp(Transform parent)
        {
            var g = PropRoot("DeskLamp", parent, PropLayout.Lamp);
            var t = g.transform;
            var alu = M("M_Aluminium_Brushed");
            var dark = M("M_Desk_Legs");
            var baseMesh = DBGeo.Cylinder(0.07f, 0.02f, 48);
            var baseGo = DBGeo.Part("Base", t, baseMesh, dark, new Vector3(0f, 0.01f, 0f));
            DBGeo.ConvexMesh(baseGo, DBGeo.Cylinder(0.07f, 0.02f, 16));
            DBGeo.Part("Base_Top", t, DBGeo.Cylinder(0.02f, 0.012f, 24), alu, new Vector3(0f, 0.026f, 0f));

            // two-part arm; the head points at the desk centre (world (0, 0.75, 0))
            var p0 = new Vector3(0f, 0.03f, 0f);
            var elbow = new Vector3(0.03f, 0.33f, 0.02f);
            var headJoint = new Vector3(0.25f, 0.40f, 0.01f);
            var lower = DBGeo.Rod("Arm_Lower", t, p0, elbow, 0.006f, alu);
            DBGeo.Capsule(lower, Vector3.zero, 0.008f, (elbow - p0).magnitude, 1);
            var upper = DBGeo.Rod("Arm_Upper", t, elbow, headJoint, 0.006f, alu);
            DBGeo.Capsule(upper, Vector3.zero, 0.008f, (headJoint - elbow).magnitude, 1);
            DBGeo.Part("Joint_Elbow", t, DBGeo.Primitive(PrimitiveType.Sphere), dark, elbow, Vector3.zero, Vector3.one * 0.022f);
            DBGeo.Part("Joint_Head", t, DBGeo.Primitive(PrimitiveType.Sphere), dark, headJoint, Vector3.zero, Vector3.one * 0.022f);

            var targetLocal = t.InverseTransformPoint(new Vector3(0f, DT, 0f));
            var dir = (targetLocal - headJoint).normalized;
            var head = DBGeo.Empty("Head", t, headJoint).transform;
            head.localRotation = Quaternion.FromToRotation(Vector3.down, dir); // head's -Y points at the target
            DBGeo.Part("Shade", head, DBGeo.Pipe(0.055f, 0.1f, 0.002f, 40, 1f, 0.4f), alu, new Vector3(0f, -0.05f, 0f));
            DBGeo.Part("Shade_Cap", head, DBGeo.Cylinder(0.023f, 0.006f, 32), alu, new Vector3(0f, -0.003f, 0f));
            var bulb = DBGeo.Part("Bulb", head, DBGeo.Primitive(PrimitiveType.Sphere), M("M_Lamp_Bulb"), new Vector3(0f, -0.045f, 0f),
                Vector3.zero, Vector3.one * 0.035f);
            DBGeo.NoShadows(bulb);
            DBGeo.Sphere(head.gameObject, new Vector3(0f, -0.05f, 0f), 0.05f);

            var spot = DBGeo.Empty("LampSpot", head, new Vector3(0f, -0.098f, 0f));
            spot.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            var l = spot.AddComponent<Light>();
            l.type = LightType.Spot;
            l.useColorTemperature = true;
            l.colorTemperature = 3000f;
            l.color = Color.white;
            l.intensity = 3f;
            l.range = 1.5f;
            l.spotAngle = 80f;
            l.innerSpotAngle = 45f;
            l.shadows = LightShadows.Soft;
            l.shadowNearPlane = 0.02f;
            l.lightmapBakeType = LightmapBakeType.Realtime;
            return g;
        }

        static GameObject BuildPlant(Transform parent)
        {
            var g = PropRoot("Plant", parent, PropLayout.Plant);
            var t = g.transform;
            const float r = 0.06f, h = 0.11f;
            var terracotta = M("M_Terracotta");
            DBGeo.Part("Pot", t, DBGeo.Pipe(r, h, 0.006f, 40, 0.8f, 1f), terracotta, new Vector3(0f, h / 2f, 0f));
            DBGeo.Part("Pot_Rim", t, DBGeo.Pipe(r + 0.004f, 0.016f, 0.01f, 40), terracotta, new Vector3(0f, h - 0.008f, 0f));
            DBGeo.Part("Pot_Bottom", t, DBGeo.Cylinder(r * 0.8f - 0.004f, 0.006f, 32), terracotta, new Vector3(0f, 0.003f, 0f));
            DBGeo.Part("Soil", t, DBGeo.Cylinder(r - 0.0065f, 0.004f, 32), M("M_Soil"), new Vector3(0f, h - 0.015f, 0f));
            // tapered pot: a capsule can't fit (h < 2r), so use a convex cylinder mesh on an offset child
            var col = DBGeo.Empty("Collider", t, new Vector3(0f, h / 2f, 0f));
            DBGeo.ConvexMesh(col, DBGeo.Cylinder(r + 0.004f, h, 12), PM("PM_Ceramic"));

            // 9 leaves: flattened capsules at varied angles, kept away from the monitor (+X / -Z)
            var leafMesh = DBGeo.Primitive(PrimitiveType.Capsule);
            float[] yaw = { 20f, 60f, 100f, 140f, 175f, 205f, 240f, 120f, 70f };
            float[] elev = { 55f, 40f, 62f, 45f, 58f, 38f, 50f, 75f, 78f };
            float[] len = { 0.075f, 0.085f, 0.07f, 0.08f, 0.072f, 0.083f, 0.078f, 0.06f, 0.065f };
            for (int i = 0; i < yaw.Length; i++)
            {
                float a = yaw[i] * Mathf.Deg2Rad, e = elev[i] * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Sin(a) * Mathf.Cos(e));
                var normal = (Vector3.up - Vector3.Dot(Vector3.up, dir) * dir).normalized;
                var pivot = DBGeo.Empty($"Leaf_{i}", t, new Vector3(0f, h - 0.012f, 0f) + dir * 0.008f).transform;
                pivot.localRotation = Quaternion.LookRotation(normal, dir);
                var leaf = DBGeo.Part("Blade", pivot, leafMesh, M("M_Leaf"), new Vector3(0f, len[i] / 2f, 0f), Vector3.zero,
                    new Vector3(0.028f, len[i] / 2f, 0.003f));
                leaf.transform.localRotation = Quaternion.Euler(8f, 0f, 0f); // slight curl
            }
            return g;
        }

        static GameObject BuildNotebook(Transform parent)
        {
            var g = PropRoot("Notebook", parent, PropLayout.Notebook);
            var t = g.transform;
            const float w = 0.148f, d = 0.21f, c = 0.0012f, th = 0.008f;
            var cover = M("M_Notebook_Cover");
            DBGeo.Part("Cover_Bottom", t, DBGeo.BevelBox(new Vector3(w, c, d), 0.0004f), cover, new Vector3(0f, c / 2f, 0f));
            DBGeo.Part("Cover_Top", t, DBGeo.BevelBox(new Vector3(w, c, d), 0.0004f), cover, new Vector3(0f, th - c / 2f, 0f));
            DBGeo.Part("Spine", t, DBGeo.BevelBox(new Vector3(0.003f, th, d), 0.0008f), cover, new Vector3(-w / 2f + 0.0015f, th / 2f, 0f));
            DBGeo.Part("Pages", t, DBGeo.BevelBox(new Vector3(w - 0.005f, th - 2f * c, d - 0.004f), 0.0003f), M("M_Book_Pages"),
                new Vector3(0.0005f, th / 2f, 0f));
            DBGeo.Box(g, new Vector3(0f, th / 2f, 0f), new Vector3(w, th, d), PM("PM_Paper"));
            // pen lying on top
            var pen = BuildPen(t, "Pen", M("M_Plastic_Black_Matte"));
            pen.transform.localPosition = new Vector3(0.02f, th + 0.005f, 0.005f);
            pen.transform.localRotation = Quaternion.Euler(0f, 18f, 0f) * Quaternion.Euler(90f, 0f, 0f);
            DBGeo.Capsule(pen, new Vector3(0f, 0.07f, 0f), 0.005f, 0.14f, 1, PM("PM_Plastic"));
            return g;
        }

        /// <summary>Pen 0.14 m long, r 0.005, built along +Y from its tip end (pivot at the tip).</summary>
        static GameObject BuildPen(Transform parent, string name, Material body)
        {
            var pen = DBGeo.Empty(name, parent, Vector3.zero);
            DBGeo.Part("Tip", pen.transform, DBGeo.Pipe(0.005f, 0.014f, 0.0049f, 20, 0.25f, 1f), M("M_Aluminium_Brushed"),
                new Vector3(0f, 0.007f, 0f));
            DBGeo.Part("Barrel", pen.transform, DBGeo.Cylinder(0.005f, 0.118f, 20), body, new Vector3(0f, 0.014f + 0.059f, 0f));
            DBGeo.Part("Cap", pen.transform, DBGeo.Cylinder(0.0045f, 0.008f, 20), M("M_Plastic_White_Gloss"), new Vector3(0f, 0.136f, 0f));
            DBGeo.Part("Clip", pen.transform, DBGeo.BevelBox(new Vector3(0.002f, 0.04f, 0.0015f), 0.0004f), M("M_Aluminium_Brushed"),
                new Vector3(0f, 0.115f, 0.0055f));
            return pen;
        }

        static GameObject BuildPhone(Transform parent)
        {
            var g = PropRoot("Phone", parent, PropLayout.Phone);
            var t = g.transform;
            const float L = 0.147f, W = 0.071f, T = 0.008f;
            // face down: the glass is on the desk side, the back with the camera bump faces up
            DBGeo.Part("Glass", t, DBGeo.RoundedSlab(L - 0.002f, 0.0008f, W - 0.002f, 0.009f), M("M_Screen_Off"), new Vector3(0f, 0.0004f, 0f));
            DBGeo.Part("Case", t, DBGeo.RoundedSlab(L, T - 0.0008f, W, 0.01f), M("M_Plastic_White_Gloss"), new Vector3(0f, 0.0008f + (T - 0.0008f) / 2f, 0f));
            DBGeo.Part("CameraBump", t, DBGeo.RoundedSlab(0.034f, 0.0016f, 0.034f, 0.008f), M("M_Plastic_White_Gloss"),
                new Vector3(-L / 2f + 0.024f, T + 0.0008f, W / 2f - 0.024f));
            for (int i = 0; i < 2; i++)
            {
                DBGeo.Part($"Lens_{i}", t, DBGeo.Cylinder(0.0055f, 0.0014f, 24), M("M_Screen_Off"),
                    new Vector3(-L / 2f + 0.017f + i * 0.014f, T + 0.0018f, W / 2f - 0.017f - i * 0.014f));
            }
            DBGeo.Box(g, new Vector3(0f, T / 2f, 0f), new Vector3(L, T, W), PM("PM_Plastic"));
            return g;
        }

        static GameObject BuildPenCup(Transform parent)
        {
            var g = PropRoot("PenCup", parent, PropLayout.PenCup);
            var t = g.transform;
            const float r = 0.04f, h = 0.1f;
            DBGeo.Part("Cup", t, DBGeo.Pipe(r, h, 0.003f, 40), M("M_Aluminium_Brushed"), new Vector3(0f, h / 2f, 0f));
            DBGeo.Part("Cup_Bottom", t, DBGeo.Cylinder(r - 0.0025f, 0.004f, 32), M("M_Aluminium_Brushed"), new Vector3(0f, 0.002f, 0f));
            DBGeo.Capsule(g, new Vector3(0f, h / 2f, 0f), r, h, 1, PM("PM_Plastic"));
            var mats = new[] { M("M_Plastic_Black_Matte"), M("M_Book_1"), M("M_Dock_Accent") };
            var offs = new[] { new Vector3(-0.012f, 0.004f, 0.01f), new Vector3(0.013f, 0.004f, 0.006f), new Vector3(0.0f, 0.004f, -0.014f) };
            var tilts = new[] { new Vector3(10f, 0f, 9f), new Vector3(6f, 0f, -12f), new Vector3(-12f, 0f, 3f) };
            for (int i = 0; i < 3; i++)
            {
                var pen = BuildPen(t, $"Pen_{i + 1}", mats[i]);
                pen.transform.localPosition = offs[i];
                pen.transform.localEulerAngles = tilts[i];
            }
            return g;
        }

        static GameObject BuildPaper(Transform parent)
        {
            var g = PropRoot("PaperSheet_A4", parent, PropLayout.Paper);
            var s = new Vector3(0.297f, 0.001f, 0.21f);
            DBGeo.Part("Sheet", g.transform, DBGeo.BevelBox(s, 0f), M("M_Paper"), new Vector3(0f, 0.0005f, 0f));
            DBGeo.Box(g, new Vector3(0f, 0.0005f, 0f), s, PM("PM_Paper"));
            return g;
        }

        static GameObject BuildPaperBall(Transform parent)
        {
            var g = PropRoot("PaperBall", parent, PropLayout.PaperBall);
            g.transform.localPosition += Vector3.up * 0.025f;
            DBGeo.Part("Ball", g.transform, DBGeo.CrumpledBall(0.025f, 0.16f, 7), M("M_Paper"), Vector3.zero);
            DBGeo.Sphere(g, Vector3.zero, 0.024f, PM("PM_Paper"));
            var rb = g.AddComponent<Rigidbody>();
            rb.mass = 0.005f;
            rb.linearDamping = 0.4f;
            rb.angularDamping = 0.6f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            return g;
        }

        static GameObject BuildEraser(Transform parent)
        {
            var g = PropRoot("Eraser", parent, PropLayout.Eraser);
            var s = new Vector3(0.05f, 0.012f, 0.02f);
            DBGeo.Part("Rubber", g.transform, DBGeo.BevelBox(s, 0.002f), M("M_Plastic_White_Gloss"), new Vector3(0f, s.y / 2f, 0f));
            DBGeo.Part("Sleeve", g.transform, DBGeo.BevelBox(new Vector3(0.03f, s.y + 0.0006f, s.z + 0.0006f), 0.0005f), M("M_Book_1"),
                new Vector3(0.006f, s.y / 2f, 0f));
            DBGeo.Box(g, new Vector3(0f, s.y / 2f, 0f), s, PM("PM_Plastic"));
            var rb = g.AddComponent<Rigidbody>();
            rb.mass = 0.02f;
            rb.linearDamping = 0.1f;
            rb.angularDamping = 0.3f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            return g;
        }

        /// <summary>USB-C cable from the back of the dock, off the back edge of the desk. Visual only (no colliders).</summary>
        static GameObject BuildCable(Transform parent)
        {
            var g = DBGeo.Empty("Cable_USB-C", parent, Vector3.zero);
            const float rc = 0.0018f;
            var pts = new[]
            {
                new Vector3(0.585f, DT + 0.004f, 0.292f),
                new Vector3(0.60f, DT + rc, 0.305f),
                new Vector3(0.625f, DT + rc, 0.322f),
                new Vector3(0.64f, DT + rc, 0.338f),
                new Vector3(0.648f, DT + rc - 0.001f, 0.352f),
                new Vector3(0.652f, DT - 0.04f, 0.358f),
                new Vector3(0.655f, DT - 0.14f, 0.362f),
                new Vector3(0.656f, DT - 0.26f, 0.364f),
            };
            var capsule = DBGeo.Primitive(PrimitiveType.Capsule);
            var cableMat = M("M_Plastic_Black_Matte");
            for (int i = 0; i < pts.Length - 1; i++)
            {
                var a = pts[i]; var b = pts[i + 1]; var d = b - a;
                float len = d.magnitude + 2f * rc;
                var seg = DBGeo.Part($"Segment_{i}", g.transform, capsule, cableMat, (a + b) / 2f, Vector3.zero,
                    new Vector3(2f * rc, len / 2f, 2f * rc));
                seg.transform.localRotation = Quaternion.FromToRotation(Vector3.up, d.normalized);
            }
            // white plug going into the back of the dock
            var plug = DBGeo.Part("Plug", g.transform, DBGeo.BevelBox(new Vector3(0.012f, 0.0065f, 0.02f), 0.0015f), M("M_Plastic_White_Gloss"),
                new Vector3(0.585f, DT + 0.004f, 0.285f));
            plug.transform.localRotation = Quaternion.identity;
            return g;
        }

        // ================================================================== dock
        static GameObject BuildDock(Transform env)
        {
            var g = DBGeo.Empty("Dock", env, new Vector3(PropLayout.Dock.x, DT, PropLayout.Dock.y), new Vector3(0f, PropLayout.Dock.z, 0f));
            var t = g.transform;
            // local +Z = front of the dock (world -Z). The robot drives in from the front.
            var body = M("M_Dock_Body");
            const float pw = 0.14f, ph = 0.006f, pd = 0.12f;
            var plate = DBGeo.Part("BasePlate", t, DBGeo.BevelBox(new Vector3(pw, ph, pd), 0.0015f), body, new Vector3(0f, ph / 2f, 0f));
            DBGeo.Box(plate, Vector3.zero, new Vector3(pw, ph, pd), PM("PM_Plastic"));
            float rampL = ph / Mathf.Tan(15f * Mathf.Deg2Rad);
            var rampMesh = DBGeo.Wedge(pw, ph, rampL);
            var ramp = DBGeo.Part("EntryRamp_15deg", t, rampMesh, body, new Vector3(0f, ph / 2f, pd / 2f + rampL / 2f));
            DBGeo.ConvexMesh(ramp, rampMesh, PM("PM_Plastic"));

            // back wall with an orange accent strip
            const float bw = 0.14f, bh = 0.05f, bd = 0.012f;
            float bz = -pd / 2f + bd / 2f;
            var wall = DBGeo.Part("BackWall", t, DBGeo.BevelBox(new Vector3(bw, bh, bd), 0.002f), body, new Vector3(0f, ph + bh / 2f, bz));
            DBGeo.Box(wall, Vector3.zero, new Vector3(bw, bh, bd), PM("PM_Plastic"));
            float front = bz + bd / 2f;
            DBGeo.Part("AccentStrip", t, DBGeo.BevelBox(new Vector3(bw - 0.004f, 0.007f, 0.0015f), 0.0004f), M("M_Dock_Accent"),
                new Vector3(0f, ph + bh - 0.008f, front + 0.0007f));

            // IR beacon window + empty for the beacon script + faint red light
            var ir = DBGeo.Part("IRWindow", t, DBGeo.BevelBox(new Vector3(0.03f, 0.012f, 0.002f), 0.0005f), M("M_IR_Window"),
                new Vector3(0f, ph + 0.026f, front + 0.001f));
            var beacon = DBGeo.Empty("IRBeacon", ir.transform, new Vector3(0f, 0f, 0.0015f));
            var irLight = DBGeo.Empty("IRGlow", beacon.transform, new Vector3(0f, 0f, 0.012f)).AddComponent<Light>();
            irLight.type = LightType.Point;
            irLight.color = new Color(1f, 0.06f, 0.19f);
            irLight.intensity = 0.0004f; // very faint: a real IR beacon is invisible; this is only a visual hint
            irLight.range = 0.25f;
            irLight.shadows = LightShadows.None;
            irLight.lightmapBakeType = LightmapBakeType.Realtime;

            // charging LED: housing + glow (glow disabled = LED off)
            var led = DBGeo.Part("ChargeLED", t, DBGeo.BevelBox(new Vector3(0.008f, 0.004f, 0.0015f), 0.0004f), M("M_Plastic_Black_Matte"),
                new Vector3(0.05f, ph + 0.036f, front + 0.0007f));
            var ledGlow = DBGeo.Part("Glow", led.transform, DBGeo.BevelBox(new Vector3(0.006f, 0.0026f, 0.0008f), 0.0003f), M("M_LED_Green"),
                new Vector3(0f, 0f, 0.0009f));
            DBGeo.NoShadows(ledGlow);
            ledGlow.SetActive(false);

            // copper contact pads, 0.03 m apart
            for (int i = 0; i < 2; i++)
                DBGeo.Part(i == 0 ? "Contact_L" : "Contact_R", t, DBGeo.BevelBox(new Vector3(0.01f, 0.001f, 0.03f), 0.0003f),
                    M("M_Copper_Contacts"), new Vector3(i == 0 ? -0.015f : 0.015f, ph + 0.0005f, -0.005f));

            // trigger over the pads
            var trig = DBGeo.Empty("DockTrigger", t, new Vector3(0f, ph + 0.015f, -0.005f));
            var tc = trig.AddComponent<BoxCollider>();
            tc.isTrigger = true;
            tc.size = new Vector3(0.06f, 0.03f, 0.06f);

            // guide rails funnel the robot onto the pads (front ends flare outward)
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                var rail = DBGeo.Part(i == 0 ? "GuideRail_L" : "GuideRail_R", t,
                    DBGeo.BevelBox(new Vector3(0.006f, 0.012f, 0.08f), 0.0015f), M("M_Dock_Accent"),
                    new Vector3(side * 0.062f, ph + 0.006f, 0.012f), new Vector3(0f, side * 8f, 0f));
                DBGeo.Box(rail, Vector3.zero, new Vector3(0.006f, 0.012f, 0.08f), PM("PM_Plastic"));
            }
            return g;
        }

        // ================================================================== lighting
        static void BuildLighting(Transform lighting)
        {
            // sun through the window (from -X), 35 deg down
            var sunGo = DBGeo.Empty("Sun", lighting, new Vector3(-2f, 3f, 0f), new Vector3(35f, 80f, 0f));
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.useColorTemperature = true;
            sun.colorTemperature = 5500f;
            sun.color = Color.white;
            sun.intensity = 1.5f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 1f;
            sun.lightmapBakeType = LightmapBakeType.Realtime;
            RenderSettings.sun = sun;

            // skybox + ambient
            RenderSettings.skybox = M("M_Skybox_Procedural");
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 0.8f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 1f;
            EnsureLightingSettings();

            // post-processing volume
            var volGo = DBGeo.Empty("GlobalVolume", lighting, Vector3.zero);
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;
            vol.sharedProfile = BuildVolumeProfile();

            // reflection probe around the desk, baked once
            var probeGo = DBGeo.Empty("ReflectionProbe_Desk", lighting, new Vector3(0f, DT + 0.3f, 0f));
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Baked;
            probe.size = new Vector3(1.6f, 0.6f, 0.9f);
            probe.boxProjection = true;
            probe.resolution = 256;
            probe.hdr = true;
            probe.importance = 1;
            probe.nearClipPlane = 0.05f;
            DynamicGI.UpdateEnvironment();
        }

        static void EnsureLightingSettings()
        {
            var path = SettingsDir + "/DeskBuddy_Lighting.lighting";
            var ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(path);
            if (ls == null)
            {
                ls = new LightingSettings { name = "DeskBuddy_Lighting" };
                AssetDatabase.CreateAsset(ls, path);
            }
            ls.bakedGI = false;       // realtime lighting only; nothing to bake except the reflection probe
            ls.realtimeGI = false;
            EditorUtility.SetDirty(ls);
            Lightmapping.lightingSettings = ls;
        }

        static VolumeProfile BuildVolumeProfile()
        {
            var path = SettingsDir + "/DeskBuddy_VolumeProfile.asset";
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(path) != null) AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(0.3f);
            var ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.1f);
            ca.contrast.Override(8f);
            var wb = profile.Add<WhiteBalance>(true);
            wb.temperature.Override(6f); // positive = warmer
            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.2f);
            vig.smoothness.Override(0.4f);
            foreach (var c in profile.components) { c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy; AssetDatabase.AddObjectToAsset(c, profile); }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        // ================================================================== cameras + systems
        static Camera MakeCam(string name, Transform parent, Vector3 pos, Vector3 euler, float fov)
        {
            var go = DBGeo.Empty(name, parent, pos, euler);
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 30f;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            return cam;
        }

        static void BuildCameras()
        {
            var root = new GameObject("Cameras");
            var person = MakeCam("PersonView", root.transform, new Vector3(0f, 1.18f, -0.62f), Vector3.zero, 50f);
            person.transform.LookAt(new Vector3(0f, DT, 0f));
            person.gameObject.tag = "MainCamera";
            person.gameObject.AddComponent<AudioListener>();

            var top = MakeCam("TopDown", root.transform, new Vector3(0f, 2.2f, 0f), new Vector3(90f, 0f, 0f), 60f);
            top.orthographic = true;
            top.orthographicSize = 0.42f;
            top.nearClipPlane = 0.1f;
            top.farClipPlane = 3f;

            var follow = MakeCam("FollowCam", root.transform, new Vector3(0f, 0.9f, -0.4f), new Vector3(30f, 0f, 0f), 60f);
            follow.nearClipPlane = 0.01f;
            var fc = follow.gameObject.AddComponent<FollowCam>();
            fc.back = 0.25f; fc.up = 0.15f;

            // view 4: draws nothing itself; CameraSwitcher shows RT_RobotCam full screen
            var rcv = MakeCam("RobotCamView", root.transform, new Vector3(0f, 1.5f, -1f), Vector3.zero, 60f);
            rcv.clearFlags = CameraClearFlags.SolidColor;
            rcv.backgroundColor = Color.black;
            rcv.cullingMask = 0;
            rcv.GetUniversalAdditionalCameraData().renderPostProcessing = false;

            var sw = root.AddComponent<CameraSwitcher>();
            sw.views = new[] { person, top, follow, rcv };
            sw.robotCamTexture = EnsureRobotRT();
            sw.robotCamIndex = 3;
            sw.startIndex = 0;
            for (int i = 1; i < sw.views.Length; i++) sw.views[i].enabled = false;
        }

        static void BuildSystems()
        {
            var sys = new GameObject("Systems");
            DBGeo.Empty("TrialLogger", sys.transform, Vector3.zero); // placeholder, scripted later

            var fall = DBGeo.Empty("FallZone", sys.transform, new Vector3(0f, 0.4f, 0f));
            fall.layer = LayerMask.NameToLayer("Ignore Raycast");
            var bc = fall.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(6f, 0.02f, 6f);
            fall.AddComponent<FallDetector>();
        }
    }
}
