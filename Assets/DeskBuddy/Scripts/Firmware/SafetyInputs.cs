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

        // ---- D3 inputs (defaults are "nothing to report", so D2 behaves exactly as before) ----
        /// <summary>A rear cliff sensor saw no desk on its last two raw samples (undebounced otherwise): used only while reversing.</summary>
        public bool CliffBackRaw;
        /// <summary>The ToF bottom row sees a drop-off ahead.</summary>
        public bool DropOffAhead;
        /// <summary>An IR proximity sensor is above its obstacle threshold.</summary>
        public bool ProximityNear;
        /// <summary>The IMU says the robot is picked up.</summary>
        public bool PickedUp;
        /// <summary>Body tilt from level (deg); NaN or 0 = unknown/level.</summary>
        public float TiltDeg;
        /// <summary>Battery terminal voltage (V); 0 = not measured.</summary>
        public float BatteryVolts;
        /// <summary>SoC temperature (°C); 0 = not measured.</summary>
        public float SocTempC;
        /// <summary>The brain (PBP) owns the current motion action.</summary>
        public bool BrainOwnsMotion;
        /// <summary>Seconds since the brain's last heartbeat.</summary>
        public float BrainHeartbeatAge;
    }
}
