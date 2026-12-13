using DeskBuddy.Core;

namespace DeskBuddy.Firmware
{
    /// <summary>The SafetyVeto's decision for one tick.</summary>
    public struct SafetyOutput
    {
        /// <summary>The request the motors will actually get.</summary>
        public MotorRequest Applied;
        /// <summary>Brake hard now (skip the acceleration ramp).</summary>
        public bool Brake;
        /// <summary>Which rules are active.</summary>
        public SafetyFlags Flags;
    }
}
