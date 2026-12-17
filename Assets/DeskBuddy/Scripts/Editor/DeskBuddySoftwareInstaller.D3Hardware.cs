using DeskBuddy.Commands;
using DeskBuddy.Firmware;
using DeskBuddy.Hardware;
using DeskBuddy.Perception;
using DeskBuddy.Personality;
using DeskBuddy.Sensors;
using DeskBuddy.UI;
using DeskBuddy.World;
using UnityEditor;
using UnityEngine;

namespace DeskBuddy.EditorTools
{
    public static partial class DeskBuddySoftwareInstaller
    {
        const string CameraNoiseMatPath = "Assets/DeskBuddy/Materials/M_CameraNoise.mat";

        /// <summary>IR albedo of the desk props (spec 6.5); props not listed use the default 0.5.</summary>
        static readonly (string name, float albedo)[] PropAlbedo =
        {
            ("CoffeeMug", 0.6f), ("Keyboard", 0.08f), ("PaperSheet_A4", 0.9f), ("Notebook", 0.9f), ("Monitor", 0.1f),
            ("Plant", 0.3f), ("MouseAndPad", 0.08f), ("Phone", 0.1f), ("Laptop", 0.2f), ("PaperBall", 0.9f)
        };

        /// <summary>Where the avatar's mouth will be (below the PersonView eye) until the avatar arrives (P6).</summary>
        static readonly Vector3 MouthBelowEye = new Vector3(0f, -0.1f, 0.05f);

        /// <summary>Where ChirpSynth lives: the D3 speaker mount, or the D2 robot root.</summary>
        static GameObject ChirpHost(GameObject robot)
        {
            if (!IsD3 || robot.name != D3RobotBuilder.RobotName) return robot;
            var spk = D3RobotBuilder.FindDeep(robot.transform, "Mount_Speaker");
            return spk != null ? spk.gameObject : robot;
        }

        /// <summary>D3 hardware devices (spec 6) at the CAD mounts.</summary>
        static void InstallHardwareD3(GameObject robot, HardwareConfigD3 hw, FirmwareLoop fw, CliffSensor[] cliffs, GameObject tofGo)
        {
            var root = robot.transform;
            var sensors = EnsureChild(robot, "Sensors");

            var tof = Ensure<Tof8x8>(tofGo);
            tof.hardware = hw;
            tof.deviceId = "tof";
            tof.mountHeight = root.InverseTransformPoint(tofGo.transform.position).y;

            var proxL = Ensure<IrProximity>(AtMount(EnsureChild(sensors, "IR_VCNL4040_L"), root, "Mount_IR_L"));
            proxL.hardware = hw; proxL.deviceId = "prox_l";
            var proxR = Ensure<IrProximity>(AtMount(EnsureChild(sensors, "IR_VCNL4040_R"), root, "Mount_IR_R"));
            proxR.hardware = hw; proxR.deviceId = "prox_r";

            var thermal = Ensure<ThermalDevice>(robot);
            thermal.hardware = hw;

            var imu = Ensure<ImuIcm42688>(sensors.transform.Find("IMU_ICM42688").gameObject);
            imu.hardware = hw;
            imu.body = robot.GetComponent<ArticulationBody>();
            imu.cliffs = cliffs;
            imu.thermal = thermal;

            // P3: the RP2040 firmware reads these for SafetyVeto v2.
            fw.tof8x8 = tof;
            fw.irLeft = proxL;
            fw.irRight = proxR;
            fw.imu = imu;
            fw.thermal = thermal;

            var pads = Ensure<TouchPads>(robot);
            pads.hardware = hw;
            pads.zones = new[]
            {
                Zone(root, "TouchZone_Head"), Zone(root, "TouchZone_Top"), Zone(root, "TouchZone_Left"), Zone(root, "TouchZone_Right")
            };

            // Mics: midway between the two mic mounts, oriented like the head (θ = 0 is where the face looks).
            var head = D3RobotBuilder.FindDeep(root, "Head_Tilt");
            var micL = D3RobotBuilder.FindDeep(root, "Mount_Mic_L");
            var micR = D3RobotBuilder.FindDeep(root, "Mount_Mic_R");
            var mics = EnsureChild(head.gameObject, "Mics_INMP441");
            mics.transform.SetPositionAndRotation(0.5f * (micL.position + micR.position), head.rotation);
            Ensure<MicArray>(mics).hardware = hw;

            var camGo = D3RobotBuilder.FindDeep(root, "RobotCam");
            if (camGo != null)
            {
                var rc = Ensure<RobotCamera>(camGo.gameObject);
                rc.hardware = hw;
                rc.cam = camGo.GetComponent<Camera>();
                rc.stream = rc.cam != null ? rc.cam.targetTexture : null;
                rc.noise = CameraNoiseMaterial();
            }

            var lights = D3RobotBuilder.FindDeep(root, "Lights");
            var bar = Ensure<LedBar>(lights != null ? lights.gameObject : robot);
            bar.hardware = hw;
            bar.pixels = new Renderer[hw.lights.ledCount];
            for (int i = 0; i < bar.pixels.Length; i++)
            {
                var px = D3RobotBuilder.FindDeep(root, "LED_" + i);
                bar.pixels[i] = px != null ? px.GetComponent<Renderer>() : null;
            }
            var glow = D3RobotBuilder.FindDeep(root, "LedBarGlow");
            bar.glow = glow != null ? glow.GetComponent<Light>() : null;
            bar.headlights = new[] { LightAt(root, "Headlight_L_Spot"), LightAt(root, "Headlight_R_Spot") };

            var spk = ChirpHost(robot);
            Ensure<SpeakerDevice>(spk).hardware = hw;
            // ChirpSynth moves from the root to the speaker (one AudioSource, through the speaker's filters).
            var oldChirps = robot.GetComponent<ChirpSynth>();
            if (oldChirps != null && spk != robot)
            {
                Object.DestroyImmediate(oldChirps);
                var src = robot.GetComponent<AudioSource>();
                if (src != null) Object.DestroyImmediate(src);
            }

            var pm = Ensure<PowerMonitor>(robot);
            pm.hardware = hw; pm.firmware = fw;
            var td = Ensure<TrackDrive>(robot);
            td.hardware = hw; td.firmware = fw;
            var oled = robot.GetComponent<OledDisplay>();
            if (oled != null) oled.hardware = hw;
        }

        /// <summary>Scene side: LED bar → expression controller, T = avatar speaking, prop albedo, touch camera.</summary>
        static void InstallSystemsHardwareD3(GameObject app, GameObject robot)
        {
            var expr = app.GetComponent<ExpressionController>();
            if (expr != null)
            {
                expr.led = null;
                expr.ledBar = robot.GetComponentInChildren<LedBar>(true);
                expr.chirps = robot.GetComponentInChildren<ChirpSynth>(true);
                EditorUtility.SetDirty(expr);
            }
            foreach (var p in Object.FindObjectsByType<PerceptionSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            { p.bindToggleKey = false; EditorUtility.SetDirty(p); }   // T = avatar speaking on D3 (Appendix B)

            var hk = Ensure<HardwareKeys>(app);
            hk.keyboard = app.GetComponent<KeyboardCommandSource>();
            hk.robotCamera = robot.GetComponentInChildren<RobotCamera>(true);

            var pads = robot.GetComponent<TouchPads>();
            if (pads != null) pads.cameras = Object.FindFirstObjectByType<CameraSwitcher>(FindObjectsInactive.Include);

            var props = GameObject.Find("Environment/Props");
            if (props != null)
                foreach (var (name, albedo) in PropAlbedo)
                {
                    var t = props.transform.Find(name);
                    if (t != null) Ensure<SurfaceAlbedo>(t.gameObject).albedo = albedo;
                }

            var env = GameObject.Find("Environment");
            var eye = GameObject.Find("Cameras/PersonView");
            if (env != null && eye != null)
            {
                var mouth = EnsureChild(env, "Avatar_Mouth");
                mouth.transform.position = eye.transform.position + eye.transform.rotation * MouthBelowEye;
                var vs = Ensure<VoiceSourceSim>(mouth);
                vs.keyboard = app.GetComponent<KeyboardCommandSource>();
            }
        }

        static BoxCollider Zone(Transform root, string name)
        {
            var t = D3RobotBuilder.FindDeep(root, name);
            return t != null ? t.GetComponent<BoxCollider>() : null;
        }

        static Light LightAt(Transform root, string name)
        {
            var t = D3RobotBuilder.FindDeep(root, name);
            return t != null ? t.GetComponent<Light>() : null;
        }

        static Material CameraNoiseMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(CameraNoiseMatPath);
            if (mat != null) return mat;
            var sh = Shader.Find("Hidden/DeskBuddy/CameraNoise");
            if (sh == null) return null;
            mat = new Material(sh) { name = "M_CameraNoise" };
            AssetDatabase.CreateAsset(mat, CameraNoiseMatPath);
            return mat;
        }
    }
}
