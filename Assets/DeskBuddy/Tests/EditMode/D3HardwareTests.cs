using DeskBuddy.Hardware;
using NUnit.Framework;
using UnityEngine;

namespace DeskBuddy.Tests
{
    /// <summary>Maths of the D3 hardware simulation (spec 6, Done-when: EditMode tests for each device's maths).</summary>
    public class D3HardwareTests
    {
        HardwareConfigD3 _hw;

        [SetUp]
        public void SetUp() => _hw = ScriptableObject.CreateInstance<HardwareConfigD3>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_hw);

        // ---------------------------------------------------------------- ToF floor model
        TofFloorModel Floor() => new TofFloorModel(8, 3, _hw.tof.fovDeg, 0.032f, _hw.tof.pitchDeg, _hw.tof.maxRange);

        [Test]
        public void TofMapMargin_IgnoresNoiseOnBareDesk_ButStillSeesAPhone()
        {
            var floor = Floor();
            var noise = new Vector2(0.003f, 0.015f);
            int seen = 0;
            for (int z = 0; z < floor.Expected.Length; z++)
            {
                float e = floor.Expected[z];
                if (float.IsInfinity(e) || e > 0.5f) continue;
                seen++;
                float margin = Mathf.Max(0.015f, floor.DeskMargin(z, noise, 3f, 0.5f));
                Assert.That(margin, Is.GreaterThanOrEqualTo(3f * TofFloorModel.NoiseSigma(e, noise)), $"zone {z}: noise alone must not mark");
                // The beam meets the top of something h high at (1 - h / mount height) of the way to the desk.
                float phoneTop = e * (1f - 0.008f / floor.MountHeight);
                if (e > 0.12f) Assert.That(phoneTop - e, Is.LessThan(-margin), $"zone {z} at {e:F2} m: an 8 mm phone still counts");
            }
            Assert.That(seen, Is.GreaterThan(0), "set-up: some zones see the desk within half a metre");
        }

        [Test]
        public void Tof_BottomRowSeesTheDeskTopRowDoesNot()
        {
            var f = Floor();
            for (int c = 0; c < 8; c++)
            {
                Assert.That(float.IsInfinity(f.Expected[f.Index(0, c)]), "top row looks above the horizon");
                float bottom = f.Expected[f.Index(7, c)];
                Assert.That(bottom, Is.GreaterThan(0.03f).And.LessThan(0.2f), "bottom row hits the desk nearby");
            }
            // Lower rows see the desk closer.
            Assert.That(f.Expected[f.Index(7, 4)], Is.LessThan(f.Expected[f.Index(6, 4)]));
        }

        [Test]
        public void Tof_ExpectedMatchesFlatDeskGeometry()
        {
            // Bottom row: the steepest sub-ray is 22.5 - 7·5.625 - 2.5·1.875 = -21.56° in the sensor, -26.56° with the
            // 5° mount pitch → 32 mm / sin(26.56°) = 71.6 mm (a centre column, where azimuth hardly matters).
            var f = Floor();
            float steepest = (22.5f - 7f * 5.625f - 2.5f * 1.875f - 5f) * Mathf.Deg2Rad;
            Assert.That(f.Expected[f.Index(7, 3)], Is.EqualTo(0.032f / -Mathf.Sin(steepest)).Within(0.002f));
        }

        [Test]
        public void Tof_KeyboardHeightObjectIsObstacle_DeskIsNot()
        {
            var f = Floor();
            int z = f.Index(7, 4);
            float e = f.Expected[z];
            Assert.That(f.IsObstacle(z, e + 0.004f, TofZoneStatus.Valid, -0.015f), Is.False, "desk + noise");
            // A 25 mm keyboard edge 6 cm ahead: the ray stops far short of the desk.
            Assert.That(f.IsObstacle(z, e - 0.03f, TofZoneStatus.Valid, -0.015f), Is.True);
            Assert.That(f.IsObstacle(z, 0f, TofZoneStatus.NoTarget, -0.015f), Is.False);
            // Zones above the horizon: anything inside the range is an obstacle.
            Assert.That(f.IsObstacle(f.Index(0, 0), 1.0f, TofZoneStatus.Valid, -0.015f), Is.True);
        }

        [Test]
        public void Tof_DropOffOnlyInBottomRow()
        {
            var f = Floor();
            int z = f.Index(7, 2);
            Assert.That(f.IsDropOff(z, 0f, TofZoneStatus.NoTarget, 0.04f), Is.True, "no return where the desk should be");
            Assert.That(f.IsDropOff(z, f.Expected[z] + 0.08f, TofZoneStatus.Valid, 0.04f), Is.True, "much farther than the desk");
            Assert.That(f.IsDropOff(z, f.Expected[z] + 0.01f, TofZoneStatus.Valid, 0.04f), Is.False);
            Assert.That(f.IsDropOff(f.Index(6, 2), 0f, TofZoneStatus.NoTarget, 0.04f), Is.False, "only the bottom row");
        }

        [Test]
        public void Tof_NoiseAndBrightLight()
        {
            Assert.That(TofFloorModel.NoiseSigma(1f, _hw.tof.noise), Is.EqualTo(0.018f).Within(1e-5f));
            Assert.That(TofFloorModel.MaxRangeForLux(300f, _hw.tof), Is.EqualTo(4f));
            Assert.That(TofFloorModel.MaxRangeForLux(5000f, _hw.tof), Is.EqualTo(2.5f));
        }

        [Test]
        public void Tof_FourByFourHasSameSampling()
        {
            var f4 = new TofFloorModel(4, 6, _hw.tof.fovDeg, 0.032f, _hw.tof.pitchDeg, 4f);
            Assert.That(f4.Directions.Length, Is.EqualTo(Floor().Directions.Length));
            Assert.That(f4.Expected.Length, Is.EqualTo(16));
        }

        // ---------------------------------------------------------------- proximity
        [Test]
        public void Proximity_InverseSquareAndAlbedo()
        {
            var p = _hw.proximity;
            Assert.That(ProximityMath.Counts(1f, 0.02f, p), Is.EqualTo(4000f).Within(0.01f));
            Assert.That(ProximityMath.Counts(1f, 0.04f, p), Is.EqualTo(1000f).Within(0.01f));
            Assert.That(ProximityMath.Counts(0.08f, 0.02f, p), Is.EqualTo(320f).Within(0.01f), "black keyboard");
            Assert.That(ProximityMath.Counts(1f, 0.001f, p), Is.EqualTo(65535f), "16-bit clamp");
            Assert.That(ProximityMath.Counts(1f, 0.5f, p), Is.EqualTo(0f), "beyond range");
            Assert.That(ProximityMath.DistanceFor(1000f, 1f, p), Is.EqualTo(0.04f).Within(1e-4f));
        }

        // ---------------------------------------------------------------- IMU events
        [Test]
        public void Imu_PickupNeedsAccelAndCliffs()
        {
            var d = new ImuEventDetector(_hw.imu);
            var lifted = new Vector3(0f, 1.5f, 0f);
            ImuEvent ev = ImuEvent.None;
            for (int i = 0; i < 100; i++) ev = d.Step(lifted, 0.005f, false) == ImuEvent.PickedUp ? ImuEvent.PickedUp : ev;
            Assert.That(ev, Is.EqualTo(ImuEvent.None), "cliffs still see the desk");
            d = new ImuEventDetector(_hw.imu);
            int firstAt = -1;
            for (int i = 0; i < 100; i++) if (d.Step(lifted, 0.005f, true) == ImuEvent.PickedUp && firstAt < 0) firstAt = i;
            Assert.That(firstAt * 0.005f, Is.GreaterThanOrEqualTo(0.195f).And.LessThan(0.35f), "after ~200 ms (+ low-pass settle)");
            Assert.That(d.PickedUp);
            d.Step(Vector3.up, 0.005f, false);
            Assert.That(d.PickedUp, Is.False, "set down");
        }

        [Test]
        public void Imu_ShakeFromReversals()
        {
            var d = new ImuEventDetector(_hw.imu);
            bool shake = false;
            // 4 Hz side-to-side shaking at 1 g: 8 reversals per second.
            for (int i = 0; i < 200; i++)
            {
                float t = i * 0.005f;
                var a = new Vector3(Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 4f * t)) * 1f, 1f, 0f);
                shake |= d.Step(a, 0.005f, false) == ImuEvent.Shake;
            }
            Assert.That(shake);
        }

        [Test]
        public void Imu_BumpFromJerkNotFromRest()
        {
            var d = new ImuEventDetector(_hw.imu);
            for (int i = 0; i < 100; i++) Assert.That(d.Step(Vector3.up, 0.005f, false), Is.EqualTo(ImuEvent.None));
            Assert.That(d.Step(new Vector3(6f, 1f, 0f), 0.005f, false), Is.EqualTo(ImuEvent.Bump));
            // A jolt is not a tilt (it used to read as one and cut the motors).
            Assert.That(d.TiltDeg, Is.LessThan(5f));
        }

        [Test]
        public void Imu_Tilt_IgnoresBrakingJolts_SeesRealTips()
        {
            var d = new ImuEventDetector(_hw.imu);
            for (int i = 0; i < 100; i++) d.Step(Vector3.up, 0.005f, false, Vector3.zero);
            // Hard braking / a collision: 0.6 g sideways for 60 ms, no rotation.
            for (int i = 0; i < 12; i++) d.Step(new Vector3(0f, 1f, -0.6f), 0.005f, false, Vector3.zero);
            Assert.That(d.TiltDeg, Is.LessThan(10f), "braking read as tilt");
            // A real tip: 30° about the body X axis in 0.3 s; the gyro sees it at once.
            var g = new Vector3(100f, 0f, 0f);
            var rot = Quaternion.identity;
            for (int i = 0; i < 60; i++)
            {
                rot *= Quaternion.AngleAxis(100f * 0.005f, Vector3.right);
                d.Step(Quaternion.Inverse(rot) * Vector3.up, 0.005f, false, g);
            }
            Assert.That(d.TiltDeg, Is.EqualTo(30f).Within(2f));
        }

        [Test]
        public void Imu_Tilt_StaticSlopeFromAccelerometerAlone()
        {
            var d = new ImuEventDetector(_hw.imu);
            var leaning = Quaternion.Inverse(Quaternion.AngleAxis(20f, Vector3.forward)) * Vector3.up;
            for (int i = 0; i < 600; i++) d.Step(leaning, 0.005f, false, Vector3.zero);   // 3 s at rest on a slope
            Assert.That(d.TiltDeg, Is.EqualTo(20f).Within(1f));
        }

        // ---------------------------------------------------------------- touch
        [Test]
        public void Touch_PatDoubleTapHoldStroke()
        {
            var c = new TouchGestureClassifier(_hw.touch);
            c.Press(0f);
            Assert.That(c.Release(0.1f, Vector2.zero), Is.EqualTo(TouchGesture.Pat));
            c.Press(0.2f);
            Assert.That(c.Release(0.3f, Vector2.zero), Is.EqualTo(TouchGesture.DoubleTap));

            c.Press(1f);
            Assert.That(c.Tick(1.5f), Is.EqualTo(TouchGesture.None));
            Assert.That(c.Tick(2.1f), Is.EqualTo(TouchGesture.Hold));
            Assert.That(c.Tick(2.5f), Is.EqualTo(TouchGesture.None), "hold reported once");
            Assert.That(c.Release(3f, Vector2.zero), Is.EqualTo(TouchGesture.None));

            c.Press(4f);
            Assert.That(c.Release(4.4f, new Vector2(0.025f, 0f)), Is.EqualTo(TouchGesture.Stroke));
            Assert.That(c.StrokeDirection.x, Is.EqualTo(1f).Within(1e-4f));

            c.Press(5f);
            Assert.That(c.Release(5.01f, Vector2.zero), Is.EqualTo(TouchGesture.None), "20 ms debounce");
            c.Press(6f);
            Assert.That(c.Release(6.5f, Vector2.zero), Is.EqualTo(TouchGesture.None), "too long for a pat, too short for a hold");
        }

        // ---------------------------------------------------------------- DoA
        [Test]
        public void Doa_FrontBackAmbiguity()
        {
            var m = _hw.mics;
            var front = DoaEstimator.Estimate(30f, 0.6f, 0f, m);
            Assert.That(front.Theta, Is.EqualTo(30f).Within(1e-3f));
            Assert.That(front.Mirror, Is.EqualTo(150f).Within(1e-3f));
            Assert.That(front.Confidence, Is.GreaterThan(front.MirrorConfidence));

            var back = DoaEstimator.Estimate(150f, 0.6f, 0f, m);
            Assert.That(back.Theta, Is.EqualTo(30f).Within(1e-3f), "a two-mic array folds to the front");
            Assert.That(back.Mirror, Is.EqualTo(150f).Within(1e-3f));
            Assert.That(back.MirrorConfidence, Is.GreaterThan(back.Confidence));

            var left = DoaEstimator.Estimate(-60f, 0.6f, 1f, m);
            Assert.That(left.Theta, Is.EqualTo(-52f).Within(1e-3f), "σ 8°: a +1σ draw");
            Assert.That(left.Mirror, Is.EqualTo(-128f).Within(1e-3f));
            Assert.That(DoaEstimator.Estimate(0f, 1f, 0f, m).LevelDb, Is.EqualTo(m.speechDbAt1m).Within(1e-3f));
            Assert.That(DoaEstimator.Estimate(0f, 2f, 0f, m).LevelDb, Is.EqualTo(m.speechDbAt1m - 6.02f).Within(0.01f));
        }

        // ---------------------------------------------------------------- thermal
        [Test]
        public void Thermal_SettlesAndThrottles()
        {
            var t = new ThermalModel(_hw.thermal);
            for (int i = 0; i < 20000; i++) t.Step(_hw.power.idleW, 0.05f);
            Assert.That(t.TempC, Is.GreaterThan(40f).And.LessThan(65f), "idle settles warm, below throttle");
            Assert.That(t.Throttled, Is.False);
            for (int i = 0; i < 20000; i++) t.Step(_hw.power.llmW, 0.05f);
            Assert.That(t.FanLevel, Is.GreaterThanOrEqualTo(2), "LLM load spins the fan up");
            Assert.That(t.TempC, Is.LessThan(_hw.thermal.throttleC), "the active cooler copes with the LLM");
            t.SetTemp(90f);
            t.Step(30f, 0.001f);
            Assert.That(t.Throttled);
        }

        // ---------------------------------------------------------------- INA219
        [Test]
        public void Ina219_Quantises()
        {
            var r = Ina219Reading.From(7.4013f, 0.12345f, 0f);
            Assert.That(r.Volts, Is.EqualTo(7.400f).Within(1e-5f));
            Assert.That(r.Amps, Is.EqualTo(0.1235f).Within(1e-6f));
            Assert.That(r.Watts, Is.EqualTo(r.Volts * r.Amps).Within(1e-6f));
            Assert.That(Ina219Reading.From(8.2f, -1.5f, 0f).Amps, Is.LessThan(0f), "charging reads negative");
        }

        // ---------------------------------------------------------------- IMU gyro
        [Test]
        public void ImuGyro_MeasuresTheTurnThatReallyHappened()
        {
            const float dt = 0.005f;
            var from = Quaternion.Euler(-5f, 319f, 2f);   // tail up on a monitor stand
            Assert.That(ImuIcm42688.MeasuredRate(from, from, dt).magnitude, Is.EqualTo(0f).Within(1e-3f), "not turning reads zero");
            var rate = ImuIcm42688.MeasuredRate(from, from * Quaternion.AngleAxis(0.3f, Vector3.up), dt);
            Assert.That(rate.y * Mathf.Rad2Deg, Is.EqualTo(60f).Within(0.5f), "0.3° in 5 ms about the body's own axis");
            Assert.That(Mathf.Abs(rate.x) + Mathf.Abs(rate.z), Is.LessThan(0.01f));
            var back = ImuIcm42688.MeasuredRate(Quaternion.Euler(0f, 359.9f, 0f), Quaternion.Euler(0f, 0.1f, 0f), dt);
            Assert.That(back.y * Mathf.Rad2Deg, Is.EqualTo(40f).Within(0.5f), "across north");
        }

        // ---------------------------------------------------------------- LEDs
        [Test]
        public void Led_GammaAndBrightness()
        {
            var l = _hw.lights;
            var full = LedBar.Emitted(Color.white, 1f, l);
            Assert.That(full.r, Is.EqualTo(l.ledEmission).Within(1e-4f));
            var half = LedBar.Emitted(new Color(0.5f, 0f, 0f), 1f, l);
            Assert.That(half.r, Is.EqualTo(Mathf.Pow(0.5f, l.gamma) * l.ledEmission).Within(1e-4f));
            Assert.That(LedBar.Emitted(Color.white, 0f, l).g, Is.EqualTo(0f));
        }
    }
}
