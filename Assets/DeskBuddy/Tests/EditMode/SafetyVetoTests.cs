using DeskBuddy.Core;
using DeskBuddy.Firmware;
using NUnit.Framework;
using UnityEngine;

namespace DeskBuddy.Tests
{
    /// <summary>The firmware veto, table-driven: sensor inputs and a request → what reaches the motors.</summary>
    public class SafetyVetoTests
    {
        static SafetyVeto Veto() => new SafetyVeto(ScriptableObject.CreateInstance<SafetyConfig>(), ScriptableObject.CreateInstance<RobotConfig>());

        static SafetyInputs In(float v, float w = 0f, bool cl = false, bool cr = false, bool cb = false,
            float sonar = 1f, bool echo = true, bool shutdown = false, bool stall = false, DriveMode mode = DriveMode.Normal) =>
            new SafetyInputs
            {
                Request = new MotorRequest(v, w, mode), CliffLeft = cl, CliffRight = cr, CliffBack = cb,
                SonarDistance = sonar, SonarEcho = echo, BatteryShutdown = shutdown, StallDetected = stall,
            };

        // name, inputs, expected linear sign (+1 forward allowed, 0 stopped, -1 reversing), expected flag
        static readonly object[] Table =
        {
            new object[] { "clear desk: forward allowed", In(0.1f), 1, SafetyFlags.None },
            new object[] { "front-left cliff: stop", In(0.1f, cl: true), 0, SafetyFlags.CliffFront },
            new object[] { "front-right cliff: stop", In(0.1f, cr: true), 0, SafetyFlags.CliffFront },
            new object[] { "both front cliffs: stop", In(0.1f, cl: true, cr: true), 0, SafetyFlags.CliffFront },
            new object[] { "back cliff: reverse blocked", In(-0.1f, cb: true), 0, SafetyFlags.CliffBack },
            new object[] { "back cliff: forward still fine", In(0.1f, cb: true), 1, SafetyFlags.CliffBack },
            new object[] { "sonar 4 cm: forward blocked", In(0.1f, sonar: 0.04f), 0, SafetyFlags.SonarBlock },
            new object[] { "sonar 4 cm: reverse fine", In(-0.1f, sonar: 0.04f), -1, SafetyFlags.None },
            new object[] { "sonar 4 cm: turning fine", In(0f, 1f, sonar: 0.04f), 0, SafetyFlags.None },
            new object[] { "sonar 9 cm: slowed", In(0.1f, sonar: 0.09f), 1, SafetyFlags.SonarSlow },
            new object[] { "sonar no echo: forward fine", In(0.1f, sonar: 0.02f, echo: false), 1, SafetyFlags.None },
            new object[] { "sonar ignored on the final dock approach", In(0.03f, sonar: 0.02f, mode: DriveMode.DockFinal), 1, SafetyFlags.None },
            new object[] { "battery cut-off: everything stops", In(0.1f, shutdown: true), 0, SafetyFlags.Shutdown },
            new object[] { "stall: motors off", In(0.1f, stall: true), 0, SafetyFlags.Stalled },
            new object[] { "too fast: capped", In(5f), 1, SafetyFlags.SpeedCapped },
        };

        [TestCaseSource(nameof(Table))]
        public void Veto_Table(string name, SafetyInputs input, int sign, SafetyFlags flag)
        {
            var o = Veto().Evaluate(input, 0f);
            Assert.That(System.Math.Sign(System.Math.Round(o.Applied.Linear, 4)), Is.EqualTo(sign), name);
            if (flag == SafetyFlags.None) Assert.That(o.Flags & ~SafetyFlags.SpeedCapped, Is.EqualTo(SafetyFlags.None), name);
            else Assert.That((o.Flags & flag) != 0, Is.True, $"{name}: flags {o.Flags}");
        }

        [Test]
        public void EStop_BlocksEverything_UntilReleased()
        {
            var v = Veto();
            v.SetEStop(true, 0f);
            Assert.That(v.Evaluate(In(0f, 1f), 0f).Applied.IsStop, Is.True);
            Assert.That(v.Evaluate(In(-0.1f), 0f).Applied.IsStop, Is.True);
            v.SetEStop(false, 1f);
            Assert.That(v.Evaluate(In(0.1f), 1f).Applied.Linear, Is.GreaterThan(0f));
        }

        [Test]
        public void Cliff_ReversesAwayThenLocksForwardUntilTurned()
        {
            var v = Veto();
            var first = v.Evaluate(In(0.1f, cl: true), 0f);
            Assert.That(first.Brake, Is.True);
            // Next tick: the firmware itself backs off (whatever the brain asks).
            var back = v.Evaluate(In(0.1f), 0.1f);
            Assert.That(back.Applied.Linear, Is.LessThan(0f));
            // After the reverse (distance reached), forward stays locked until it has turned away.
            var s = In(0.1f); s.EncoderDistance = -1f;
            var locked = v.Evaluate(s, 0.2f);
            Assert.That(locked.Applied.Linear, Is.EqualTo(0f));
            Assert.That(v.ForwardLocked, Is.True);
            s.EncoderHeading = Mathf.PI / 2f;
            var free = v.Evaluate(s, 0.3f);
            Assert.That(v.ForwardLocked, Is.False);
            Assert.That(free.Applied.Linear, Is.GreaterThan(0f));
        }

        [Test]
        public void Manual_W_IntoTheEdge_IsStillRefused()
        {
            var v = Veto();
            var o = v.Evaluate(In(0.1f, cl: true, cr: true, mode: DriveMode.Manual), 0f);
            Assert.That(o.Applied.Linear, Is.EqualTo(0f));
        }
    }
}
