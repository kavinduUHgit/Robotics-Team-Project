using DeskBuddy.Core;
using DeskBuddy.Firmware;
using NUnit.Framework;
using UnityEngine;

namespace DeskBuddy.Tests
{
    /// <summary>SafetyVeto v2 (D3 numbers), table-driven: one tick of inputs → what reaches the motors.</summary>
    public class SafetyVetoV2Tests
    {
        static SafetyConfig D3Safety()
        {
            var f = ScriptableObject.CreateInstance<SafetyConfig>();
            f.forwardOnRearCliff = 0.03f;
            f.forwardUnlockTurnDeg = 60f;
            f.reverseSpeedCap = 0.06f;
            f.rearCliffRawWhileReversing = true;
            f.dropOffSlowSpeed = 0.05f;
            f.tiltLimitDeg = 25f;
            f.batteryWarnVolts = 6.6f;
            f.socTempLimitC = 85f;
            f.brainHeartbeatTimeout = 1f;
            return f;
        }

        static RobotConfig D3Robot()
        {
            var r = ScriptableObject.CreateInstance<RobotConfig>();
            r.speedNormal = 0.15f;
            r.speedCareful = 0.08f;
            r.speedDockFinal = 0.03f;
            return r;
        }

        static SafetyVeto Veto() => new SafetyVeto(D3Safety(), D3Robot());

        /// <summary>A clear desk with the given request; mutate the returned struct for each case.</summary>
        static SafetyInputs In(float v, float w = 0f, DriveMode mode = DriveMode.Normal) => new SafetyInputs
        {
            Request = new MotorRequest(v, w, mode), SonarDistance = 1f, SonarEcho = false, BatteryVolts = 8f, SocTempC = 50f,
        };

        static SafetyInputs With(SafetyInputs s, System.Func<SafetyInputs, SafetyInputs> f) => f(s);

        // name, inputs, expected linear (m/s, ±1 mm/s), expected flag (None = no flags besides SpeedCapped), brake
        static readonly object[] Table =
        {
            new object[] { "01 clear: forward passes", In(0.1f), 0.1f, SafetyFlags.None, false },
            new object[] { "02 clear: reverse passes under the cap", In(-0.05f), -0.05f, SafetyFlags.None, false },
            new object[] { "03 reverse capped at 0.06", In(-0.15f), -0.06f, SafetyFlags.SpeedCapped, false },
            new object[] { "04 forward capped at 0.15", In(0.5f), 0.15f, SafetyFlags.SpeedCapped, false },
            new object[] { "05 careful cap 0.08", In(0.15f, 0f, DriveMode.Careful), 0.08f, SafetyFlags.SpeedCapped, false },
            new object[] { "06 dock final cap 0.03", In(0.1f, 0f, DriveMode.DockFinal), 0.03f, SafetyFlags.SpeedCapped, false },
            new object[] { "07 front-left cliff: brake", With(In(0.1f), s => { s.CliffLeft = true; return s; }), 0f, SafetyFlags.CliffFront, true },
            new object[] { "08 front-right cliff: brake", With(In(0.1f), s => { s.CliffRight = true; return s; }), 0f, SafetyFlags.CliffFront, true },
            new object[] { "09 rear cliff: brake", With(In(-0.05f), s => { s.CliffBack = true; return s; }), 0f, SafetyFlags.CliffBack, true },
            new object[] { "10 rear cliff while turning: brake", With(In(0f, 1f), s => { s.CliffBack = true; return s; }), 0f, SafetyFlags.CliffBack, true },
            new object[] { "11 raw rear sample while reversing: brake", With(In(-0.05f), s => { s.CliffBackRaw = true; return s; }), 0f, SafetyFlags.CliffBack, true },
            new object[] { "12 raw rear sample going forward: ignored", With(In(0.1f), s => { s.CliffBackRaw = true; return s; }), 0.1f, SafetyFlags.None, false },
            new object[] { "13 drop-off ahead: slowed to 0.05", With(In(0.15f), s => { s.DropOffAhead = true; return s; }), 0.05f, SafetyFlags.DropOffAhead, false },
            new object[] { "14 drop-off ahead: reverse unaffected", With(In(-0.05f), s => { s.DropOffAhead = true; return s; }), -0.05f, SafetyFlags.None, false },
            new object[] { "15 obstacle 4 cm: forward blocked", With(In(0.1f), s => { s.SonarDistance = 0.04f; s.SonarEcho = true; return s; }), 0f, SafetyFlags.SonarBlock, false },
            new object[] { "16 obstacle 9 cm: capped 0.05", With(In(0.1f), s => { s.SonarDistance = 0.09f; s.SonarEcho = true; return s; }), 0.05f, SafetyFlags.SonarSlow, false },
            new object[] { "17 obstacle 4 cm: reverse fine", With(In(-0.05f), s => { s.SonarDistance = 0.04f; s.SonarEcho = true; return s; }), -0.05f, SafetyFlags.None, false },
            new object[] { "18 obstacle ignored on dock final", With(In(0.03f, 0f, DriveMode.DockFinal), s => { s.SonarDistance = 0.02f; s.SonarEcho = true; return s; }), 0.03f, SafetyFlags.None, false },
            new object[] { "19 IR proximity: forward blocked", With(In(0.1f), s => { s.ProximityNear = true; return s; }), 0f, SafetyFlags.ProximityBlock, false },
            new object[] { "20 picked up: motors off", With(In(0.1f), s => { s.PickedUp = true; return s; }), 0f, SafetyFlags.PickedUp, false },
            new object[] { "21 tilted 30°: motors off", With(In(0.1f), s => { s.TiltDeg = 30f; return s; }), 0f, SafetyFlags.PickedUp, false },
            new object[] { "22 tilted 10°: fine", With(In(0.1f), s => { s.TiltDeg = 10f; return s; }), 0.1f, SafetyFlags.None, false },
            new object[] { "23 stall: motors off", With(In(0.1f), s => { s.StallDetected = true; return s; }), 0f, SafetyFlags.Stalled, false },
            new object[] { "24 battery 6.5 V: warn, still drives", With(In(0.1f), s => { s.BatteryVolts = 6.5f; return s; }), 0.1f, SafetyFlags.BatteryLow, false },
            new object[] { "25 battery cut-off: stop", With(In(0.1f), s => { s.BatteryShutdown = true; return s; }), 0f, SafetyFlags.Shutdown, true },
            new object[] { "26 SoC 90 °C: warn, still drives", With(In(0.1f), s => { s.SocTempC = 90f; return s; }), 0.1f, SafetyFlags.Hot, false },
            new object[] { "27 brain lost while owning motion: stop", With(In(0.1f), s => { s.BrainOwnsMotion = true; s.BrainHeartbeatAge = 1.5f; return s; }), 0f, SafetyFlags.BrainLost, false },
            new object[] { "28 brain quiet but not owning motion: fine", With(In(0.1f), s => { s.BrainHeartbeatAge = 9f; return s; }), 0.1f, SafetyFlags.None, false },
            new object[] { "29 brain heartbeat fresh: fine", With(In(0.1f), s => { s.BrainOwnsMotion = true; s.BrainHeartbeatAge = 0.2f; return s; }), 0.1f, SafetyFlags.None, false },
            new object[] { "30 both front and rear cliffs: brake", With(In(0.1f), s => { s.CliffLeft = true; s.CliffBack = true; return s; }), 0f, SafetyFlags.CliffFront, true },
        };

        [TestCaseSource(nameof(Table))]
        public void VetoV2_Table(string name, SafetyInputs input, float linear, SafetyFlags flag, bool brake)
        {
            var o = Veto().Evaluate(input, 0f);
            Assert.That(o.Applied.Linear, Is.EqualTo(linear).Within(0.001f), name);
            Assert.That(o.Brake, Is.EqualTo(brake), $"{name}: brake");
            if (flag == SafetyFlags.None) Assert.That(o.Flags & ~SafetyFlags.SpeedCapped, Is.EqualTo(SafetyFlags.None), $"{name}: flags {o.Flags}");
            else Assert.That((o.Flags & flag) != 0, Is.True, $"{name}: flags {o.Flags}");
        }

        [Test]
        public void FrontCliff_ForcedReverse_ThenForwardLocked_UntilTurned60()
        {
            var v = Veto();
            var s = In(0.1f);
            s.CliffLeft = true;
            v.Evaluate(s, 0f);                               // brake
            s.CliffLeft = false;
            var o = v.Evaluate(s, 0.01f);
            Assert.That(o.Applied.Linear, Is.LessThan(0f), "forced reverse");
            s.EncoderDistance = -0.031f;
            o = v.Evaluate(s, 0.5f);
            Assert.That(o.Applied.Linear, Is.EqualTo(0f), "forward locked after the reverse");
            Assert.That((o.Flags & SafetyFlags.ForwardLocked) != 0);
            s.EncoderHeading = 70f * Mathf.Deg2Rad;
            o = v.Evaluate(s, 1f);
            Assert.That(o.Applied.Linear, Is.GreaterThan(0f), "unlocked after turning 70°");
        }

        [Test]
        public void FrontCliff_NoReverse_WhenRearAlsoCliff()
        {
            var v = Veto();
            var s = In(0.1f);
            s.CliffRight = true;
            s.CliffBack = true;
            v.Evaluate(s, 0f);
            s.CliffRight = false;
            var o = v.Evaluate(s, 0.01f);
            Assert.That((o.Flags & SafetyFlags.Reversing) == 0, "no forced reverse toward a rear edge");
        }

        [Test]
        public void RearCliff_ForcedForward_ThenReverseLocked()
        {
            var v = Veto();
            var s = In(-0.05f);
            s.CliffBack = true;
            v.Evaluate(s, 0f);
            s.CliffBack = false;
            var o = v.Evaluate(s, 0.01f);
            Assert.That(o.Applied.Linear, Is.GreaterThan(0f), "forced forward");
            Assert.That((o.Flags & SafetyFlags.ForcedForward) != 0);
            s.EncoderDistance = 0.031f;
            o = v.Evaluate(s, 0.5f);
            Assert.That(o.Applied.Linear, Is.EqualTo(0f), "reverse locked");
            Assert.That((o.Flags & SafetyFlags.ReverseLocked) != 0);
            s.Request = new MotorRequest(0.1f, 0f, DriveMode.Normal);
            Assert.That(v.Evaluate(s, 0.6f).Applied.Linear, Is.GreaterThan(0f), "forward is fine");
        }

        [Test]
        public void EStop_HoldsServos_AndBeatsEverything()
        {
            var v = Veto();
            v.SetEStop(true, 0f);
            var o = v.Evaluate(In(0.1f), 0f);
            Assert.That(o.Applied.IsStop && o.HoldServos && o.Brake);
        }

        [Test]
        public void PickedUp_RelaxesServos()
        {
            var s = In(0f);
            s.PickedUp = true;
            Assert.That(Veto().Evaluate(s, 0f).RelaxServos);
        }

        [Test]
        public void Events_AreLogged()
        {
            var v = Veto();
            int raised = 0;
            v.EventRaised += e => raised++;
            var s = In(0.1f);
            s.CliffLeft = true;
            v.Evaluate(s, 0f);
            Assert.That(raised, Is.GreaterThan(0));
            foreach (var e in v.RecentEvents) { Assert.That(e.Rule, Is.EqualTo("CLIFF_FRONT")); break; }
        }

        [Test]
        public void D2Defaults_RearCliff_OnlyBlocksReverse()
        {
            var v = new SafetyVeto(ScriptableObject.CreateInstance<SafetyConfig>(), ScriptableObject.CreateInstance<RobotConfig>());
            var s = In(0.1f);
            s.CliffBack = true;
            Assert.That(v.Evaluate(s, 0f).Applied.Linear, Is.GreaterThan(0f), "D2: forward still allowed with a back edge");
        }
    }
}
