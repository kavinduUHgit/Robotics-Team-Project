using DeskBuddy.Core;
using DeskBuddy.Firmware;
using NUnit.Framework;
using UnityEngine;

namespace DeskBuddy.Tests
{
    /// <summary>The firmware's stall check: driving into something, and turning on the spot.</summary>
    public class StallDetectorTests
    {
        const float MaxWheelSpeed = 0.25f;
        const float Dt = 0.02f;
        const float Long = 1f;   // well past the stall time

        static bool Run(StallDetector d, Vector2 pwm, Vector2 speed, Vector2 current)
        {
            bool fired = false;
            for (float t = 0f; t < Long; t += Dt) fired |= d.Update(pwm, speed, current, MaxWheelSpeed, Dt);
            return fired;
        }

        static StallDetector Make() => new StallDetector(ScriptableObject.CreateInstance<SafetyConfig>());

        [Test]
        public void DrivingStraight_HighCurrent_IsAStall()
        {
            // Tyres slipping against a low obstacle: still turning, but working hard.
            Assert.That(Run(Make(), new Vector2(0.6f, 0.6f), new Vector2(0.1f, 0.1f), new Vector2(0.5f, 0.5f)), Is.True);
        }

        [Test]
        public void TurningOnTheSpot_HighCurrent_ButWheelsTurning_IsNotAStall()
        {
            // Tyre scrub loads the motors while the robot is still going round.
            Assert.That(Run(Make(), new Vector2(-0.45f, 0.45f), new Vector2(-0.04f, 0.03f), new Vector2(0.4f, 0.4f)), Is.False);
        }

        [Test]
        public void TurningOnTheSpot_WheelsStopped_IsAStall()
        {
            // The body's corner against a prop: the wheels stop.
            Assert.That(Run(Make(), new Vector2(-0.45f, 0.45f), new Vector2(-0.001f, 0.001f), new Vector2(0.6f, 0.6f)), Is.True);
        }
    }
}
