namespace DeskBuddy.Hardware
{
    /// <summary>Self-reported state of a device (spec 6.16).</summary>
    public enum DeviceHealth
    {
        /// <summary>Working normally.</summary>
        Ok,
        /// <summary>Working with reduced quality (noisy, partial data).</summary>
        Degraded,
        /// <summary>Not working; its readings must not be trusted.</summary>
        Failed
    }
}
