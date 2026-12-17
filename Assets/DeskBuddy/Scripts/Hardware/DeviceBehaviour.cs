using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Hardware
{
    /// <summary>
    /// Base class of the D3 devices: id, health, registration, the hardware config and a seeded noise stream.
    /// A FAILED device keeps running its physics but must not publish trustworthy readings.
    /// </summary>
    public abstract class DeviceBehaviour : MonoBehaviour, IFaultable
    {
        [Tooltip("D3 hardware numbers.")] public HardwareConfigD3 hardware;
        [Tooltip("Device id used by the console and telemetry, e.g. tof, cliff_fl.")] public string deviceId;

        /// <inheritdoc/>
        public string Id => string.IsNullOrEmpty(deviceId) ? DefaultId : deviceId;

        /// <inheritdoc/>
        public DeviceHealth Health { get; protected set; } = DeviceHealth.Ok;

        /// <summary>Id when none is set in the inspector.</summary>
        protected abstract string DefaultId { get; }

        /// <summary>Noise stream, seeded per device id (repeatable runs).</summary>
        protected System.Random Rng { get; private set; }

        /// <summary>The hardware config (a default instance when none is assigned, e.g. in tests).</summary>
        protected HardwareConfigD3 Hw => hardware != null ? hardware : (hardware = ScriptableObject.CreateInstance<HardwareConfigD3>());

        /// <inheritdoc/>
        public virtual string[] FaultModes => new[] { "dead", "clear" };

        /// <inheritdoc/>
        public virtual bool InjectFault(string mode)
        {
            switch (mode)
            {
                case "dead": Health = DeviceHealth.Failed; return true;
                case "clear": Health = DeviceHealth.Ok; return true;
                default: return false;
            }
        }

        /// <summary>Set up the noise stream; call base when overriding.</summary>
        protected virtual void Awake() => Rng = SimRandom.CreateStream("dev-" + Id);

        /// <summary>Register; call base when overriding.</summary>
        protected virtual void OnEnable() => DeviceRegistry.Register(this);

        /// <summary>Unregister; call base when overriding.</summary>
        protected virtual void OnDisable() => DeviceRegistry.Unregister(this);
    }
}
