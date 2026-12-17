using System.Collections.Generic;
using UnityEngine;

namespace DeskBuddy.Hardware
{
    /// <summary>All live hardware devices, by id (for the self-test, the console and telemetry).</summary>
    public static class DeviceRegistry
    {
        static readonly List<IDevice> s_devices = new List<IDevice>();

        /// <summary>Devices registered now.</summary>
        public static IReadOnlyList<IDevice> All => s_devices;

        /// <summary>Add a device (called from its OnEnable).</summary>
        public static void Register(IDevice d)
        {
            if (d != null && !s_devices.Contains(d)) s_devices.Add(d);
        }

        /// <summary>Remove a device (called from its OnDisable).</summary>
        public static void Unregister(IDevice d) => s_devices.Remove(d);

        /// <summary>Find a device by id (case-insensitive); null if none.</summary>
        public static IDevice Find(string id)
        {
            foreach (var d in s_devices)
                if (string.Equals(d.Id, id, System.StringComparison.OrdinalIgnoreCase)) return d;
            return null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_devices.Clear();
    }
}
