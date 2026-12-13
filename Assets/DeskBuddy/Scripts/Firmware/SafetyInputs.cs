using DeskBuddy.Core;

namespace DeskBuddy.Firmware
{
    /// <summary>Everything the SafetyVeto looks at in one firmware tick.</summary>
    public struct SafetyInputs
    {
        /// <summary>What the brain asked for.</summary>
        public MotorRequest Request;
        /// <summary>Debounced front-left cliff.</summary>
        public bool CliffLeft;
        /// <summary>Debounced front-right cliff.</summary>
        public bool CliffRight;
        /// <summary>Debounced back cliff.</summary>
        public bool CliffBack;
        /// <summary>Median-filtered sonar distance (m).</summary>
        public float SonarDistance;
        /// <summary>The sonar reading is a real echo.</summary>
        public bool SonarEcho;
        /// <summary>Battery below cut-off.</summary>
        public bool BatteryShutdown;
        /// <summary>The stall detector fired this tick.</summary>
        public bool StallDetected;
        /// <summary>Heading integrated from the encoders (rad).</summary>
        public float EncoderHeading;
        /// <summary>Distance integrated from the encoders (m, signed).</summary>
        public float EncoderDistance;
    }
}
