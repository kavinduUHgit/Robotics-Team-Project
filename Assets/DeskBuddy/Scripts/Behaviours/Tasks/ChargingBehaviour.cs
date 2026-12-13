using DeskBuddy.Brain;
using DeskBuddy.Core;

namespace DeskBuddy.Behaviours
{
    /// <summary>
    /// Sit on the dock and charge until the battery reaches the target or a command arrives.
    /// (Odometry is re-localised to the dock pose by the brain the moment the contacts touch.)
    /// </summary>
    public class ChargingBehaviour : BehaviourBase
    {
        readonly bool _yieldToCommands;

        /// <summary>Create the charging behaviour.</summary>
        /// <param name="yieldToCommands">Stop charging early when a command arrives.</param>
        public ChargingBehaviour(bool yieldToCommands = true) : base("Charging")
        {
            _yieldToCommands = yieldToCommands;
        }

        /// <inheritdoc/>
        public override void OnEnter(BlackBoard bb)
        {
            base.OnEnter(bb);
            Reason = $"charging from {bb.BatteryPercent:F0}%";
        }

        /// <inheritdoc/>
        public override MotorRequest Tick(BlackBoard bb, float dt)
        {
            if (Status != BehaviourStatus.Running) return MotorRequest.Stop;
            if (!bb.OnDock) return Fail("lost the dock contacts");
            float target = bb.Config.behaviour.chargeUntilPercent;
            if (bb.BatteryPercent >= target)
            {
                EventBus.Publish(RobotEventType.Battery, "CHARGED", $"Battery {bb.BatteryPercent:F0}%: charged");
                return Succeed($"charged to {bb.BatteryPercent:F0}%");
            }
            if (_yieldToCommands && bb.CommandWaiting) return Succeed($"command waiting: stopped charging at {bb.BatteryPercent:F0}%");
            Reason = $"charging {bb.BatteryPercent:F0}% → {target:F0}%";
            return new MotorRequest(0f, 0f, DriveMode.DockFinal);
        }
    }
}
