using DeskBuddy.Brain;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Behaviours
{
    /// <summary>
    /// Dock homing without an IR receiver (PerceptBot D3 until the AprilTag docking of Phase 4): a planned trip
    /// to the approach point, then a straight run in on the robot's own pose estimate (odometry, fixed by the
    /// dock markers when seen), steering at the remembered docked pose. A miss backs off and tries again.
    /// </summary>
    public partial class DockBehaviour
    {
        /// <summary>Within this distance of the approach point (m) the blind run may start.</summary>
        const float BlindStartRadius = 0.06f;
        /// <summary>Steering gain on the bearing error (rad/s per rad).</summary>
        const float BlindSteerGain = 2.5f;
        /// <summary>
        /// Overshoot allowed past the docked pose before calling it a miss (m). The sprocket slips while it climbs the
        /// ramp, so odometry runs 2-3 cm ahead there; the back wall stops a real overshoot (→ stall) anyway.
        /// </summary>
        const float BlindOvershoot = 0.06f;
        /// <summary>Switch to the final docking speed this close to the docked pose (m): from the ramp's start.</summary>
        const float BlindFinalDistance = 0.12f;

        /// <summary>
        /// Shortest look-ahead for the lateral correction (m): the robot aims at a point this far down the dock axis,
        /// so a sideways error (rails allow ±8 mm) becomes a gentle heading change, never a swerve.
        /// </summary>
        const float BlindLookAhead = 0.06f;

        /// <summary>
        /// Head tilt while docking (deg, − = down): the dock's tag is 45 mm up and the camera 115 mm, so a level head
        /// loses it inside ~25 cm. P4's attention layer takes this over.
        /// </summary>
        const float DockLookTiltDeg = -15f;

        /// <summary>Extra time allowed for the run beyond length / final speed (s).</summary>
        const float BlindSlackTime = 6f;

        bool _blind;
        float _blindLength;

        /// <summary>True when the robot has no IR receiver: every beam-based step is replaced.</summary>
        static bool NoIr(BlackBoard bb) => !bb.Config.robot.hasIrReceiver;

        /// <summary>Instead of an IR scan: run in from the approach point, or plan a trip there first.</summary>
        void BeginBlindOrSeek(BlackBoard bb)
        {
            var approach = bb.Config.nav.dockApproach;
            // _seekScanned = a trip to the approach point just finished: run in from here whatever the
            // estimate says (re-planning would loop); otherwise plan a trip first when far from it.
            bb.LookRequest?.Invoke(0f, DockLookTiltDeg);   // keep the tag in view on the way in
            if (!_seekScanned && Vector2.Distance(bb.Pose.Position, approach) > BlindStartRadius)
            {
                BeginSeek(bb, "no IR receiver: odometry trip to the approach point");
                return;
            }
            _seekScanned = false;
            _blind = true;
            bb.LookRequest?.Invoke(0f, DockLookTiltDeg);
            _blindLength = Vector2.Distance(bb.Pose.Position, bb.DockPose.Position);
            SetState(DockState.Approach, bb, $"no IR receiver: straight run of {_blindLength * 1000f:F0} mm on odometry");
        }

        MotorRequest TickBlind(BlackBoard bb)
        {
            var c = bb.Config.behaviour;
            // Remaining distance along the dock axis, from the current pose estimate (marker fixes included).
            var dock = bb.DockPose;
            var to = dock.Position - bb.Pose.Position;
            float remaining = Vector2.Dot(to, dock.Forward);
            float maxTime = _blindLength / bb.Config.robot.speedDockFinal + BlindSlackTime;
            if (remaining < -BlindOvershoot || bb.Time - _stateStart > maxTime)
                return BeginBackoff(bb, $"no contact (estimate {remaining * 1000f:F0} mm to go)");
            if ((bb.Telemetry.Safety & SafetyFlags.Stalled) != 0)
                return BeginBackoff(bb, "stalled on the run in");
            // Aim at the docked pose while far; near it, follow the dock axis and steer out any sideways error
            // (a marker fix late in the run often moves the estimate sideways).
            float lateral = to.x * Mathf.Cos(dock.Heading) - to.y * Mathf.Sin(dock.Heading);
            float target = remaining > BlindFinalDistance
                ? Mathf.Atan2(to.x, to.y)
                : dock.Heading + Mathf.Atan2(lateral, Mathf.Max(remaining, BlindLookAhead));
            float steer = Mathf.Clamp(Pose2D.WrapAngle(target - bb.Pose.Heading) * BlindSteerGain, -c.dockSteer, c.dockSteer);
            return remaining > BlindFinalDistance
                ? new MotorRequest(c.dockApproachSpeed, steer, DriveMode.Careful)
                : new MotorRequest(bb.Config.robot.speedDockFinal, steer, DriveMode.DockFinal);
        }
    }
}
