using System;

namespace DeskBuddy.Hardware
{
    /// <summary>
    /// A sensor device (spec 6): the latest reading, when it was taken (sim seconds) and an event per reading.
    /// Readings are what the real part would report; ground truth stays inside the device.
    /// </summary>
    /// <typeparam name="TReading">Reading type.</typeparam>
    public interface ISensorDevice<TReading> : IDevice
    {
        /// <summary>Most recent reading.</summary>
        TReading Latest { get; }

        /// <summary>Sim time of <see cref="Latest"/> (s).</summary>
        float Timestamp { get; }

        /// <summary>Raised once per new reading.</summary>
        event Action<TReading> OnReading;
    }
}
