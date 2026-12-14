using DeskBuddy.Core;
using DeskBuddy.Firmware;
using DeskBuddy.Navigation;
using DeskBuddy.Sensors;
using NUnit.Framework;
using UnityEngine;

namespace DeskBuddy.Tests
{
    /// <summary>Battery model, median filter and odometry maths.</summary>
    public class CoreModelTests
    {
        static BatteryConfig Battery() => ScriptableObject.CreateInstance<BatteryConfig>();

        [Test]
        public void Battery_FullPackReadsAboutEightPointFourVolts()
        {
            var b = new BatteryModel(Battery(), 1f);
            b.Step(0f, false, 0.01f);
            Assert.That(b.TerminalVoltage, Is.InRange(8.2f, 8.45f));
        }

        [Test]
        public void Battery_VoltageFallsAsChargeFalls()
        {
            var cfg = Battery();
            float last = float.MaxValue;
            for (float soc = 1f; soc >= 0.1f; soc -= 0.1f)
            {
                var b = new BatteryModel(cfg, soc);
                b.Step(0.1f, false, 0.01f);
                Assert.That(b.TerminalVoltage, Is.LessThanOrEqualTo(last + 1e-4f), $"at {soc:0.0}");
                last = b.TerminalVoltage;
            }
        }

        [Test]
        public void Battery_DrainsUnderLoad()
        {
            var b = new BatteryModel(Battery(), 0.8f);
            for (int i = 0; i < 600; i++) b.Step(0.5f, false, 1f);
            Assert.That(b.StateOfCharge, Is.LessThan(0.8f));
        }

        [Test]
        public void Battery_CutsOffWhenEmpty()
        {
            var b = new BatteryModel(Battery(), 0.02f);
            for (int i = 0; i < 3600 && !b.IsShutdown; i++) b.Step(1f, false, 1f);
            Assert.That(b.IsShutdown, Is.True);
        }

        [Test]
        public void Battery_ChargesOnTheDock()
        {
            var b = new BatteryModel(Battery(), 0.3f);
            for (int i = 0; i < 300; i++) b.Step(0.05f, true, 1f);
            Assert.That(b.IsCharging, Is.True);
            Assert.That(b.StateOfCharge, Is.GreaterThan(0.3f));
        }

        [Test]
        public void Battery_ChargeCurrentTapersNearFull()
        {
            var b = new BatteryModel(Battery(), 0.5f);
            Assert.That(b.ChargerCurrent(0.99f), Is.LessThan(b.ChargerCurrent(0.5f)));
        }

        [Test]
        public void Median_RejectsASingleSpike()
        {
            var f = new MedianFilter(5);
            foreach (var v in new[] { 0.30f, 0.31f, 4.0f, 0.29f, 0.30f }) f.Add(v);
            Assert.That(f.Value, Is.EqualTo(0.30f).Within(0.011f));
        }

        [Test]
        public void Median_OfOddWindowIsTheMiddleValue()
        {
            var f = new MedianFilter(3);
            f.Add(3f); f.Add(1f);
            Assert.That(f.Add(2f), Is.EqualTo(2f));
        }

        [Test]
        public void Median_FollowsAStepChangeAfterHalfTheWindow()
        {
            var f = new MedianFilter(5);
            for (int i = 0; i < 5; i++) f.Add(1f);
            f.Add(0.2f); f.Add(0.2f);
            Assert.That(f.Value, Is.EqualTo(1f));
            f.Add(0.2f);
            Assert.That(f.Value, Is.EqualTo(0.2f));
        }

        [Test]
        public void Median_ResetForgetsOldSamples()
        {
            var f = new MedianFilter(3);
            f.Add(5f); f.Add(5f); f.Add(5f);
            f.Reset();
            Assert.That(f.Add(1f), Is.EqualTo(1f));
        }

        const float R = 0.032f, Track = 0.086f;
        const int Cpr = 360;

        static long Ticks(float metres) => (long)Mathf.Round(metres / (2f * Mathf.PI * R) * Cpr);

        [Test]
        public void Odometry_StraightLineGoesForward()
        {
            var o = new Odometry(R, Cpr, Track);
            o.SetPose(new Pose2D(0f, 0f, 0f));
            o.Update(0, 0);
            long t = Ticks(0.2f);
            o.Update(t, t);
            Assert.That(o.Pose.Position.y, Is.EqualTo(0.2f).Within(0.002f));   // heading 0 = +Z
            Assert.That(o.Pose.Position.x, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(o.Pose.Heading, Is.EqualTo(0f).Within(1e-4f));
        }

        [Test]
        public void Odometry_PureRotationStaysInPlace()
        {
            var o = new Odometry(R, Cpr, Track);
            o.SetPose(new Pose2D(0f, 0f, 0f));
            o.Update(0, 0);
            // A full turn: each wheel travels pi * track, in opposite directions.
            long t = Ticks(Mathf.PI * Track);
            for (int i = 1; i <= 36; i++) o.Update(t * i / 36, -t * i / 36);
            Assert.That(o.Pose.Position.magnitude, Is.LessThan(0.002f));
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(0f, o.Pose.Heading * Mathf.Rad2Deg)), Is.LessThan(1.5f));
            Assert.That(o.TotalTurn * Mathf.Rad2Deg, Is.EqualTo(360f).Within(2f));
        }

        [Test]
        public void Odometry_LeftWheelFasterTurnsRight()
        {
            var o = new Odometry(R, Cpr, Track);
            o.SetPose(new Pose2D(0f, 0f, 0f));
            o.Update(0, 0);
            o.Update(Ticks(0.05f), Ticks(0.03f));
            Assert.That(o.Pose.Heading, Is.GreaterThan(0f));   // + heading = clockwise / right
        }
    }
}
