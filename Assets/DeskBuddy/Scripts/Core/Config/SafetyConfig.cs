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
    }
}
