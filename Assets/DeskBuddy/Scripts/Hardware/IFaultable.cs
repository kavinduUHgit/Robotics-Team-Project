namespace DeskBuddy.Hardware
{
    /// <summary>
    /// A device that accepts fault injection from the console (spec 6.16), e.g. <c>fault tof dead</c>,
    /// <c>fault cliff_fl stuck</c>, <c>fault servo_pan stall</c>, <c>fault tof clear</c>.
    /// </summary>
    public interface IFaultable : IDevice
    {
        /// <summary>Fault modes this device understands (shown by <c>fault list</c>).</summary>
        string[] FaultModes { get; }

        /// <summary>Apply a fault mode ("clear" restores normal operation). Returns false if unknown.</summary>
        bool InjectFault(string mode);
    }
}
