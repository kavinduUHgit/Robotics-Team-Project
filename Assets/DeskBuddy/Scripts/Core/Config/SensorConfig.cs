using UnityEngine;

namespace DeskBuddy.Core
{
    /// <summary>Noise and geometry of the simulated sensors (HC-SR04, TCRT5000 cliff IR, TSOP IR receiver).</summary>
    [CreateAssetMenu(menuName = "DeskBuddy/Config/Sensors", fileName = "SensorConfig")]
    public class SensorConfig : ScriptableObject
    {
        [Header("HC-SR04 sonar")]
        [Tooltip("Minimum range (m).")] public float sonarMinRange = 0.02f;
        [Tooltip("Maximum range (m); also returned for no echo / dropout.")] public float sonarMaxRange = 4.0f;
        [Tooltip("Time between measurements (s).")] public float sonarCycle = 0.06f;
        [Tooltip("Reading resolution (m).")] public float sonarResolution = 0.003f;
        [Tooltip("Half-angle of the beam cone (deg).")] public float sonarBeamHalfAngle = 7.5f;
        [Tooltip("Rays on the cone's ring (plus one centre ray).")] public int sonarRingRays = 6;
        [Tooltip("An echo only returns if the ray meets the surface within this angle of its normal (deg).")]
        public float sonarSpecularMaxIncidence = 35f;
        [Tooltip("Noise std-dev constant part (m).")] public float sonarNoiseBase = 0.003f;
        [Tooltip("Noise std-dev growing with distance (fraction of range).")] public float sonarNoisePerMetre = 0.01f;
        [Tooltip("Chance that a reading is lost and returns max range.")] [Range(0f, 1f)] public float sonarDropout = 0.02f;
        [Tooltip("Median filter window (odd).")] public int sonarMedianWindow = 3;

        [Header("Cliff sensors (TCRT5000, facing down)")]
        [Tooltip("No surface within this distance below the sensor = cliff (m).")] public float cliffThreshold = 0.03f;
        [Tooltip("Chance per sample of a wrong 'cliff' reading.")] [Range(0f, 1f)] public float cliffFalsePositive = 0.01f;
        [Tooltip("Consecutive cliff samples needed before the firmware believes it. " +
                 "3 samples at 50 Hz = 60 ms; makes a 1 % false positive need three in a row (1 in a million).")]
        public int cliffDebounceSamples = 3;

        [Header("IR dock beacon and receiver")]
        [Tooltip("Half-angle of each coded beam's fan from the dock's forward axis (deg).")] public float irFanHalfAngle = 60f;
        [Tooltip("Half-width of the band where both codes overlap (deg).")] public float irCentreBand = 3f;
        [Tooltip("Range of the omnidirectional near-field code (m).")] public float irNearField = 0.10f;
        [Tooltip("Receiver half field of view (deg).")] public float irReceiverFov = 70f;
        [Tooltip("Maximum range of the coded beams (m).")] public float irMaxRange = 1.5f;
        [Tooltip("Distance where strength = 1 (m).")] public float irReferenceDistance = 0.10f;
        [Tooltip("Strength below this is not detected.")] public float irMinStrength = 0.01f;
        [Tooltip("Relative noise on the strength reading.")] public float irStrengthNoise = 0.05f;
        [Tooltip("Chance per sample that a code is missed.")] [Range(0f, 1f)] public float irMissChance = 0.03f;
    }
}
