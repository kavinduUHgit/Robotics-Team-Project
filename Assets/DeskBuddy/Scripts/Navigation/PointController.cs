using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Navigation
{
    /// <summary>
    /// Simple "drive to a point" controller on the pose estimate: turn on the spot if the
    /// target is far off to the side, otherwise drive and steer with a P controller, slowing
    /// near the goal. Used for short hops; long trips go through the planner and PathFollower.
    /// </summary>
    public static class PointController
    {
        /// <summary>Compute a request towards a target.</summary>
        /// <param name="pose">Current pose estimate.</param>
        /// <param name="target">Goal (x, z).</param>
        /// <param name="maxSpeed">Cruise speed (m/s).</param>
        /// <param name="nav">Gains and limits.</param>
        /// <param name="mode">Drive mode for the request.</param>
        public static MotorRequest Steer(Pose2D pose, Vector2 target, float maxSpeed, NavConfig nav,
            DriveMode mode = DriveMode.Normal)
        {
            float dist = Vector2.Distance(pose.Position, target);
            float err = pose.RelativeBearingTo(target);
            float w = Mathf.Clamp(nav.headingKp * err, -nav.maxTurnRate, nav.maxTurnRate);
            if (Mathf.Abs(err) * Mathf.Rad2Deg > nav.turnInPlaceAngle)
                return new MotorRequest(0f, w, mode);
            // Slow down near the goal and when pointing away from it (cos of the error).
            float speed = Mathf.Min(maxSpeed, nav.minDriveSpeed + dist * nav.approachSlowGain) * Mathf.Cos(err);
            return new MotorRequest(Mathf.Max(0f, speed), w, mode);
        }

        /// <summary>Angular velocity that turns towards a heading (P control with a minimum rate).</summary>
        public static float TurnToward(float currentHeading, float targetHeading, float kp, float minRate, float maxRate)
        {
            float err = Pose2D.WrapAngle(targetHeading - currentHeading);
            float w = kp * err;
            if (Mathf.Abs(w) < minRate) w = Mathf.Sign(err) * minRate;
            return Mathf.Clamp(w, -maxRate, maxRate);
        }
    }
}
