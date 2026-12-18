using DeskBuddy.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeskBuddy.World
{
    /// <summary>One reading of the room sensors (SHT45 temperature/RH, SCD40 CO₂, VEML7700 lux, mic noise).</summary>
    public struct RoomReading
    {
        /// <summary>Temperature (°C).</summary>
        public float TempC;
        /// <summary>Relative humidity (%).</summary>
        public float Rh;
        /// <summary>CO₂ (ppm).</summary>
        public float Co2;
        /// <summary>Illuminance (lux).</summary>
        public float Lux;
        /// <summary>Noise (dB SPL).</summary>
        public float NoiseDb;
        /// <summary>Sim time of the reading (s).</summary>
        public float Time;
    }

    /// <summary>
    /// The room (spec 10.4): a world simulator. Temperature 21 °C ± 1.5 over the day, window (<c>Y</c>) pulls it toward
    /// 12 °C at 0.15 °C/min; RH 45 ± 5 (higher when rainy); CO₂ 420 outdoors, +25 ppm/min with the user present and the
    /// window shut, −8 %/min toward outdoor when open; lux = sun (lighting preset) + desk lamp (<c>Shift+B</c>) +
    /// monitor; noise 35 dB + talking. The robot reads it only through <see cref="Read"/> (datasheet noise added):
    /// the true state is ground truth and stays inside this simulator.
    /// </summary>
    public class RoomEnvironment : MonoBehaviour
    {
        [Header("Temperature")] public float baseTempC = 21f, dailySwingC = 1.5f, outdoorTempC = 12f, windowRateCPerMin = 0.15f;
        [Header("Humidity")] public float baseRh = 45f, rhSwing = 5f, rainyRhBoost = 12f;
        [Header("CO₂")] public float outdoorCo2 = 420f, co2RisePpmPerMin = 25f, co2VentFracPerMin = 0.08f;
        [Header("Light (lux)")] public float sunLuxDay = 450f, lampLux = 350f, monitorLux = 60f;
        [Header("Noise (dB)")] public float baseNoiseDb = 35f, talkingNoiseDb = 22f;
        [Header("Sensor noise σ (datasheets)")] public float tempNoiseC = 0.1f, rhNoise = 1f, co2Noise = 50f, luxNoiseFrac = 0.05f, noiseNoiseDb = 1.5f;
        [Tooltip("Sim hours per real second (0 = follow the wall clock).")] public float hoursPerSecond;
        [Tooltip("Start hour when hoursPerSecond > 0.")] public float startHour = 10f;
        [Tooltip("Rainy weather profile.")] public bool rainy;
        [Tooltip("Readings per second (SCD40 is slow; we sample everything together).")] public float readHz = 2f;
        public UserAvatar user;
        public LightingPresets lighting;

        /// <summary>The window is open.</summary>
        public bool WindowOpen { get; set; }
        /// <summary>The desk lamp is on.</summary>
        public bool LampOn { get; set; }
        /// <summary>The monitor is on.</summary>
        public bool MonitorOn { get; set; } = true;
        /// <summary>Latest noisy reading (what the robot's sensors report).</summary>
        public RoomReading Latest { get; private set; }

        /// <summary>The active room (one per scene).</summary>
        public static RoomEnvironment Active { get; private set; }

        float _temp, _co2, _next;
        System.Random _rng;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Active = null;

        void OnEnable() => Active = this;
        void OnDisable() { if (Active == this) Active = null; }

        void Start()
        {
            _rng = SimRandom.CreateStream("room");
            _temp = DailyTemp(Hour);
            _co2 = 600f;
            Latest = Sample();
        }

        /// <summary>Hour of day (0..24).</summary>
        public float Hour => hoursPerSecond > 0f ? Mathf.Repeat(startHour + Time.time * hoursPerSecond, 24f) : (float)System.DateTime.Now.TimeOfDay.TotalHours;

        float DailyTemp(float h) => baseTempC + dailySwingC * Mathf.Sin((h - 9f) / 24f * 2f * Mathf.PI);

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && !DeskBuddy.Commands.InputGate.TextInputActive)
            {
                if (kb.yKey.wasPressedThisFrame) { WindowOpen = !WindowOpen; Toasts.Show(WindowOpen ? "Window open" : "Window closed"); }
                if (kb.bKey.wasPressedThisFrame && kb.shiftKey.isPressed) { LampOn = !LampOn; Toasts.Show(LampOn ? "Desk lamp on" : "Desk lamp off"); }
            }
            // Room minutes this frame: real minutes × the speed-up (sim seconds per real second = hoursPerSecond · 3600).
            // (It was × hoursPerSecond · 60, so 72× ran at 1.2× and T19's CO₂ trend drowned in sensor noise.)
            float dtMin = Time.deltaTime / 60f * Mathf.Max(1f, hoursPerSecond * 3600f);
            // Ground truth (world state).
            float target = WindowOpen ? outdoorTempC : DailyTemp(Hour);
            float rate = WindowOpen ? windowRateCPerMin : 0.05f;
            _temp = Mathf.MoveTowards(_temp, target, rate * dtMin);
            bool present = user != null && user.Present;
            if (WindowOpen) _co2 += (outdoorCo2 - _co2) * Mathf.Clamp01(co2VentFracPerMin * dtMin);
            else if (present) _co2 += co2RisePpmPerMin * dtMin;
            else _co2 += (outdoorCo2 + 150f - _co2) * Mathf.Clamp01(0.01f * dtMin);
            _co2 = Mathf.Clamp(_co2, outdoorCo2, 5000f);
            if (Time.time >= _next) { _next = Time.time + 1f / Mathf.Max(0.1f, readHz); Latest = Sample(); }
        }

        RoomReading Sample()
        {
            float h = Hour;
            float rh = baseRh + rhSwing * Mathf.Sin((h - 4f) / 24f * 2f * Mathf.PI) + (rainy ? rainyRhBoost : 0f) + (WindowOpen && rainy ? 5f : 0f);
            float sun = (lighting != null ? lighting.SunFactor : Mathf.Clamp01(Mathf.Sin((h - 6f) / 12f * Mathf.PI))) * sunLuxDay * (rainy ? 0.4f : 1f);
            bool lamp = LampOn || (lighting != null && lighting.LampOn);
            float lux = sun + (lamp ? lampLux : 0f) + (MonitorOn ? monitorLux : 0f);
            bool talking = VoiceSourceSim.Active != null && VoiceSourceSim.Active.Speaking;
            float noise = baseNoiseDb + (talking ? talkingNoiseDb : 0f) + (WindowOpen ? 6f : 0f);
            return new RoomReading
            {
                TempC = _temp + Gauss(tempNoiseC),
                Rh = Mathf.Clamp(rh + Gauss(rhNoise), 0f, 100f),
                Co2 = Mathf.Max(400f, _co2 + Gauss(co2Noise)),
                Lux = Mathf.Max(0f, lux * (1f + Gauss(luxNoiseFrac))),
                NoiseDb = noise + Gauss(noiseNoiseDb),
                Time = Time.time,
            };
        }

        /// <summary>The sensor reading (noisy, sampled at <see cref="readHz"/>).</summary>
        public RoomReading Read() => Latest;

        float Gauss(float sigma) => _rng.NextGaussian(0f, sigma);
    }
}
