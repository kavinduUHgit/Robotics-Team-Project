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
        [Tooltip("Debounce window (samples): cliff when cliffDebounceSamples of the last N say so. " +
                 "N = cliffDebounceSamples means consecutive (D2); D3's VL6180X uses 2 of 3.")]
        public int cliffDebounceWindow = 3;
        [Tooltip("Ranging cliff sensors (VL6180X): longest range reported (m). 0 = reflectance sensor that only sees up to cliffThreshold (D2).")]
        public float cliffMaxRange = 0f;
        [Tooltip("Ranging cliff sensors: range noise σ (m).")] public float cliffRangeNoise = 0f;
        [Tooltip("Cliff sample rate (Hz); 0 = every firmware tick. D3's VL6180X runs at 50 Hz.")] public float cliffHz = 0f;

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

        [Header("Add-on: 360° LiDAR (LDROBOT LD06)")]
        [Tooltip("Full scans per second (LD06: 10 Hz).")] public float lidarHz = 10f;
        [Tooltip("Beams per scan (LD06: ~450 at 10 Hz; 360 here, 1° apart).")] public int lidarBeams = 360;
        [Tooltip("Shortest range it reports (m).")] public float lidarMinRange = 0.02f;
        [Tooltip("Longest range it reports (m); the LD06 does 12 m, the desk needs far less.")] public float lidarMaxRange = 3f;
        [Tooltip("Range noise: a + b × range (m, 1σ). LD06 datasheet: ±10 mm below 0.3 m, ~±3 % beyond.")]
        public Vector2 lidarNoise = new Vector2(0.005f, 0.01f);
        [Tooltip("Chance a beam returns nothing (dark or shiny surface).")] [Range(0f, 1f)] public float lidarDropout = 0.03f;
        [Tooltip("Beams hitting a surface more side-on than this (deg from its normal) bounce away: no return.")]
        public float lidarMaxIncidence = 80f;

        [Tooltip("Battery current of the LiDAR (A): 5 V × 180 mA through a ~90 % buck from the 7.4 V pack. Its motor spins whenever it is on.")]
        public float lidarCurrent = 0.135f;

        [Header("Add-on: front multizone ToF (ST VL53L5CX), tilted down for low objects and drop-offs")]
        [Tooltip("Frames per second (VL53L5CX 8×8: up to 15 Hz).")] public float tofHz = 15f;
        [Tooltip("Zones per side (8 → 8×8 = 64).")] public int tofZones = 8;
        [Tooltip("Square field of view (deg). VL53L5CX: 45° × 45°.")] public float tofFov = 45f;
        [Tooltip("Tilt below level (deg): the middle of the view meets the desk a few cm ahead.")] public float tofTiltDown = 22f;
        [Tooltip("Longest range used (m).")] public float tofMaxRange = 0.6f;
        [Tooltip("Range noise: a + b × range (m, 1σ). ST quotes ~±5 % accuracy; per-frame repeatability is better, a few mm at desk distances.")] public Vector2 tofNoise = new Vector2(0.0015f, 0.01f);
        [Tooltip("A return at least this far above the desk plane (m) is a low object. The flat mouse pad is 4 mm; the phone 8 mm.")]
        public float tofLowObjectHeight = 0.006f;
        [Tooltip("A return this much longer than the desk would be (fraction), or none at all, means the desk ends there.")]
        public float tofDropOffFactor = 1.4f;
        [Tooltip("Frames averaged per zone before it is judged (noise rejection; 3 at 15 Hz = 0.2 s).")] public int tofConfirmFrames = 3;
        [Tooltip("Only zones whose desk point is this close are used for drop-offs (m): far zones are too sensitive to the body pitching.")]
        public float tofDeskMaxRange = 0.2f;
        [Tooltip("Tilt error the interpretation tolerates (deg): the low-object height threshold grows with range by tan of this. The tilt comes from the IMU's accelerometer, filtered, and is off by a fraction of a degree when the robot speeds up or brakes.")]
        public float tofPitchToleranceDeg = 0.6f;
        [Tooltip("Above this tilt from the resting pose (deg) the ToF is not interpreted at all: the robot is riding over something (a wheel on the phone tips it 4–6°) and the desk is not where the zones expect it.")]
        public float tofMaxTiltDeg = 2f;
        [Tooltip("Time constant of the firmware's low-pass on the accelerometer (s): smooths out speeding up and braking, keeps the slow tilt.")]
        public float tiltFilterTime = 0.15f;

        [Tooltip("Battery current of the ToF while ranging (A): ~100 mW at 3.3 V.")] public float tofCurrent = 0.015f;

        [Header("Add-on: IMU (MPU-6050 z-axis gyro + accelerometer)")]
        [Tooltip("Battery current of the gyro (A).")] public float gyroCurrent = 0.002f;
        [Tooltip("Rate noise (deg/s, 1σ per sample at 50 Hz). Datasheet 0.005 °/s/√Hz → ~0.035 °/s.")] public float gyroNoise = 0.035f;
        [Tooltip("Bias left after the start-up calibration (deg/s, 1σ): what makes the heading creep.")] public float gyroBias = 0.03f;
        [Tooltip("Bias random walk (deg/s per √s).")] public float gyroBiasWalk = 0.002f;
        [Tooltip("Accelerometer noise per axis (g, 1σ per sample). Datasheet 400 µg/√Hz → ~0.003 g at 50 Hz.")] public float accelNoise = 0.003f;
    }
}
