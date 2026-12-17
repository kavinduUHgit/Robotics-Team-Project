using DeskBuddy.Brain;
using DeskBuddy.Core;

namespace DeskBuddy.Behaviours
{
    /// <summary>
    /// The two battery levels. CriticalBattery (&lt; 15 %) cancels every command and docks;
    /// it only lets a command interrupt charging once the battery is back above critical +
    /// hysteresis. LowBattery (&lt; 30 %) sits below UserCommand, so it docks after the current
    /// command, and charging gives way to any new command.
    /// </summary>
    public class BatteryDockBehaviour : TaskSlotBehaviour
    {
        readonly bool _critical;
        readonly TaskFactory _factory;
        bool _latched;

        /// <summary>Create a battery level.</summary>
        /// <param name="factory">Builds the dock-and-charge task.</param>
        /// <param name="critical">True for CriticalBattery, false for LowBattery.</param>
        public BatteryDockBehaviour(TaskFactory factory, bool critical)
            : base(critical ? "CriticalBattery" : "LowBattery", critical ? BehaviourPriority.CriticalBattery : BehaviourPriority.LowBattery)
        {
            _factory = factory;
            _critical = critical;
        }

        float Threshold(BlackBoard bb) =>
            _critical ? bb.Config.battery.criticalPercent : bb.Config.battery.lowPercent;

        /// <inheritdoc/>
        public override bool WantsControl(BlackBoard bb)
        {
            if (bb.Telemetry.Has(SafetyFlags.Shutdown)) return false;
            if (!_latched && bb.BatteryPercent < Threshold(bb)) Latch(bb);
            if (_latched && _critical && bb.OnDock && bb.CommandWaiting &&
                bb.BatteryPercent >= Threshold(bb) + bb.Config.behaviour.batteryHysteresis)
                Unlatch(bb, "enough charge to carry on");
            return _latched;
        }

        void Latch(BlackBoard bb)
        {
            _latched = true;
            string why = $"battery {bb.BatteryPercent:F0}% < {Threshold(bb):F0}%";
            EventBus.Publish(RobotEventType.Battery, _critical ? "BATTERY_CRITICAL" : "BATTERY_LOW", why + ": going to the dock");
            if (_critical) bb.Router?.CancelAll("critical battery");
            SetTask(_factory.DockAndCharge(!_critical), bb, false);
            Reason = why;
        }

        /// <summary>
        /// Drop a dock trip in progress (after a pick-up). <see cref="WantsControl"/> latches again
        /// straight away if the battery is still below the threshold.
        /// </summary>
        public void Reset(BlackBoard bb)
        {
            if (_latched) Unlatch(bb, "picked up: re-checking the battery");
        }

        void Unlatch(BlackBoard bb, string why)
        {
            _latched = false;
            ClearTask(bb);
            Reason = why;
        }

        /// <inheritdoc/>
        public override MotorRequest Tick(BlackBoard bb, float dt)
        {
            if (!_latched) return MotorRequest.Stop;
            var r = TickTask(bb, dt);
            if (!TaskFinished) return r;

            bool ok = Task.Status == BehaviourStatus.Succeeded;
            Unlatch(bb, ok ? Task.Reason : "dock attempt failed: " + Task.Reason);
            // Still low and nothing else waiting? Try again straight away (the arbiter won't re-enter us).
            if (!ok && bb.BatteryPercent < Threshold(bb) && (_critical || !bb.CommandWaiting)) Latch(bb);
            return MotorRequest.Stop;
        }
    }
}
