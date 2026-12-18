using UnityEngine;

namespace DeskBuddy.Core
{
    /// <summary>Firmware safety-veto thresholds.</summary>
    [CreateAssetMenu(menuName = "DeskBuddy/Config/Safety", fileName = "SafetyConfig")]
    public class SafetyConfig : ScriptableObject
    {
        [Header("Sonar")]
        [Tooltip("Filtered sonar below this blocks forward motion (m).")] public float stopDistance = 0.06f;
        [Tooltip("Filtered sonar below this caps forward speed (m).")] public float slowDistance = 0.12f;
        [Tooltip("Forward speed cap inside slowDistance (m/s).")] public float slowSpeed = 0.05f;

        [Header("Cliff")]
        [Tooltip("Distance to reverse after a front cliff (m).")] public float reverseOnCliff = 0.03f;
        [Tooltip("Speed of the forced reverse (m/s).")] public float reverseSpeed = 0.05f;
        [Tooltip("Turn (deg, from encoders) the brain must make before forward motion is unlocked.")]
        public float forwardUnlockTurnDeg = 45f;
        [Tooltip("Give up the forced reverse after this long (s), e.g. if the robot is stuck.")]
        public float reverseTimeout = 1.5f;

        [Header("Stall detection")]
        [Tooltip("PWM fraction above which a stall is possible.")] public float stallPwm = 0.4f;
        [Tooltip("Encoder speed below this fraction of the expected speed counts as stalled.")]
        public float stallSpeedFraction = 0.10f;
        [Tooltip("Winding current above this fraction of the rated stall current also counts (tyres slipping against an obstacle; normal driving uses under 5 %).")]
        public float stallCurrentFraction = 0.25f;
        [Tooltip("How long the condition must last (s).")] public float stallTime = 0.4f;
        [Tooltip("Motors stay off this long after a stall (s).")] public float stallHoldTime = 0.5f;
        [Tooltip("Add-on sensors feed the forward veto with obstacles inside the robot's width plus this margin (m).")]
        public float pathMargin = 0.01f;
        [Tooltip("...unless the dock beam is this strong: then what is ahead is the dock's ramp and rails.")]
        public float addOnVetoIgnoreIrStrength = 0.3f;
        [Tooltip("Slip check: window (s). Wheels turning while the sonar distance doesn't change = high-centred or slipping.")]
        public float slipWindow = 1.0f;
        [Tooltip("Slip check: the wheels must have rolled at least this far in the window (m).")] public float slipMinTravel = 0.04f;
        [Tooltip("Slip check: flagged when the sonar distance changed by less than this fraction of the wheel travel.")]
        public float slipSonarRatio = 0.3f;
        [Tooltip("Slip check: only with a steady echo nearer than this (m); further away the echo is too noisy.")]
        public float slipMaxRange = 0.5f;

        [Header("Link watchdog")]
        [Tooltip("Stop if no motor request arrives from the brain for this long (s), e.g. Bluetooth dropped.")]
        public float linkTimeout = 0.5f;

        [Header("Events")]
        [Tooltip("The same veto reason is not re-published more often than this (s).")]
        public float eventRepeatInterval = 1.0f;

        [Header("D3 (SafetyVeto v2)")]
        [Tooltip("Distance of the forced forward after a rear cliff (m). 0 = D2 (a back edge only blocks reversing).")] public float forwardOnRearCliff = 0f;
        [Tooltip("Reverse speed cap (m/s): the rear cliff sensors sit close behind the rear track contact, so reversing " +
                 "must stop within a few mm. 0 = no separate cap (D2).")]
        public float reverseSpeedCap = 0f;
        [Tooltip("While reversing, stop on the first raw rear-cliff sample instead of waiting for the debounce.")]
        public bool rearCliffRawWhileReversing = false;
        [Tooltip("Speed cap while the ToF sees a drop-off ahead (m/s).")] public float dropOffSlowSpeed = 0.05f;
        [Tooltip("Tilt beyond this = treat as picked up (deg). 0 = off.")] public float tiltLimitDeg = 0f;
        [Tooltip("Battery warning below this voltage (V). 0 = off.")] public float batteryWarnVolts = 0f;
        [Tooltip("SoC temperature limit (°C). 0 = off.")] public float socTempLimitC = 0f;
        [Tooltip("Brain heartbeat older than this while it owns an action = brain lost (s).")] public float brainHeartbeatTimeout = 1.0f;
        [Tooltip("Watchdog stop: the wheels ramp to 0 within this (s), like the RP2040's STOP_DECEL_S. 0 = normal accel ramp.")]
        public float watchdogStopS = 0.2f;
        [Tooltip("Watchdog stop: after the ramp, drive against remaining wheel motion with at most this PWM (active braking). 0 = brake only.")]
        public float watchdogPlugPwm = 0.6f;
        [Tooltip("Size of the safety event log kept for telemetry and the panel.")] public int eventLogSize = 32;
    }
}
