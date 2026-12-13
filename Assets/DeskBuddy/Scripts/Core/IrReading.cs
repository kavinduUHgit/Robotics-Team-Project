namespace DeskBuddy.Core
{
    /// <summary>
    /// One reading of the front IR receiver (TSOP38238-style) listening for the dock's coded beams.
    /// "Left"/"Right" are named from the robot's point of view when it faces the dock:
    /// seeing only LEFT means the robot is left of the dock's centre line and must move right.
    /// </summary>
    [System.Serializable]
    public struct IrReading
    {
        /// <summary>The LEFT-coded beam is received.</summary>
        public bool SeesLeft;
        /// <summary>The RIGHT-coded beam is received.</summary>
        public bool SeesRight;
        /// <summary>The short-range omnidirectional near-field code is received (within about 10 cm).</summary>
        public bool SeesNear;
        /// <summary>Received signal strength (1 at the reference distance, straight on).</summary>
        public float Strength;

        /// <summary>Any code received.</summary>
        public bool Any => SeesLeft || SeesRight || SeesNear;

        /// <summary>Both beam codes at once: the robot is in the narrow centre band.</summary>
        public bool CentreBand => SeesLeft && SeesRight;

        /// <inheritdoc/>
        public override string ToString() =>
            $"{(SeesLeft ? "L" : "-")}{(SeesRight ? "R" : "-")}{(SeesNear ? "N" : "-")} {Strength:F2}";
    }
}
