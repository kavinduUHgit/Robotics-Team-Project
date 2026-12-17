namespace DeskBuddy.Hardware
{
    /// <summary>Any simulated hardware device: it has an id (used by the console and telemetry) and a health.</summary>
    public interface IDevice
    {
        /// <summary>Stable id, e.g. "tof", "cliff_fl", "servo_pan".</summary>
        string Id { get; }

        /// <summary>Current health.</summary>
        DeviceHealth Health { get; }
    }
}
