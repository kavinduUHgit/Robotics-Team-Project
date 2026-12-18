using DeskBuddy.Firmware;
using DeskBuddy.Hardware;
using NUnit.Framework;
using UnityEngine;

namespace DeskBuddy.Tests
{
    /// <summary>D3 neck: servo model (profile, dead band, quantisation, limits) and the firmware servo controller.</summary>
    public class D3NeckTests
    {
        const float Dt = 0.005f;
        HardwareConfigD3 _hw;

        [SetUp] public void SetUp() => _hw = ScriptableObject.CreateInstance<HardwareConfigD3>();
        [TearDown] public void TearDown() => Object.DestroyImmediate(_hw);

        float RunUntilSettled(ServoModel s, int maxSteps = 4000)
        {
            float t = 0f;
            for (int i = 0; i < maxSteps && s.Moving; i++) { s.Step(Dt); t += Dt; }
            return t;
        }

        [Test]
        public void Servo_RejectsNonFiniteCommands()
        {
            var s = new ServoModel(_hw.neck, _hw.neck.panHardDeg);
            s.Command(30f);
            Assert.IsFalse(s.Command(float.NaN));
            Assert.IsFalse(s.Command(float.PositiveInfinity));
            Assert.AreEqual(30f, s.CommandedAngle, 0.5f);
            s.Command(720f);
            Assert.LessOrEqual(s.CommandedAngle, _hw.neck.panHardDeg.y);
        }

        [Test]
        public void Servo_ReachesTarget_WithinTrapezoidTime()
        {
            var s = new ServoModel(_hw.neck, _hw.neck.panHardDeg);
            s.Command(90f);
            float t = RunUntilSettled(s);
            Assert.AreEqual(90f, s.ProfileAngle, 1e-3f);
            // 90° at 360°/s with 3000°/s² ramps: 0.25 s cruise-equivalent + 0.12 s ramp ≈ 0.37 s (±0.05).
            Assert.That(t, Is.InRange(0.32f, 0.42f));
        }

        [Test]
        public void Servo_NeverExceedsSpeedOrAccelerationLimits()
        {
            var s = new ServoModel(_hw.neck, _hw.neck.panHardDeg);
            s.Command(-90f);
            float lastV = 0f;
            for (int i = 0; i < 400; i++)
            {
                s.Step(Dt);
                Assert.LessOrEqual(Mathf.Abs(s.Velocity), _hw.neck.maxSpeedDps + 1e-3f);
                Assert.LessOrEqual(Mathf.Abs(s.Velocity - lastV), _hw.neck.accelDps2 * Dt + 1e-3f);
                lastV = s.Velocity;
            }
        }

        [Test]
        public void Servo_IgnoresCommandsInsideDeadband_AndQuantises()
        {
            var s = new ServoModel(_hw.neck, _hw.neck.panHardDeg);
            Assert.IsTrue(s.Command(10.2f));
            Assert.AreEqual(10f, s.CommandedAngle, 1e-4f);                 // 0.5° PWM resolution
            Assert.IsFalse(s.Command(10.7f));                                // < 1° dead band
            Assert.IsTrue(s.Command(11.3f));
            Assert.AreEqual(11.5f, s.CommandedAngle, 1e-4f);
        }

        [Test]
        public void Servo_ClampsToHardLimits()
        {
            var tilt = new ServoModel(_hw.neck, _hw.neck.tiltHardDeg);
            tilt.Command(80f);
            Assert.AreEqual(_hw.neck.tiltHardDeg.y, tilt.CommandedAngle, 1e-4f);
            tilt.Command(-80f);
            Assert.AreEqual(_hw.neck.tiltHardDeg.x, tilt.CommandedAngle, 1e-4f);
            Assert.IsFalse(tilt.Command(-80f), "repeating the same end-stop command is not a change");
        }

        [Test]
        public void Controller_AppliesSoftLimits_AndRateLimit()
        {
            var c = new ServoController(_hw.neck);
            for (int i = 0; i < 1000; i++) c.Update(500f, -500f, float.PositiveInfinity, Dt);
            Assert.AreEqual(_hw.neck.panSoftDeg.y, c.Pan, 1e-4f);
            Assert.AreEqual(_hw.neck.tiltSoftDeg.x, c.Tilt, 1e-4f);
            c.Reset();
            c.Update(90f, 0f, 1000f, Dt);   // asks for more than the configured max speed
            Assert.AreEqual(_hw.neck.maxSpeedDps * Dt, c.Pan, 1e-4f);
        }

        [Test]
        public void Controller_PoseGuard_HoldsForbiddenPose()
        {
            var c = new ServoController(_hw.neck);
            c.PoseGuard.Add(new Rect(30f, -30f, 60f, 60f));   // pan 30..90 forbidden
            for (int i = 0; i < 1000; i++) c.Update(60f, 0f, float.PositiveInfinity, Dt);
            Assert.Less(c.Pan, 30f);
        }
    }
}
