using System;
using UnityEngine;

namespace DeskBuddy.Motion
{
    /// <summary>
    /// D3 motion-stack and attention tunables (spec section 8): pose estimator, look-at, attention salience,
    /// action server, docking v2 and motion primitives. One asset: Config/D3/MotionConfig_D3.asset.
    /// </summary>
    [CreateAssetMenu(menuName = "DeskBuddy/D3/Motion Config", fileName = "MotionConfig_D3")]
    public class MotionConfigD3 : ScriptableObject
    {
        /// <summary>Pose estimator.</summary>
        public EstimatorSection estimator = new EstimatorSection();
        /// <summary>Look-at controller.</summary>
        public LookAtSection lookAt = new LookAtSection();
        /// <summary>Attention salience.</summary>
        public AttentionSection attention = new AttentionSection();
        /// <summary>Action server.</summary>
        public ActionSection actions = new ActionSection();
        /// <summary>Docking v2.</summary>
        public DockSection dock = new DockSection();
        /// <summary>Motion primitives.</summary>
        public PrimitiveConfig primitives = new PrimitiveConfig();

        /// <summary>Pose estimator numbers.</summary>
        [Serializable]
        public class EstimatorSection
        {
            [Tooltip("Complementary filter: weight of the gyro in the heading change (0..1).")] [Range(0f, 1f)] public float gyroWeight = 0.98f;
            [Tooltip("Position variance added per metre driven (m²/m).")] public float posVarPerMetre = 0.0004f;
            [Tooltip("Heading variance added per radian turned (rad²/rad).")] public float headVarPerRad = 0.0003f;
            [Tooltip("Heading variance added per second from gyro bias (rad²/s).")] public float headVarPerSecond = 0.000005f;
            [Tooltip("Position σ after a dock re-localise (m).")] public float dockedSigma = 0.003f;
        }

        /// <summary>Look-at numbers.</summary>
        [Serializable]
        public class LookAtSection
        {
            [Tooltip("Eyes lead the neck by this much (s).")] public float eyeLeadS = 0.08f;
            [Tooltip("Largest eye offset on the face (deg of gaze).")] public float eyeRangeDeg = 25f;
            [Tooltip("Neck natural frequency (Hz), critically damped.")] public float neckHz = 5f;
            [Tooltip("Ignore target changes smaller than this (deg).")] public float hysteresisDeg = 2f;
            [Tooltip("|pan| beyond this → turn the body (deg).")] public float bodyTurnPanDeg = 70f;
            [Tooltip("The body turns until the target is within this of straight ahead (deg).")] public float bodyTurnKeepDeg = 30f;
            [Tooltip("Idle micro-saccade size (deg).")] public float saccadeDeg = 1.5f;
            [Tooltip("Idle micro-saccade interval (s, min/max).")] public Vector2 saccadeInterval = new Vector2(0.6f, 2.2f);
            [Tooltip("Neck speed limit for look-at moves (deg/s).")] public float neckSpeedDps = 180f;
            [Tooltip("Tracking a moving target: aim this far ahead along its estimated angular velocity (s). Covers the camera " +
                     "pipeline (~0.12 s), half a detection frame and the spring's ramp lag (2/ω).")]
            public float trackLeadS = 0.15f;
            [Tooltip("A same-name target update bigger than this is a jump (new eye lead, velocity reset), not tracking (deg).")]
            public float trackJumpDeg = 15f;
            [Tooltip("Velocity estimate smoothing: weight of the newest update (0-1).")] public float trackVelocityGain = 0.5f;
            [Tooltip("Cap on the estimated target angular speed (deg/s).")] public float trackMaxDps = 120f;
        }

        /// <summary>Attention numbers.</summary>
        [Serializable]
        public class AttentionSection
        {
            [Tooltip("Voice DoA salience.")] public float voice = 0.8f;
            [Tooltip("Voice salience decay time (s).")] public float voiceDecayS = 2f;
            [Tooltip("Face salience.")] public float face = 0.75f;
            [Tooltip("Touch salience.")] public float touch = 1.0f;
            [Tooltip("Touch salience duration (s).")] public float touchS = 1f;
            [Tooltip("Moving object salience.")] public float motion = 0.5f;
            [Tooltip("Brain target salience (look_at / track_face).")] public float brain = 0.9f;
            [Tooltip("Idle glance salience.")] public float idle = 0.1f;
            [Tooltip("Idle glance interval (s, min/max).")] public Vector2 idleInterval = new Vector2(3f, 8f);
            [Tooltip("A new target must beat the current one by this much.")] public float switchMargin = 0.1f;
            [Tooltip("Minimum DoA confidence to count.")] public float minDoaConfidence = 0.15f;
            [Tooltip("Typical talker elevation from the head (deg).")] public float voiceTiltDeg = 12f;
        }

        /// <summary>Action server numbers.</summary>
        [Serializable]
        public class ActionSection
        {
            [Tooltip("Default timeout of a motion action (s).")] public float defaultTimeoutS = 60f;
            [Tooltip("drive_velocity stops if not refreshed within this (s).")] public float driveVelocityDeadmanS = 0.5f;
            [Tooltip("Results kept for status queries.")] public int historySize = 32;
        }

        /// <summary>Docking v2 numbers.</summary>
        [Serializable]
        public class DockSection
        {
            [Tooltip("Use docking v2 (AprilTag) instead of the DESKBUDDY dock behaviour.")] public bool useDockV2 = true;
            [Tooltip("Head pan sweep half-angle in SEARCH (deg).")] public float sweepDeg = 90f;
            [Tooltip("Head pan sweep speed (deg/s).")] public float sweepDps = 60f;
            [Tooltip("Body turns before SEARCH gives up.")] public int searchTurns = 4;
            [Tooltip("Body turn per search step (deg).")] public float searchTurnDeg = 90f;
            [Tooltip("Sightings needed to ACQUIRE.")] public int acquireSightings = 3;
            [Tooltip("Viewpoint on the dock axis (m out) the robot drives to first when, by its own estimate, the tag would be too " +
                     "side-on or too far to read from where it is (or a search found nothing).")]
            public float viewpointDistance = 0.32f;
            [Tooltip("Viewpoints are on an arc at that range, at these angles off the tag's axis (deg); the nearest free one " +
                     "is tried first. Straight out from the dock is the keyboard and mouse on the default desk.")]
            public float[] viewpointAnglesDeg = { 0f, -35f, 35f };
            [Tooltip("…go there first when the estimated view angle onto the tag exceeds this (deg; the detector reads up to 65°).")]
            public float viewpointMaxAngleDeg = 50f;
            [Tooltip("…or the estimated range exceeds this (m).")] public float viewpointMaxRange = 0.6f;
            [Tooltip("Align point distance out on the dock axis (m).")] public float alignDistance = 0.18f;
            [Tooltip("Align point tolerance (m).")] public float alignTolerance = 0.015f;
            [Tooltip("Align heading tolerance (deg).")] public float alignHeadingDeg = 4f;
            [Tooltip("Approach (visual servo) speed (m/s).")] public float approachSpeed = 0.06f;
            [Tooltip("Head tilt during the approach (deg, - = down).")] public float approachTiltDeg = -15f;
            [Tooltip("Visual servo gain on the bearing to the tag.")] public float bearingGain = 2.0f;
            [Tooltip("Visual servo gain on the lateral offset from the dock axis (rad/s per m).")] public float lateralGain = 12f;
            [Tooltip("Switch to FINAL when the robot is this far from the docked pose (m).")] public float finalDistance = 0.08f;
            [Tooltip("FINAL speed (m/s).")] public float finalSpeed = 0.03f;
            [Tooltip("FINAL gives up after this long without contact (s).")] public float finalTimeoutS = 6f;
            [Tooltip("Back off this far before a retry (m).")] public float backoff = 0.08f;
            [Tooltip("Retries before failing.")] public int retries = 3;
            [Tooltip("Timeout per state (s): search, acquire, align, approach.")] public Vector4 stateTimeouts = new Vector4(60f, 5f, 25f, 15f);   // search: 4 sweeps + 4 turns take ~45 s
        }
    }

    /// <summary>Motion primitive parameters (spec 8.7). Amplitudes in degrees / metres, times in seconds.</summary>
    [Serializable]
    public class PrimitiveConfig
    {
        [Tooltip("nod_yes: tilt amplitude, cycles, period.")] public Vector3 nod = new Vector3(12f, 2f, 0.45f);
        [Tooltip("shake_no: pan amplitude, cycles, period.")] public Vector3 shake = new Vector3(20f, 2f, 0.5f);
        [Tooltip("maybe: roll-like tilt+pan amplitude, period.")] public Vector2 maybe = new Vector2(10f, 0.8f);
        [Tooltip("look_around: pan extent, dwell.")] public Vector2 lookAround = new Vector2(60f, 0.6f);
        [Tooltip("look_down_at_desk: tilt, hold.")] public Vector2 lookDown = new Vector2(-25f, 1.2f);
        [Tooltip("stretch: tilt up, hold.")] public Vector2 stretch = new Vector2(20f, 1.0f);
        [Tooltip("shy_turn: pan away, tilt down, hold.")] public Vector3 shy = new Vector3(35f, -12f, 1.2f);
        [Tooltip("wiggle: turn rate (rad/s), cycles, period.")] public Vector3 wiggle = new Vector3(1.6f, 3f, 0.3f);
        [Tooltip("happy_bounce: speed (m/s), cycles, period.")] public Vector3 bounce = new Vector3(0.05f, 3f, 0.3f);
        [Tooltip("startle_back: speed (m/s), duration, head tilt.")] public Vector3 startle = new Vector3(0.06f, 0.35f, 15f);
        [Tooltip("dizzy: turn rate (rad/s), duration, head sway.")] public Vector3 dizzy = new Vector3(2.5f, 1.6f, 15f);
        [Tooltip("peek_edge: creep speed, creep time, head tilt.")] public Vector3 peek = new Vector3(0.02f, 0.8f, -30f);
        [Tooltip("spin_360: turn rate (rad/s).")] public float spinRate = 2.5f;
        [Tooltip("dance_step: speed, turn rate, beat (s).")] public Vector3 dance = new Vector3(0.05f, 2f, 0.4f);
        [Tooltip("bow: tilt, hold.")] public Vector2 bow = new Vector2(-30f, 0.8f);
    }
}
