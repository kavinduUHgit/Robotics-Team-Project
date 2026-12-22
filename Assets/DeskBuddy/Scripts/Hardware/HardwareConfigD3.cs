using System;
using UnityEngine;

namespace DeskBuddy.Hardware
{
    /// <summary>
    /// Every number of the D3 hardware in one place (spec section 4 and Appendix A): actuators, sensors,
    /// power and thermal. Device models and the firmware read it; nothing hard-codes these values.
    /// Sections are plain serializable classes so the asset reads like the datasheet table.
    /// </summary>
    [CreateAssetMenu(menuName = "DeskBuddy/D3/Hardware Config", fileName = "HardwareConfig_D3")]
    public class HardwareConfigD3 : ScriptableObject
    {
        /// <summary>Body: mass, centre of mass, track geometry.</summary>
        public BodySection body = new BodySection();
        /// <summary>Pan/tilt servos.</summary>
        public NeckSection neck = new NeckSection();
        /// <summary>N20 motors, DRV8833, encoders.</summary>
        public DriveSection drive = new DriveSection();
        /// <summary>VL53L5CX 8×8 ToF.</summary>
        public TofSection tof = new TofSection();
        /// <summary>VL6180X cliff sensors.</summary>
        public CliffSection cliff = new CliffSection();
        /// <summary>VCNL4040 proximity sensors.</summary>
        public ProximitySection proximity = new ProximitySection();
        /// <summary>ICM-42688-P IMU.</summary>
        public ImuSection imu = new ImuSection();
        /// <summary>MPR121 touch.</summary>
        public TouchSection touch = new TouchSection();
        /// <summary>Microphones and direction of arrival.</summary>
        public MicSection mics = new MicSection();
        /// <summary>IMX219 camera.</summary>
        public CameraSection camera = new CameraSection();
        /// <summary>SSD1309 OLED face.</summary>
        public DisplaySection display = new DisplaySection();
        /// <summary>RGB LED bar and headlights.</summary>
        public LightSection lights = new LightSection();
        /// <summary>Speaker.</summary>
        public SpeakerSection speaker = new SpeakerSection();
        /// <summary>Power budget (section 4.5).</summary>
        public PowerSection power = new PowerSection();
        /// <summary>Pi 5 thermal model.</summary>
        public ThermalSection thermal = new ThermalSection();

        /// <summary>Body numbers.</summary>
        [Serializable]
        public class BodySection
        {
            [Tooltip("Total mass (kg).")] public float massKg = 0.46f;
            [Tooltip("Mass of the root link alone (kg): total minus wheels and head links.")] public float rootMassKg = 0.380f;
            [Tooltip("Centre of mass in root space (m).")] public Vector3 centreOfMass = new Vector3(0f, 0.031f, 0.004f);
            [Tooltip("Box the root's inertia tensor is computed from (m).")] public Vector3 inertiaBox = new Vector3(0.10f, 0.055f, 0.10f);
            [Tooltip("Linear and angular damping of every link.")] public float damping = 0.05f;
            [Tooltip("Sprocket radius to the lug tips (m).")] public float trackRadius = 0.016f;
            [Tooltip("Distance between the two track centres (m).")] public float trackSpacing = 0.100f;
            [Tooltip("Sprocket axles ahead/behind the centre (m).")] public float axleHalf = 0.036f;
            [Tooltip("Road wheels ahead/behind the centre (m).")] public float roadWheelZ = 0.012f;
            [Tooltip("Height of the axles (m).")] public float axleHeight = 0.016f;
            [Tooltip("Belt width (m).")] public float beltWidth = 0.012f;
            [Tooltip("Mass of each wheel link (kg).")] public float wheelMassKg = 0.004f;
            [Tooltip("Bottom of the hull colliders above the ground (m).")] public float hullBottom = 0.004f;
        }

        /// <summary>Servo numbers (ES9051-class micro digital servo).</summary>
        [Serializable]
        public class NeckSection
        {
            [Tooltip("Pan hard limits (deg, + = look right).")] public Vector2 panHardDeg = new Vector2(-90f, 90f);
            [Tooltip("Pan soft limits the firmware enforces (deg).")] public Vector2 panSoftDeg = new Vector2(-88f, 88f);
            [Tooltip("Tilt hard limits (deg, + = look up).")] public Vector2 tiltHardDeg = new Vector2(-20f, 30f);
            [Tooltip("Tilt soft limits (deg).")] public Vector2 tiltSoftDeg = new Vector2(-19f, 29f);
            [Tooltip("Commanded speed limit (deg/s).")] public float maxSpeedDps = 360f;
            [Tooltip("Servo's own top speed (deg/s).")] public float servoMaxSpeedDps = 600f;
            [Tooltip("Acceleration limit (deg/s²).")] public float accelDps2 = 3000f;
            [Tooltip("Dead band: commands closer than this to the current target are ignored (deg).")] public float deadbandDeg = 1.0f;
            [Tooltip("PWM resolution (deg).")] public float pwmResolutionDeg = 0.5f;
            [Tooltip("Blocked longer than this → stall flag (s).")] public float stallTimeS = 0.3f;
            [Tooltip("Power while a servo moves (W).")] public float movingPowerW = 0.15f;
            [Tooltip("Joint drive stiffness (N·m/rad).")] public float driveStiffness = 2000f;
            [Tooltip("Joint drive damping (N·m per rad/s).")] public float driveDamping = 40f;
            [Tooltip("Servo torque limit (N·m).")] public float forceLimit = 0.08f;
            [Tooltip("Pan link mass (kg).")] public float panMassKg = 0.012f;
            [Tooltip("Head (tilt) link mass (kg).")] public float headMassKg = 0.030f;
            [Tooltip("Manual (I/J/K/L) jog speed (deg/s).")] public float manualJogDps = 90f;
        }

        /// <summary>Track drive numbers.</summary>
        [Serializable]
        public class DriveSection
        {
            [Tooltip("Motor rated voltage (V).")] public float ratedVoltage = 6f;
            [Tooltip("No-load speed at the rated voltage (rpm).")] public float ratedRpm = 150f;
            [Tooltip("Stall torque at the sprocket at the rated voltage (N·m).")] public float stallTorque = 0.12f;
            [Tooltip("Stall current (A).")] public float stallCurrent = 0.7f;
            [Tooltip("No-load current (A).")] public float noLoadCurrent = 0.06f;
            [Tooltip("Gearbox efficiency.")] public float gearboxEfficiency = 0.65f;
            [Tooltip("DRV8833 voltage drop (V).")] public float driverDrop = 0.3f;
            [Tooltip("DRV8833 current limit per channel (A).")] public float driverCurrentLimit = 1.5f;
            [Tooltip("PWM dead band (fraction).")] public float pwmDeadband = 0.12f;
            [Tooltip("Encoder counts per sprocket revolution.")] public int countsPerRev = 1200;
            [Tooltip("Encoder slip noise on wood (fraction).")] public float slipNoiseWood = 0.01f;
            [Tooltip("Encoder slip noise on paper (fraction).")] public float slipNoisePaper = 0.04f;
            [Tooltip("Top track speed (m/s).")] public float topSpeed = 0.24f;
            [Tooltip("Normal speed cap (m/s).")] public float normalCap = 0.15f;
            [Tooltip("Careful speed cap (m/s).")] public float carefulCap = 0.08f;
            [Tooltip("Docking final speed (m/s).")] public float dockFinal = 0.03f;
            [Tooltip("Acceleration limit (m/s²).")] public float accel = 0.8f;
        }

        /// <summary>VL53L5CX numbers.</summary>
        [Serializable]
        public class TofSection
        {
            [Tooltip("Zones per side.")] public int zones = 8;
            [Tooltip("Square field of view (deg).")] public float fovDeg = 45f;
            [Tooltip("Frame rate at 8×8 (Hz).")] public float hz8x8 = 15f;
            [Tooltip("Frame rate at 4×4 (Hz).")] public float hz4x4 = 60f;
            [Tooltip("Mount pitch (deg, negative = down).")] public float pitchDeg = -5f;
            [Tooltip("Minimum range (m).")] public float minRange = 0.02f;
            [Tooltip("Maximum range (m).")] public float maxRange = 4.0f;
            [Tooltip("Maximum range in bright light (m).")] public float brightMaxRange = 2.5f;
            [Tooltip("Lux above which the range shrinks.")] public float brightLux = 2000f;
            [Tooltip("Noise: σ = a + b·range (m).")] public Vector2 noise = new Vector2(0.003f, 0.015f);
            [Tooltip("Sub-rays per zone side (3 → 3×3).")] public int subRays = 3;
            [Tooltip("delta below this = obstacle (mm).")] public float obstacleDeltaMm = -15f;
            [Tooltip("delta above this in the bottom row = drop-off (mm).")] public float dropoffDeltaMm = 40f;
            [Tooltip("Obstacle closer than this blocks forward motion (m).")] public float stopM = 0.06f;
            [Tooltip("Obstacle closer than this caps speed (m).")] public float slowM = 0.12f;
            [Tooltip("Current while ranging (A).")] public float currentA = 0.015f;
        }

        /// <summary>VL6180X numbers.</summary>
        [Serializable]
        public class CliffSection
        {
            [Tooltip("Range (m).")] public float maxRange = 0.10f;
            [Tooltip("Sample rate (Hz).")] public float hz = 50f;
            [Tooltip("Noise σ (m).")] public float noise = 0.001f;
            [Tooltip("Farther than this = cliff (m).")] public float threshold = 0.020f;
            [Tooltip("Chance of a false reading per sample.")] public float falseReading = 0.005f;
            [Tooltip("Debounce: cliff when this many of the last window samples say so.")] public int debounceNeeded = 2;
            [Tooltip("Debounce window (samples).")] public int debounceWindow = 3;
            [Tooltip("Forced reverse after a front cliff (m).")] public float reverseM = 0.03f;
        }

        /// <summary>VCNL4040 numbers.</summary>
        [Serializable]
        public class ProximitySection
        {
            [Tooltip("Range (m).")] public float maxRange = 0.20f;
            [Tooltip("Rate (Hz).")] public float hz = 20f;
            [Tooltip("Counts at the reference distance for albedo 1.")] public float countsAtRef = 4000f;
            [Tooltip("Reference distance (m).")] public float refDistance = 0.02f;
            [Tooltip("Relative noise.")] public float noise = 0.03f;
            [Tooltip("Yaw of each sensor off the centre line (deg).")] public float yawDeg = 25f;
            [Tooltip("Half angle of the emitter cone (deg).")] public float coneHalfDeg = 20f;
            [Tooltip("Counts above this = something close (firmware threshold).")] public float obstacleCounts = 1500f;
            [Tooltip("Albedo of a surface with no SurfaceAlbedo component.")] public float defaultAlbedo = 0.5f;
        }

        /// <summary>ICM-42688-P numbers.</summary>
        [Serializable]
        public class ImuSection
        {
            [Tooltip("Sample rate (Hz).")] public float hz = 200f;
            [Tooltip("Gyro noise density (deg/s/√Hz).")] public float gyroNoiseDensity = 0.0028f;
            [Tooltip("Gyro bias random walk (deg/s per √s).")] public float gyroBiasWalk = 0.002f;
            [Tooltip("Initial gyro bias after calibration (deg/s, 1σ).")] public float gyroBias = 0.02f;
            [Tooltip("Accel noise density (g/√Hz).")] public float accelNoiseDensity = 70e-6f;
            [Tooltip("Gyro drift with temperature (deg/s per °C).")] public float tempDrift = 0.01f;
            [Tooltip("Picked up: |a| off 1 g by more than this (g).")] public float pickupG = 0.3f;
            [Tooltip("…for longer than this (s).")] public float pickupTimeS = 0.2f;
            [Tooltip("Shake: more than this many reversals…")] public int shakeReversals = 3;
            [Tooltip("…within this window (s).")] public float shakeWindowS = 1.0f;
            [Tooltip("Bump: jerk above this (g/s), on the low-passed acceleration. Normal driving peaks at 50-75 g/s (measured).")] public float bumpJerk = 150f;
            [Tooltip("Low-pass corner of the acceleration the event detector uses (Hz): track vibration is not a bump.")] public float eventLpfHz = 15f;
            [Tooltip("Tilt above this = unsafe (deg).")] public float unsafeTiltDeg = 25f;
            [Tooltip("Tilt estimate: complementary filter; the accelerometer corrects the gyro-propagated 'up' with this time constant (s). " +
                     "Bumps and braking (short |a| transients) then don't read as tilt; a real tip shows at once through the gyro.")]
            public float tiltFilterTauS = 0.5f;
            [Tooltip("…and only while |a| is within this of 1 g (g): a jolting accelerometer says little about gravity.")]
            public float tiltAccelTrustG = 0.1f;
            [Tooltip("Firmware gyro-bias tracking (zero-velocity update): the robot counts as still after this long with the motors " +
                     "off and both encoders at rest (s). Temperature drift (0.01 °/s/°C) is ~0.35 °/s on a warm SoC otherwise.")]
            public float gyroBiasStillS = 0.25f;
            [Tooltip("…then the yaw-rate bias estimate follows the reading with this time constant (s).")]
            public float gyroBiasTauS = 1.0f;
            [Tooltip("Largest reading that can be bias (deg/s; datasheet ±0.5 plus temperature drift). Anything faster with the motors off " +
                     "is the body really moving (sliding off something, being handled) and must not be learnt as bias.")]
            public float gyroBiasMaxDps = 1.0f;
        }

        /// <summary>MPR121 numbers.</summary>
        [Serializable]
        public class TouchSection
        {
            [Tooltip("Pat: shorter than this (s).")] public float patMaxS = 0.3f;
            [Tooltip("Hold: longer than this (s).")] public float holdMinS = 1.0f;
            [Tooltip("Stroke: drag at least this far (m).")] public float strokeMinM = 0.020f;
            [Tooltip("Double tap: second tap within this (s).")] public float doubleTapS = 0.35f;
            [Tooltip("Debounce (s).")] public float debounceS = 0.02f;
        }

        /// <summary>Microphone array numbers.</summary>
        [Serializable]
        public class MicSection
        {
            [Tooltip("Mic spacing (m).")] public float baselineM = 0.044f;
            [Tooltip("DoA noise σ (deg).")] public float doaNoiseDeg = 8f;
            [Tooltip("Room noise floor (dB SPL).")] public float noiseFloorDb = 35f;
            [Tooltip("Speech level at 1 m (dB SPL).")] public float speechDbAt1m = 60f;
            [Tooltip("Sound-event classifier: mean score for a clear ringtone (0-1).")] public float soundScoreMean = 0.75f;
            [Tooltip("Sound-event classifier: score spread (σ).")] public float soundScoreSigma = 0.15f;
        }

        /// <summary>IMX219 numbers.</summary>
        [Serializable]
        public class CameraSection
        {
            [Tooltip("Horizontal FoV (deg).")] public float hFovDeg = 62.2f;
            [Tooltip("Vertical FoV (deg).")] public float vFovDeg = 48.8f;
            [Tooltip("Stream size (px).")] public Vector2Int stream = new Vector2Int(640, 480);
            [Tooltip("Photo size (px).")] public Vector2Int photo = new Vector2Int(1640, 1232);
            [Tooltip("Stream frame rate (fps).")] public float streamFps = 8f;
            [Tooltip("Near clip (m).")] public float nearClip = 0.01f;
            [Tooltip("Far clip (m).")] public float farClip = 10f;
        }

        /// <summary>OLED numbers.</summary>
        [Serializable]
        public class DisplaySection
        {
            [Tooltip("Mono resolution (px).")] public Vector2Int mono = new Vector2Int(128, 64);
            [Tooltip("Colour option resolution (px).")] public Vector2Int colour = new Vector2Int(320, 240);
            [Tooltip("Mono refresh (fps).")] public float monoFps = 60f;
            [Tooltip("Colour refresh (fps).")] public float colourFps = 30f;
            [Tooltip("Pixel colour (white/cyan/amber OLED).")] public Color tint = new Color(0.75f, 0.95f, 1f);
            [Tooltip("Emission multiplier of the lit pixels (HDR).")] public float emission = 2.2f;
            [Tooltip("Active area (m).")] public Vector2 activeArea = new Vector2(0.055f, 0.0275f);
        }

        /// <summary>LED numbers.</summary>
        [Serializable]
        public class LightSection
        {
            [Tooltip("RGB LEDs on the bar.")] public int ledCount = 8;
            [Tooltip("LED pitch (m).")] public float ledPitch = 0.00375f;
            [Tooltip("Gamma.")] public float gamma = 2.2f;
            [Tooltip("Headlight colour temperature (K).")] public float headlightKelvin = 4000f;
            [Tooltip("Headlight range (m).")] public float headlightRange = 0.6f;
            [Tooltip("Headlight cone (deg).")] public float headlightAngle = 40f;
            [Tooltip("Headlight intensity at full level.")] public float headlightIntensity = 0.6f;
            [Tooltip("Bar glow light range (m).")] public float glowRange = 0.05f;
            [Tooltip("Bar glow light intensity at full brightness (the light sits ~1 cm from the shell: keep it tiny).")] public float glowIntensity = 0.004f;
            [Tooltip("Emission multiplier of a lit LED (HDR).")] public float ledEmission = 4f;
        }

        /// <summary>Speaker numbers.</summary>
        [Serializable]
        public class SpeakerSection
        {
            [Tooltip("High-pass corner (Hz).")] public float highPassHz = 300f;
            [Tooltip("Low-pass corner (Hz).")] public float lowPassHz = 8000f;
            [Tooltip("Max level at 10 cm (dB SPL).")] public float maxDbAt10cm = 85f;
            [Tooltip("AudioSource min distance (m).")] public float minDistance = 0.1f;
        }

        /// <summary>Power budget (W at the battery, after the 90 % buck).</summary>
        [Serializable]
        public class PowerSection
        {
            [Tooltip("Sleep on the dock (W).")] public float sleepW = 3.2f;
            [Tooltip("Idle companion (W).")] public float idleW = 7.2f;
            [Tooltip("Listening + vision (W).")] public float listeningW = 9.2f;
            [Tooltip("LLM generating (W).")] public float llmW = 14.9f;
            [Tooltip("Usable pack energy (Wh).")] public float usableWh = 21f;
            [Tooltip("Pack capacity (mAh).")] public float capacityMah = 3500f;
            [Tooltip("Pack internal resistance (Ω).")] public float internalResistance = 0.12f;
            [Tooltip("Dock charge current (A).")] public float chargeCurrentA = 1.5f;
            [Tooltip("Warning voltage (V).")] public float vWarn = 6.6f;
            [Tooltip("Cut-off voltage (V).")] public float vCutoff = 6.4f;
        }

        /// <summary>Thermal numbers.</summary>
        [Serializable]
        public class ThermalSection
        {
            [Tooltip("Thermal resistance with the active cooler at full fan (°C/W).")] public float rthCPerW = 4.0f;
            [Tooltip("Thermal resistance with the fan off (°C/W).")] public float rthFanOffCPerW = 7.0f;
            [Tooltip("Room temperature (°C).")] public float ambientC = 25f;
            [Tooltip("Time constant (s).")] public float tauS = 60f;
            [Tooltip("Fan steps (°C).")] public float[] fanStepsC = { 50f, 60f, 67.5f, 75f };
            [Tooltip("Throttle above (°C).")] public float throttleC = 85f;
            [Tooltip("LLM speed factor when throttled.")] public float throttleFactor = 0.6f;
            [Tooltip("Share of the electrical power that heats the SoC.")] public float socShare = 0.7f;
        }
    }
}
