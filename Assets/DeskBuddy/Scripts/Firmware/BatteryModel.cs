using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Firmware
{
    /// <summary>
    /// 2S 500 mAh LiPo. Tracks state of charge from the current drawn (coulomb counting),
    /// gives the terminal voltage from an open-circuit-voltage curve minus the internal-resistance
    /// sag, and charges CC/CV on the dock. Pure C#, so it can be unit tested.
    /// </summary>
    public class BatteryModel
    {
        readonly BatteryConfig _cfg;

        /// <summary>Create a battery at a state of charge (0..1).</summary>
        public BatteryModel(BatteryConfig cfg, float initialStateOfCharge = 1f)
        {
            _cfg = cfg;
            StateOfCharge = Mathf.Clamp01(initialStateOfCharge);
            TerminalVoltage = cfg.OpenCircuitVoltage(StateOfCharge);
        }

        /// <summary>True state of charge (0..1).</summary>
        public float StateOfCharge { get; private set; }

        /// <summary>Voltage at the terminals under the present load (V).</summary>
        public float TerminalVoltage { get; private set; }

        /// <summary>Net current out of the battery (A); negative while charging.</summary>
        public float NetCurrent { get; private set; }

        /// <summary>Current the charger is pushing in (A).</summary>
        public float ChargeCurrent { get; private set; }

        /// <summary>True while the charger is connected and current flows in.</summary>
        public bool IsCharging { get; private set; }

        /// <summary>Latched when the voltage fell below cut-off; cleared once charging.</summary>
        public bool IsShutdown { get; private set; }

        /// <summary>Advance the model.</summary>
        /// <param name="loadCurrent">Current the robot draws (A).</param>
        /// <param name="chargerConnected">Charge voltage on the contacts.</param>
        /// <param name="dt">Time step (s).</param>
        /// <param name="speedUp">Drain/charge multiplier (SimClock demo mode).</param>
        public void Step(float loadCurrent, bool chargerConnected, float dt, float speedUp = 1f)
        {
            ChargeCurrent = chargerConnected ? ChargerCurrent(StateOfCharge) : 0f;
            IsCharging = ChargeCurrent > 0f;

            // While docked the charger also powers the robot, so the battery sees (load - charge).
            NetCurrent = loadCurrent - ChargeCurrent;
            StateOfCharge = Mathf.Clamp01(StateOfCharge - NetCurrent * dt * speedUp / _cfg.CapacityCoulombs);
            TerminalVoltage = _cfg.OpenCircuitVoltage(StateOfCharge) - NetCurrent * _cfg.internalResistance;

            if (!IsShutdown && !chargerConnected && TerminalVoltage < _cfg.vCutoff) IsShutdown = true;
            // Recover once the pack has taken some charge again.
            if (IsShutdown && chargerConnected && StateOfCharge > 0.03f) IsShutdown = false;
        }

        /// <summary>
        /// CC/CV charger: constant current up to ccToCvPercent, then the current tapers off as the
        /// pack approaches 8.4 V, and stops below the termination current.
        /// </summary>
        public float ChargerCurrent(float soc)
        {
            float capacityAh = _cfg.capacityMah / 1000f;
            float cc = _cfg.chargeRateC * capacityAh;
            float cvStart = _cfg.ccToCvPercent / 100f;
            if (soc < cvStart) return cc;
            float taper = cc * (1f - soc) / Mathf.Max(1e-3f, 1f - cvStart);
            return taper < _cfg.terminationC * capacityAh ? 0f : taper;
        }

        /// <summary>Set the state of charge directly (tests and the demo's "force low battery").</summary>
        public void SetStateOfCharge(float soc)
        {
            StateOfCharge = Mathf.Clamp01(soc);
            TerminalVoltage = _cfg.OpenCircuitVoltage(StateOfCharge);
            IsShutdown = false;
        }
    }
}
