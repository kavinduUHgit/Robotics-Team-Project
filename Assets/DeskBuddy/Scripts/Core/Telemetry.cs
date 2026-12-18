namespace DeskBuddy.Core
{
    /// <summary>
    /// Everything the on-board firmware reports to the companion app each tick (over the
    /// Bluetooth link in the real design). The brain decides ONLY from this, its odometry and
    /// its memory: it never reads transforms.
    /// </summary>
    [System.Serializable]
    public struct Telemetry
    {
        /// <summary>Simulation time of this report (s).</summary>
        public float Time;

        // ---- HC-SR04 sonar
        /// <summary>Last sonar reading (m); max range if no echo.</summary>
        public float SonarRaw;
        /// <summary>Median-filtered sonar reading (m).</summary>
        public float SonarFiltered;
        /// <summary>True if the filtered reading is a real echo (not max range).</summary>
        public bool SonarEcho;

        // ---- cliff sensors (debounced)
        /// <summary>Front-left cliff sensor sees no desk.</summary>
        public bool CliffLeft;
        /// <summary>Front-right cliff sensor sees no desk.</summary>
        public bool CliffRight;
        /// <summary>Back cliff sensor sees no desk.</summary>
        public bool CliffBack;

        // ---- IR dock receiver
        /// <summary>Dock beacon codes and strength.</summary>
        public IrReading Ir;

        // ---- wheel encoders
        /// <summary>Left encoder count (360 per revolution).</summary>
        public long TicksLeft;
        /// <summary>Right encoder count.</summary>
        public long TicksRight;
        /// <summary>Left wheel speed from the encoder (m/s).</summary>
        public float WheelSpeedLeft;
        /// <summary>Right wheel speed from the encoder (m/s).</summary>
        public float WheelSpeedRight;

        // ---- motors
        /// <summary>Left PWM duty sent to the L298N (-1..1).</summary>
        public float PwmLeft;
        /// <summary>Right PWM duty (-1..1).</summary>
        public float PwmRight;

        // ---- power
        /// <summary>Measured battery voltage (V).</summary>
        public float BatteryVoltage;
        /// <summary>Estimated state of charge (0..100 %).</summary>
        public float BatteryPercent;
        /// <summary>Total current drawn from the battery (A); negative while charging.</summary>
        public float BatteryCurrent;
        /// <summary>Charger connected and charging.</summary>
        public bool Charging;
        /// <summary>Charge voltage seen on the robot's contacts (it is sitting on the dock).</summary>
        public bool OnDockContacts;

        // ---- safety
        /// <summary>What the SafetyVeto is doing.</summary>
        public SafetyFlags Safety;
        /// <summary>The request the brain sent.</summary>
        public MotorRequest Requested;
        /// <summary>The request after the SafetyVeto.</summary>
        public MotorRequest Applied;

        /// <summary>Either front cliff sensor triggered.</summary>
        // ---- add-on sensors (null / NaN when fitted off)
        /// <summary>Latest LiDAR scan (shared object; check its Sequence for a new one).</summary>
        [System.NonSerialized] public LidarScan Lidar;
        /// <summary>Latest interpreted ToF frame.</summary>
        [System.NonSerialized] public TofFrame Tof;
        /// <summary>D3: latest raw 8×8 ToF frame (null on D2).</summary>
        [System.NonSerialized] public DeskBuddy.Hardware.TofFrame8x8 Tof8;
        /// <summary>D3: the ToF's flat-desk model (mount geometry: a build constant the robot knows).</summary>
        [System.NonSerialized] public DeskBuddy.Hardware.TofFloorModel Tof8Floor;
        /// <summary>D3: ToF mount position ahead of the robot origin (m).</summary>
        public float Tof8Forward;
        /// <summary>Gyro-integrated heading (rad), NaN without the gyro.</summary>
        public float GyroHeading;
        /// <summary>Body tilt from its resting pose (deg) from the IMU's accelerometer, NaN without the IMU.</summary>
        public float TiltDeg;

        public bool CliffFront => CliffLeft || CliffRight;

        /// <summary>A flag is set.</summary>
        public bool Has(SafetyFlags f) => (Safety & f) != 0;
    }
}
