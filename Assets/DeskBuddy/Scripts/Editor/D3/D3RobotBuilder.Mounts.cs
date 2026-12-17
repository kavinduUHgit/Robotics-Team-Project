// Mounts (spec 4.2), face display, lights, camera and the hardware components of the D3 robot.
using DeskBuddy.Hardware;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DeskBuddy.EditorTools
{
    public static partial class D3RobotBuilder
    {
        /// <summary>Gap in front of the OLED panel's front face for the face quad (m): no z-fighting, still under the glass.</summary>
        const float FaceGap = 0.00002f;
        /// <summary>Gap in front of the LED bar for the LED pixel quads (m).</summary>
        const float LedGap = 0.00005f;
        /// <summary>Headlight spots start this far in front of the visor (m).</summary>
        const float HeadlightAhead = 0.004f;
        /// <summary>Size of one WS2812B-2020 LED (m).</summary>
        const float LedSize = 0.002f;

        static readonly Quaternion Down = Quaternion.Euler(90f, 0f, 0f);       // +Z → −Y
        static readonly Quaternion Back = Quaternion.Euler(0f, 180f, 0f);      // +Z → −Z
        static readonly Quaternion Up = Quaternion.Euler(-90f, 0f, 0f);        // +Z → +Y

        // ------------------------------------------------------------------ mounts (4.2)
        static void BuildMounts(GameObject root, HardwareConfigD3 hw)
        {
            var m = DBGeo.Empty("Mounts", root.transform, Vector3.zero).transform;
            Mount(m, "Mount_ToF", new Vector3(0f, 0.032f, 0.0518f), Quaternion.Euler(-hw.tof.pitchDeg, 0f, 0f));
            Mount(m, "Mount_IR_L", new Vector3(-0.019f, 0.032f, 0.0518f), Quaternion.Euler(0f, -hw.proximity.yawDeg, 0f));
            Mount(m, "Mount_IR_R", new Vector3(0.019f, 0.032f, 0.0518f), Quaternion.Euler(0f, hw.proximity.yawDeg, 0f));
            Mount(m, "Mount_Headlight_L", new Vector3(-0.011f, 0.032f, 0.0518f), Quaternion.identity);
            Mount(m, "Mount_Headlight_R", new Vector3(0.011f, 0.032f, 0.0518f), Quaternion.identity);
            for (int i = 0; i < hw.lights.ledCount; i++)
                Mount(m, "Mount_LED_" + i, new Vector3(-0.013125f + i * hw.lights.ledPitch, 0.039f, 0.0518f), Quaternion.identity);
            Mount(m, "Mount_Cliff_FL", new Vector3(-0.020f, 0.0054f, 0.047f), Down);
            Mount(m, "Mount_Cliff_FR", new Vector3(0.020f, 0.0054f, 0.047f), Down);
            Mount(m, "Mount_Cliff_RL", new Vector3(-0.020f, 0.0054f, -0.047f), Down);
            Mount(m, "Mount_Cliff_RR", new Vector3(0.020f, 0.0054f, -0.047f), Down);
            Mount(m, "Mount_Pogo_N", new Vector3(-0.008f, 0.0032f, 0.047f), Down);
            Mount(m, "Mount_Pogo_P", new Vector3(0.008f, 0.0032f, 0.047f), Down);
            Mount(m, "Mount_IMU", new Vector3(-0.0339f, 0.026f, 0.0015f), Quaternion.identity);
            Mount(m, "Mount_Speaker", new Vector3(-0.006f, 0.030f, -0.0495f), Back);
            Mount(m, "Mount_RoomSensor", new Vector3(0f, 0.024f, 0.050f), Quaternion.identity);
            TouchZone(m, "TouchZone_Top", new Vector3(0f, 0.0545f, -0.0025f), new Vector3(0.030f, 0.004f, 0.015f));
            TouchZone(m, "TouchZone_Left", new Vector3(-0.060f, 0.022f, 0f), new Vector3(0.004f, 0.020f, 0.044f));
            TouchZone(m, "TouchZone_Right", new Vector3(0.060f, 0.022f, 0f), new Vector3(0.004f, 0.020f, 0.044f));

            var head = FindDeep(root.transform, "Head_Tilt");
            Mount(head, "Mount_Camera", new Vector3(0f, 0.029f, 0.01535f), Quaternion.identity);
            Mount(head, "Mount_Mic_L", new Vector3(-0.022f, 0.0335f, 0.0116f), Up);
            Mount(head, "Mount_Mic_R", new Vector3(0.022f, 0.0335f, 0.0116f), Up);
            TouchZone(head, "TouchZone_Head", new Vector3(0f, 0.009f, 0.0085f), new Vector3(0.050f, 0.034f, 0.004f));

            // Pads the dock contacts must touch: midway between the two pogo pins (what DockStation checks).
            Mount(DBGeo.Empty("Sensors", root.transform, Vector3.zero).transform, "ChargePads", new Vector3(0f, 0.0032f, 0.047f), Down);
        }

        static Transform Mount(Transform parent, string name, Vector3 pos, Quaternion rot)
        {
            var t = DBGeo.Empty(name, parent, pos).transform;
            t.localRotation = rot;
            return t;
        }

        /// <summary>Touch zones are triggers (mouse raycasts hit them; physics ignores them).</summary>
        static void TouchZone(Transform parent, string name, Vector3 pos, Vector3 size)
        {
            var go = DBGeo.Empty(name, parent, pos);
            var c = DBGeo.Box(go, Vector3.zero, size);
            c.isTrigger = true;
        }

        // ------------------------------------------------------------------ face
        static void BuildFace(GameObject root, HardwareConfigD3 hw)
        {
            var head = FindDeep(root.transform, "Head_Tilt");
            var panel = LocalBounds(head, "OLED_2in42_Panel");
            var rt = EnsureFaceRT(hw);
            var mat = D3Materials.FaceDisplay(rt);
            mat.SetColor("_Tint", hw.display.tint);
            mat.SetFloat("_Emission", hw.display.emission);
            mat.SetVector("_Resolution", new Vector4(hw.display.mono.x, hw.display.mono.y, 0f, 0f));

            // Spec 4.2: (0, 0.006, 0.01632). Measured from the mesh: centred on the panel, just in front of its
            // face (the panel's front and the cover glass's back are both at z 0.01635).
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "FaceDisplay";
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(head, false);
            quad.transform.localPosition = new Vector3(panel.center.x, panel.center.y, panel.max.z + FaceGap);
            quad.transform.localRotation = Back;   // a Unity quad faces −Z; the face must face +Z
            quad.transform.localScale = new Vector3(hw.display.activeArea.x, hw.display.activeArea.y, 1f);
            var mr = quad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            EditorUtility.SetDirty(mat);
        }

        static RenderTexture EnsureFaceRT(HardwareConfigD3 hw)
        {
            var rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(FaceRTPath);
            if (rt != null) return rt;
            rt = new RenderTexture(hw.display.mono.x, hw.display.mono.y, GraphicsFormat.R8_UNorm, GraphicsFormat.None)
            {
                name = "RT_Face", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, useMipMap = false
            };
            AssetDatabase.CreateAsset(rt, FaceRTPath);
            return rt;
        }

        // ------------------------------------------------------------------ lights
        static void BuildLights(GameObject root, HardwareConfigD3 hw)
        {
            var l = hw.lights;
            var lights = DBGeo.Empty("Lights", root.transform, Vector3.zero).transform;
            // The LEDs sit behind the visor; the light starts just outside it so it cannot flood the shell around it.
            float front = LocalBounds(root.transform, "Sensor_Visor").max.z + HeadlightAhead;
            foreach (var side in new[] { "L", "R" })
            {
                var src = FindDeep(root.transform, "Mount_Headlight_" + side);
                var go = DBGeo.Empty("Headlight_" + side + "_Spot", lights, new Vector3(src.localPosition.x, src.localPosition.y, front));
                var spot = go.AddComponent<Light>();
                spot.type = LightType.Spot;
                spot.useColorTemperature = true;
                spot.colorTemperature = l.headlightKelvin;
                spot.color = Color.white;
                spot.range = l.headlightRange;
                spot.spotAngle = l.headlightAngle;
                spot.intensity = 0f;
                spot.shadows = LightShadows.None;
                spot.enabled = false;   // off until the LED driver turns it on
            }

            var bar = LocalBounds(root.transform, "RGB_LED_Bar");
            var pixelMat = LedPixelMaterial();
            for (int i = 0; i < l.ledCount; i++)
            {
                var mount = FindDeep(root.transform, "Mount_LED_" + i);
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = "LED_" + i;
                Object.DestroyImmediate(q.GetComponent<Collider>());
                q.transform.SetParent(lights, false);
                q.transform.localPosition = new Vector3(mount.localPosition.x, bar.center.y, bar.max.z + LedGap);
                q.transform.localRotation = Back;
                q.transform.localScale = new Vector3(LedSize, LedSize, 1f);
                var mr = q.GetComponent<MeshRenderer>();
                mr.sharedMaterial = pixelMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }
            // One light for the whole bar (spec allows it; 8 point lights on a 30 mm strip look the same).
            var glow = DBGeo.Empty("LedBarGlow", lights, new Vector3(0f, bar.center.y, bar.max.z + 0.004f)).AddComponent<Light>();
            glow.type = LightType.Point;
            glow.range = l.glowRange;
            glow.intensity = 0f;
            glow.shadows = LightShadows.None;
            glow.enabled = false;
        }

        static Material LedPixelMaterial()
        {
            const string path = D3Materials.Dir + "/M_D3_LedPixel.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            m.SetColor("_BaseColor", new Color(0.06f, 0.06f, 0.06f));   // an unlit WS2812 looks pale grey-black
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ camera
        static void BuildCamera(GameObject root, HardwareConfigD3 hw)
        {
            var mount = FindDeep(root.transform, "Mount_Camera");
            var go = DBGeo.Empty("RobotCam", mount, Vector3.zero);
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = hw.camera.vFovDeg;   // vertical; 4:3 target → 62.2° horizontal
            cam.nearClipPlane = hw.camera.nearClip;
            cam.farClipPlane = hw.camera.farClip;
            cam.targetTexture = AssetDatabase.LoadAssetAtPath<RenderTexture>(DeskBuddySceneBuilder.RobotRTPath);
            cam.depth = -10f;
            cam.cullingMask = ~(1 << LayerMask.NameToLayer("Robot"));
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
        }

        // ------------------------------------------------------------------ hardware components
        static void AddHardware(GameObject root, HardwareConfigD3 hw, ArticulationBody[][] wheels)
        {
            root.AddComponent<IgnoreSelfCollision>();
            var neck = root.AddComponent<NeckServos>();
            neck.hardware = hw;
            neck.panJoint = FindDeep(root.transform, "Neck_Pan").GetComponent<ArticulationBody>();
            neck.tiltJoint = FindDeep(root.transform, "Head_Tilt").GetComponent<ArticulationBody>();

            var oled = root.AddComponent<OledDisplay>();
            oled.hardware = hw;
            oled.faceRT = AssetDatabase.LoadAssetAtPath<RenderTexture>(FaceRTPath);
            oled.quad = FindDeep(root.transform, "FaceDisplay").GetComponent<Renderer>();

            var tv = root.AddComponent<TrackVisuals>();
            tv.beltLeft = FindDeep(root.transform, "Track_Belt_L").GetComponent<Renderer>();
            tv.beltRight = FindDeep(root.transform, "Track_Belt_R").GetComponent<Renderer>();
            tv.sprocketLeft = wheels[0][0];
            tv.sprocketRight = wheels[1][0];
            tv.radius = hw.body.trackRadius;
        }
    }
}
