using System;
using DeskBuddy.Core;
using DeskBuddy.Firmware;
using UnityEngine;

namespace DeskBuddy.Hardware
{
    /// <summary>
    /// INA219 on the pack (spec 6.2): bus voltage and current as the real chip would report them (quantised, noisy),
    /// read from the battery model the firmware runs. 10 Hz.
    /// </summary>
    public class PowerMonitor : DeviceBehaviour, ISensorDevice<Ina219Reading>
    {
        [Tooltip("Firmware loop (owns the battery model).")] public FirmwareLoop firmware;
        [Tooltip("Readings per second.")] public float hz = 10f;
        [Tooltip("Current noise σ (A).")] public float noiseAmps = 0.0005f;

        float _accum;

        /// <inheritdoc/>
        protected override string DefaultId => "power";

        /// <inheritdoc/>
        public Ina219Reading Latest { get; private set; }

        /// <inheritdoc/>
        public float Timestamp { get; private set; }

        /// <inheritdoc/>
        public event Action<Ina219Reading> OnReading;

        void FixedUpdate()
        {
            _accum += Time.fixedDeltaTime;
            if (_accum < 1f / hz) return;
            _accum = 0f;
            var b = firmware != null ? firmware.Battery : null;
            if (b == null || Health == DeviceHealth.Failed) return;
            Latest = Ina219Reading.From(b.TerminalVoltage, b.NetCurrent, Rng.NextGaussian(0f, noiseAmps));
            Timestamp = Time.time;
            OnReading?.Invoke(Latest);
        }
    }
}
