using UnityEngine;

namespace DeskBuddy.Core
{
    /// <summary>2S LiPo battery and charger values.</summary>
    [CreateAssetMenu(menuName = "DeskBuddy/Config/Battery", fileName = "BatteryConfig")]
    public class BatteryConfig : ScriptableObject
    {
        [Header("Pack")]
        [Tooltip("Cells in series.")] public int cells = 2;
        [Tooltip("Capacity (mAh).")] public float capacityMah = 500f;
        [Tooltip("Open-circuit voltage at 100 % (V).")] public float vFull = 8.4f;
        [Tooltip("Nominal voltage (V).")] public float vNominal = 7.4f;
        [Tooltip("Cut-off voltage: below this the firmware shuts down (V).")] public float vCutoff = 6.4f;
        [Tooltip("Pack internal resistance (Ω); makes the voltage sag under load.")] public float internalResistance = 0.15f;

        [Tooltip("Open-circuit voltage curve: x = state of charge 0..1, y = volts. Typical 2S LiPo shape.")]
        public AnimationCurve ocvCurve = new AnimationCurve(
            new Keyframe(0.00f, 6.40f), new Keyframe(0.05f, 6.90f), new Keyframe(0.10f, 7.10f),
            new Keyframe(0.20f, 7.30f), new Keyframe(0.40f, 7.45f), new Keyframe(0.50f, 7.55f),
            new Keyframe(0.60f, 7.65f), new Keyframe(0.80f, 7.95f), new Keyframe(0.90f, 8.15f),
            new Keyframe(1.00f, 8.40f));

        [Header("Loads")]
        [Tooltip("Arduino + sensors + LED current when idle (A).")] public float idleCurrent = 0.06f;

        [Header("Thresholds (%)")]
        public float lowPercent = 30f;
        public float criticalPercent = 15f;

        [Header("Charging (CC/CV)")]
        [Tooltip("Constant-current charge rate as a multiple of capacity (C).")] public float chargeRateC = 0.5f;
        [Tooltip("State of charge (%) where constant current changes to the tapering constant-voltage phase.")]
        public float ccToCvPercent = 80f;
        [Tooltip("Charging stops when the taper current falls below this (C).")] public float terminationC = 0.05f;

        [Header("Measurement")]
        [Tooltip("ADC noise on the battery voltage reading (V, std-dev).")] public float adcNoise = 0.01f;

        [Header("Demo mode")]
        [Tooltip("Battery drain/charge speed-up while SimClock demo mode is on. " +
                 "30 makes a full pack last about 4 minutes of mixed driving.")]
        public float demoDrainMultiplier = 30f;

        /// <summary>Capacity in coulombs (A·s).</summary>
        public float CapacityCoulombs => capacityMah * 3.6f;

        /// <summary>Open-circuit voltage for a state of charge (0..1).</summary>
        public float OpenCircuitVoltage(float soc) => ocvCurve.Evaluate(Mathf.Clamp01(soc));

        /// <summary>
        /// Inverse of the OCV curve: estimate state of charge (0..1) from a resting voltage.
        /// Bisection works because the curve only goes up.
        /// </summary>
        public float StateOfChargeFromVoltage(float volts)
        {
            float lo = 0f, hi = 1f;
            for (int i = 0; i < 20; i++)
            {
                float mid = 0.5f * (lo + hi);
                if (OpenCircuitVoltage(mid) < volts) lo = mid; else hi = mid;
            }
            return 0.5f * (lo + hi);
        }
    }
}
