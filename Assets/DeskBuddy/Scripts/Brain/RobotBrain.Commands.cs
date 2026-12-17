using DeskBuddy.Commands;
using DeskBuddy.Core;

namespace DeskBuddy.Brain
{
    /// <summary>Brain, part 3: non-motion commands that change the brain's own state.</summary>
    public partial class RobotBrain
    {
        void OnDispatched(Command c)
        {
            var bb = BlackBoard;
            if (c.IsMotion)
            {
                bb.StopHoldUntil = float.NegativeInfinity;
                return;
            }
            switch (c.Type)
            {
                case CommandType.Stop:
                    bb.StopHoldUntil = SimClock.Now + Cfg.behaviour.stopHoldTime;
                    break;
                case CommandType.EStopToggle:
                    // A value sets it (said: "emergency stop" / "all clear"); none toggles (Space, button).
                    bool latch = c.HasValue ? c.Value > 0.5f : !robot.EStopLatched;
                    robot.SetEStop(latch);
                    if (latch) Router.CancelAll("E-STOP");
                    c.Detail = latch ? "E-STOP latched" : "E-STOP released";
                    break;
                case CommandType.Wake:
                    bb.Sleeping = false;
                    EventBus.Publish(RobotEventType.Personality, "WAKE", "Awake!");
                    break;
                case CommandType.Battery:
                    c.Detail = $"battery {bb.BatteryPercent:F0}% ({bb.Telemetry.BatteryVoltage:F2} V){(bb.Telemetry.Charging ? ", charging" : "")}";
                    EventBus.Publish(RobotEventType.Battery, "BATTERY_REPORT", c.Detail);
                    break;
                case CommandType.Name:
                    c.Detail = $"I'm {RobotName}";
                    EventBus.Publish(RobotEventType.Personality, "NAME", c.Detail);
                    break;
                default:
                    OnCompanionCommand(c);
                    break;
            }
        }
    }
}
