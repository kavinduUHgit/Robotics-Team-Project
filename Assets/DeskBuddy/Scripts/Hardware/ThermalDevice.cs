using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Hardware
{
    /// <summary>What the Pi is doing, for its power draw (spec 4.4).</summary>
    public enum ComputeState
    {
        /// <summary>Docked and asleep.</summary>
        Sleep,
        /// <summary>Idle companion.</summary>
        Idle,
        /// <summary>Listening + vision.</summary>
        Listening,
        /// <summary>LLM generating.</summary>
        Llm
    }

    /// <summary>
    /// Pi 5 power and temperature (spec 6.15): power from the compute state, SoC temperature, fan step, throttle flag.
    /// The brain sets the state later (P7+); the console can too (<c>power llm</c>).
    /// </summary>
    public class ThermalDevice : DeviceBehaviour
    {
        bool _wasThrottled;

        /// <inheritdoc/>
        protected override string DefaultId => "thermal";

        /// <summary>The thermal maths.</summary>
        public ThermalModel Model { get; private set; }

        /// <summary>Current compute state.</summary>
        public ComputeState State { get; set; } = ComputeState.Idle;

        /// <summary>Compute power for the state (W).</summary>
        public float ComputeW
        {
            get
            {
                var p = Hw.power;
                switch (State)
                {
                    case ComputeState.Sleep: return p.sleepW;
                    case ComputeState.Listening: return p.listeningW;
                    case ComputeState.Llm: return p.llmW;
                    default: return p.idleW;
                }
            }
        }

        /// <inheritdoc/>
        protected override void Awake()
        {
            base.Awake();
            Model = new ThermalModel(Hw.thermal);
        }

        void FixedUpdate()
        {
            Model.Step(ComputeW, Time.fixedDeltaTime);
            if (Model.Throttled != _wasThrottled)
            {
                _wasThrottled = Model.Throttled;
                EventBus.Publish(RobotEventType.System, "THERMAL", Model.Throttled ? $"CPU throttled at {Model.TempC:0} °C" : "CPU no longer throttled");
            }
        }
    }
}
