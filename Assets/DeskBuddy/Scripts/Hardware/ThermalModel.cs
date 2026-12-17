using UnityEngine;

namespace DeskBuddy.Hardware
{
    /// <summary>
    /// Pi 5 SoC temperature (spec 6.15): first-order lag to T_amb + P·share·R_th, where R_th falls as the fan steps up
    /// (fan off → <c>rthFanOffCPerW</c>, full fan → <c>rthCPerW</c>). Throttles above <c>throttleC</c>. Pure maths.
    /// </summary>
    public class ThermalModel
    {
        readonly HardwareConfigD3.ThermalSection _cfg;

        /// <summary>SoC temperature (°C).</summary>
        public float TempC { get; private set; }
        /// <summary>Fan step 0 (off) … 4 (full).</summary>
        public int FanLevel { get; private set; }
        /// <summary>CPU is throttled (the LLM runs slower).</summary>
        public bool Throttled { get; private set; }

        /// <summary>Start at ambient temperature.</summary>
        public ThermalModel(HardwareConfigD3.ThermalSection cfg)
        {
            _cfg = cfg;
            TempC = cfg.ambientC;
        }

        /// <summary>Advance by <paramref name="dt"/> with the board drawing <paramref name="powerW"/>.</summary>
        public void Step(float powerW, float dt)
        {
            int level = 0;
            for (int i = 0; i < _cfg.fanStepsC.Length; i++) if (TempC >= _cfg.fanStepsC[i]) level = i + 1;
            FanLevel = level;
            float k = _cfg.fanStepsC.Length > 0 ? (float)level / _cfg.fanStepsC.Length : 1f;
            float rth = Mathf.Lerp(_cfg.rthFanOffCPerW, _cfg.rthCPerW, k);
            float target = _cfg.ambientC + powerW * _cfg.socShare * rth;
            TempC += (target - TempC) * (1f - Mathf.Exp(-dt / Mathf.Max(1e-3f, _cfg.tauS)));
            // 5 °C of hysteresis so the flag does not chatter.
            Throttled = Throttled ? TempC > _cfg.throttleC - 5f : TempC > _cfg.throttleC;
        }

        /// <summary>Set the temperature (tests, console).</summary>
        public void SetTemp(float c) => TempC = c;
    }
}
