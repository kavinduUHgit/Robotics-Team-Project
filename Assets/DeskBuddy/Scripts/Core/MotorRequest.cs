namespace DeskBuddy.Core
{
    /// <summary>
    /// What the brain asks the motors to do: a body velocity, not wheel speeds.
    /// The firmware's SafetyVeto may change it and the MotorDriver turns it into wheel PWM.
    /// </summary>
    /// <remarks>
    /// Sign conventions (used everywhere in DeskBuddy):
    ///  - Linear  &gt; 0 drives forward (along the robot's +Z).
    ///  - Angular &gt; 0 turns RIGHT (clockwise seen from above), the same sign as Unity's yaw.
    /// </remarks>
    [System.Serializable]
    public struct MotorRequest
    {
        /// <summary>Forward speed in m/s.</summary>
        public float Linear;
        /// <summary>Turn rate in rad/s, positive = turn right (clockwise from above).</summary>
        public float Angular;
        /// <summary>Which speed cap and safety rules apply.</summary>
        public DriveMode Mode;

        /// <summary>Create a request.</summary>
        public MotorRequest(float linear, float angular, DriveMode mode = DriveMode.Normal)
        {
            Linear = linear;
            Angular = angular;
            Mode = mode;
        }

        /// <summary>Stand still.</summary>
        public static MotorRequest Stop => new MotorRequest(0f, 0f);

        /// <summary>True when both speeds are (almost) zero.</summary>
        public bool IsStop => System.Math.Abs(Linear) < 1e-4f && System.Math.Abs(Angular) < 1e-4f;

        /// <inheritdoc/>
        public override string ToString() => $"v={Linear:F3} m/s, w={Angular:F2} rad/s ({Mode})";
    }
}
