using UnityEngine;

namespace DeskBuddy.Hardware
{
    /// <summary>
    /// What an INA219 power monitor reports (spec 6.2): bus voltage in 4 mV steps, current in 0.1 mA steps (with noise),
    /// power = V·I. Pure maths: unit-tested.
    /// </summary>
    public struct Ina219Reading
    {
        /// <summary>Bus voltage LSB (V).</summary>
        public const float VoltLsb = 0.004f;
        /// <summary>Current LSB (A) with the 0.1 Ω shunt calibration.</summary>
        public const float CurrentLsb = 0.0001f;

        /// <summary>Bus voltage (V).</summary>
        public float Volts;
        /// <summary>Current out of the pack (A; negative while charging).</summary>
        public float Amps;
        /// <summary>Power (W).</summary>
        public float Watts;

        /// <summary>Quantise true values into a reading.</summary>
        public static Ina219Reading From(float volts, float amps, float noiseAmps)
        {
            float v = Mathf.Round(volts / VoltLsb) * VoltLsb;
            float i = Mathf.Round((amps + noiseAmps) / CurrentLsb) * CurrentLsb;
            return new Ina219Reading { Volts = v, Amps = i, Watts = v * i };
        }
    }
}
