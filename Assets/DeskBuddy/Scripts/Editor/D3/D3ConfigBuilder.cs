using DeskBuddy.Core;
using DeskBuddy.Hardware;
using UnityEditor;
using UnityEngine;

namespace DeskBuddy.EditorTools
{
    /// <summary>
    /// The D3 config set (Config/D3/): a copy of every DESKBUDDY config with the D3 robot's numbers, plus
    /// HardwareConfig_D3. The D2 legacy scene keeps using Config/ unchanged. Assets are created once and
    /// never overwritten afterwards (tuned values survive a rebuild); use <see cref="ResetD3Values"/> to
    /// re-apply the spec values on purpose.
    /// </summary>
    public static class D3ConfigBuilder
    {
        /// <summary>Folder of the D3 configs.</summary>
        public const string Dir = "Assets/DeskBuddy/Config/D3";
        const string D2Dir = "Assets/DeskBuddy/Config";

        /// <summary>The D3 root config (created on first use).</summary>
        public static DeskBuddyConfig Ensure() => Ensure(out _);

        /// <summary>The D3 hardware config.</summary>
        public static HardwareConfigD3 Hardware()
        {
            var path = $"{Dir}/HardwareConfig_D3.asset";
            var hw = AssetDatabase.LoadAssetAtPath<HardwareConfigD3>(path);
            if (hw != null) return hw;
            EnsureFolder();
            hw = ScriptableObject.CreateInstance<HardwareConfigD3>();
            AssetDatabase.CreateAsset(hw, path);
            return hw;
        }

        /// <summary>The D3 motion/attention config (created on first use).</summary>
        public static DeskBuddy.Motion.MotionConfigD3 Motion()
        {
            var path = $"{Dir}/MotionConfig_D3.asset";
            var m = AssetDatabase.LoadAssetAtPath<DeskBuddy.Motion.MotionConfigD3>(path);
            if (m != null) return m;
            EnsureFolder();
            m = ScriptableObject.CreateInstance<DeskBuddy.Motion.MotionConfigD3>();
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>MoveExact stop lead on the D3 tracks (s), tuned in the final test pass on T5.</summary>
        public const float MoveStopLead = 0.12f;

        /// <summary>P4: navigation and perception numbers of spec section 8.</summary>
        public static void ApplyMotionValues(DeskBuddyConfig c)
        {
            // Spec 8: 0.065 m. The D3 body is 122 × 108 mm (half-width 61 mm, corners 76-82 mm from the centre), so 0.065
            // left 4 mm beside the body and less than the turning circle: T2 side-swipes and spin-in-place hits. Deviation.
            c.nav.robotRadius = 0.078f;
            c.nav.edgeMargin = 0.05f;
            c.nav.lookahead = 0.06f;
            // 30 mm AprilTag, 640×480 camera (f ≈ 529 px), 1.5 px corners: facing σ ≈ 2·n/(f·s²)·r² (final test pass, T6).
            c.nav.markerYawSigmaPerM2 = 6.3f;
            EditorUtility.SetDirty(c.nav);
            c.perception.markerCornerNoisePx = 1.5f;
            c.perception.findNeckTiltDeg = -10f;   // D3 head camera: frame bottom meets the desk ~0.2 m out (final test pass, T7)
            EditorUtility.SetDirty(c.perception);
            c.behaviour.moveStopLead = MoveStopLead;
            EditorUtility.SetDirty(c.behaviour);
        }

        /// <summary>Menu: put the spec's D3 values back into the D3 configs (overwrites tuning).</summary>
        [MenuItem("DeskBuddy/D3/Reset D3 Config Values", priority = 40)]
        public static void ResetD3Values()
        {
            ApplyD3Values(Ensure());
            AssetDatabase.SaveAssets();
            Debug.Log("[D3] D3 config values re-applied from the spec.");
        }

        static DeskBuddyConfig Ensure(out bool created)
        {
            EnsureFolder();
            created = false;
            var root = AssetDatabase.LoadAssetAtPath<DeskBuddyConfig>($"{Dir}/DeskBuddyConfig_D3.asset");
            if (root == null)
            {
                created = true;
                root = ScriptableObject.CreateInstance<DeskBuddyConfig>();
                AssetDatabase.CreateAsset(root, $"{Dir}/DeskBuddyConfig_D3.asset");
            }
            bool any = false;
            root.robot = Copy<RobotConfig>("RobotConfig", ref any);
            root.battery = Copy<BatteryConfig>("BatteryConfig", ref any);
            root.sensors = Copy<SensorConfig>("SensorConfig", ref any);
            root.safety = Copy<SafetyConfig>("SafetyConfig", ref any);
            root.nav = Copy<NavConfig>("NavConfig", ref any);
            root.behaviour = Copy<BehaviourConfig>("BehaviourConfig", ref any);
            root.personality = Copy<PersonalityConfig>("PersonalityConfig", ref any);
            root.voice = Copy<VoiceConfig>("VoiceConfig", ref any);
            root.sim = Copy<SimConfig>("SimConfig", ref any);
            root.hud = Copy<HudConfig>("HudConfig", ref any);
            root.perception = Copy<PerceptionConfig>("PerceptionConfig", ref any);
            root.demo = Copy<DemoConfig>("DemoConfig", ref any);
            Hardware();
            if (created) ApplyD3Values(root);   // only on first creation: tuned values survive rebuilds
            EditorUtility.SetDirty(root);
            AssetDatabase.SaveAssets();
            return root;
        }

        /// <summary>Copy Config/X.asset to Config/D3/X_D3.asset unless it is already there.</summary>
        static T Copy<T>(string name, ref bool created) where T : ScriptableObject
        {
            string dst = $"{Dir}/{name}_D3.asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(dst);
            if (asset != null) return asset;
            string src = $"{D2Dir}/{name}.asset";
            if (AssetDatabase.LoadAssetAtPath<T>(src) != null) AssetDatabase.CopyAsset(src, dst);
            else AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<T>(), dst);
            created = true;
            return AssetDatabase.LoadAssetAtPath<T>(dst);
        }

        /// <summary>The D3 numbers (spec section 4) written into the DESKBUDDY config types.</summary>
        static void ApplyD3Values(DeskBuddyConfig c)
        {
            var hw = Hardware();
            var r = c.robot;
            r.mass = hw.body.massKg;
            r.wheelRadius = hw.body.trackRadius;
            r.trackWidth = hw.body.trackSpacing;
            r.tyreWidth = hw.body.beltWidth;
            r.effectiveTrackWidth = 0.16f;            // skid-steer: measured in P1 (1.6 rad/s command, tracks at target, body 1.2 rad/s)
            r.odometryRadius = 0.01532f;  // straight-line calibration with the belt model + 1e-5 wheel links: ground / encoder 1.0144 on 0.0151 (final test pass, 10 T5 trials)
            r.cliffFrontForward = 0.047f;
            r.cliffFrontLateral = 0.020f;
            r.cliffBackForward = -0.047f;
            r.bumperForward = 0.054f;                 // hull front
            r.cameraVerticalFov = hw.camera.vFovDeg;
            r.cameraForward = 0.0514f;
            r.cameraHeight = 0.1152f;
            r.cameraPitchUpDeg = 0f;
            // The camera rides on the neck: pivots from the D3 model (measured in the built rig).
            r.neckPanAxisForward = 0.026f;
            r.neckTiltPivotForward = 0.036f;
            r.neckTiltPivotHeight = 0.0862f;
            r.hasLidar = false;                       // D3 has no LiDAR
            r.hasIrReceiver = false;                  // nor an IR beacon receiver
            r.hasTof = true;
            r.hasGyro = true;
            r.tofForward = 0.0518f;
            r.tofHeight = 0.032f;
            r.restPitchUpDeg = 0f;
            r.encoderCPR = hw.drive.countsPerRev;
            r.encoderSlipNoise = hw.drive.slipNoiseWood;
            r.maxWheelRPM = hw.drive.ratedRpm;
            r.ratedVoltage = hw.drive.ratedVoltage;
            r.stallTorque = hw.drive.stallTorque;
            r.stallCurrent = hw.drive.stallCurrent;
            r.noLoadCurrent = hw.drive.noLoadCurrent;
            r.pwmDeadband = hw.drive.pwmDeadband;
            r.l298nDrop = hw.drive.driverDrop;        // DRV8833 instead of L298N
            r.accelLimit = hw.drive.accel;
            r.speedNormal = hw.drive.normalCap;
            r.speedCareful = hw.drive.carefulCap;
            r.speedDockFinal = hw.drive.dockFinal;
            EditorUtility.SetDirty(r);

            var b = c.battery;
            b.capacityMah = hw.power.capacityMah;
            b.internalResistance = hw.power.internalResistance;
            b.vCutoff = hw.power.vCutoff;
            b.vNominal = 7.2f;
            b.idleCurrent = hw.power.idleW / 7.4f;      // Pi 5 + peripherals, idle companion (spec 4.5)
            b.chargeRateC = hw.power.chargeCurrentA / (hw.power.capacityMah / 1000f);
            EditorUtility.SetDirty(b);

            var s = c.sensors;
            s.cliffThreshold = hw.cliff.threshold;
            s.cliffFalsePositive = hw.cliff.falseReading;
            s.cliffDebounceSamples = hw.cliff.debounceNeeded;
            s.cliffDebounceWindow = hw.cliff.debounceWindow;
            s.cliffMaxRange = hw.cliff.maxRange;
            s.cliffRangeNoise = hw.cliff.noise;
            s.cliffHz = hw.cliff.hz;
            s.tofTiltDown = -hw.tof.pitchDeg;
            EditorUtility.SetDirty(s);

            var n = c.nav;
            n.dockPose = new Vector2(0.56f, 0.22f);    // docked robot origin = Dock_D3 origin
            n.dockHeadingDeg = 0f;
            n.dockApproach = new Vector2(0.56f, 0.075f);
            n.dockFootprint = new[]
            {
                new Vector4(0.005f, 0.067f, 0.050f, 0.006f),    // right rail
                new Vector4(0.005f, -0.067f, 0.050f, 0.006f),   // left rail
                new Vector4(0.060f, 0f, 0.003f, 0.07f),         // back wall
            };
            EditorUtility.SetDirty(n);
            ApplyFirmwareV2Values(c);
            ApplyMotionValues(c);
        }

        /// <summary>P3: RP2040 firmware at 200 Hz and the SafetyVeto v2 numbers (spec section 7).</summary>
        public static void ApplyFirmwareV2Values(DeskBuddyConfig c)
        {
            c.sim.firmwareHz = 200f;
            EditorUtility.SetDirty(c.sim);
            var f = c.safety;
            f.reverseOnCliff = 0.03f;
            f.forwardOnRearCliff = 0.03f;
            f.forwardUnlockTurnDeg = 60f;
            // Rear cliffs sit ~11 mm behind the rear track contact: reversing slowly and stopping on the first raw
            // sample keeps the stopping distance (latency + braking) well inside that.
            f.reverseSpeedCap = 0.06f;
            f.rearCliffRawWhileReversing = true;
            f.dropOffSlowSpeed = 0.05f;
            f.tiltLimitDeg = 25f;
            // D3 tracks draw 35-50 % of stall current to accelerate and more to climb the dock ramp, so D2's 25 % flagged
            // ordinary driving as a stall (final test pass). A real stall still trips on the encoder-speed condition.
            f.stallCurrentFraction = 0.65f;
            f.batteryWarnVolts = 6.6f;
            f.socTempLimitC = 85f;
            // Spec 7 config says 1.0 s, but T16 wants the wheels stopped < 1.0 s after the last heartbeat and the ramp-down
            // takes ~0.35 s: 0.5 s (2.5 missed heartbeats at 5 Hz) meets it with margin. Deviation (final test pass).
            f.brainHeartbeatTimeout = 0.5f;
            f.watchdogStopS = 0.2f;   // = STOP_DECEL_S in percy_config.h
            f.watchdogPlugPwm = 0.6f; // = STOP_PLUG_PWM
            f.stopDistance = 0.06f;
            f.slowDistance = 0.12f;
            f.slowSpeed = 0.05f;
            f.stallPwm = 0.4f;
            f.stallSpeedFraction = 0.10f;
            f.stallTime = 0.4f;
            // Motion-stack watchdog: 3 missed brain ticks.
            f.linkTimeout = 3.5f / Mathf.Max(1f, c.behaviour.brainHz);
            EditorUtility.SetDirty(f);
            c.robot.speedDockFinal = 0.03f;
            c.robot.jerkLimit = 8f;     // 0 → 0.8 m/s² in 0.1 s
            EditorUtility.SetDirty(c.robot);
        }

        static void EnsureFolder()
        {
            if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder(D2Dir, "D3");
        }
    }
}
