using System;

namespace DeskBuddy.Core
{
    /// <summary>
    /// The link between the off-board companion app (brain) and the on-board firmware
    /// (HC-05 Bluetooth in the real design). The brain only talks to the robot through this.
    /// </summary>
    public interface IRobotLink
    {
        /// <summary>Most recent telemetry from the robot.</summary>
        Telemetry Latest { get; }

        /// <summary>Raised every firmware tick with fresh telemetry.</summary>
        event Action<Telemetry> TelemetryReceived;

        /// <summary>Send the wanted body velocity. The firmware's SafetyVeto may change it.</summary>
        void SendMotorRequest(MotorRequest request);

        /// <summary>True while the emergency stop is latched.</summary>
        bool EStopLatched { get; }

        /// <summary>Latch (true) or release (false) the emergency stop.</summary>
        void SetEStop(bool latched);
    }
}
