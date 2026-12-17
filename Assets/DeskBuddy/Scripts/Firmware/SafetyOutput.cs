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
        /// <summary>Servos must hold their pose (E-STOP).</summary>
        public bool HoldServos;
        /// <summary>Servos must go limp (picked up).</summary>
        public bool RelaxServos;
        /// <summary>The ToF saw a drop-off: the motion stack should creep and let the cliff sensors confirm.</summary>
        public bool CliffCheckRequested;
    }
}
