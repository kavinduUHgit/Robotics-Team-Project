using DeskBuddy.Brain;
using DeskBuddy.Core;

namespace DeskBuddy.Behaviours
{
    /// <summary>
    /// Dock homing, part 2: what to do when the beam is missing (SEEK, using the remembered
    /// dock position and odometry) or weak (HOME-IN, using only the IR beam).
    /// </summary>
    public partial class DockBehaviour
    {
        bool _seekExploring, _seekScanned;
        float _homeStart;
        bool _homeTrip;

        /// <summary>A scan found nothing: go to the remembered spot, or if we just looked there, explore.</summary>
        void NoBeamFound(BlackBoard bb)
        {
            if (_seekScanned) BeginSeekExplore(bb);
            else BeginSeek(bb);
        }

        // ---------------------------------------------------------------- SEEK

        void BeginSeek(BlackBoard bb)
        {
            var c = bb.Config.behaviour;
            var target = bb.Config.nav.dockApproach;
            _seekExploring = false;
            // A planned trip: goes round bumps and edges already on the map (like the flat phone).
            StartChild(_factory.MakeTrip(bb, target, bb.DockPose.Heading), bb);
            SetState(DockState.Seek, bb, $"no beam: heading for the remembered dock approach ({target.x:F2}, {target.y:F2})");
        }

        void BeginSeekExplore(BlackBoard bb)
        {
            _seekExploring = true;
            _seekScanned = false;
            StartChild(new ExploreBehaviour(bb.Config.behaviour.dockSeekRescanInterval)
                { PickWanderHeading = _factory.PickWanderHeading }, bb);
            SetState(DockState.Seek, bb, "no beam where the dock should be: exploring");
        }

        MotorRequest TickSeek(BlackBoard bb, float dt, IrReading ir)
        {
            // Any beam on the way: home on it (IR beats odometry, which drifts).
            if (ir.SeesLeft || ir.SeesRight)
            {
                StopChild(bb);
                _seekScanned = false;
                BeginScan(bb, false);
                return MotorRequest.Stop;
            }
            var r = TickChild(bb, dt);
            if (ChildRunning) return r;
            if (_seekExploring)
            {
                BeginScan(bb, true);
                return MotorRequest.Stop;
            }
            if (Child.Status == BehaviourStatus.Succeeded)
            {
                _seekScanned = true;      // at the remembered spot, facing the dock: look around
                BeginScan(bb, false);
            }
            else BeginSeekExplore(bb);    // couldn't get there: wander and look again
            return MotorRequest.Stop;
        }

        // ---------------------------------------------------------------- HOME-IN

        void BeginHomeIn(BlackBoard bb)
        {
            var c = bb.Config.behaviour;
            _homeStart = bb.Odometry.SignedDistance;
            // Straight along the beam if the map says that's clear; otherwise a planned trip to the
            // same point, so a remembered obstacle (the flat phone) is driven round, not into.
            var goal = bb.RobotToMap(c.dockHomeInStep, 0f);
            _homeTrip = bb.Costs != null && !bb.Costs.LineClear(bb.Pose.Position, goal);
            if (_homeTrip) StartChild(_factory.MakeTrip(bb, goal, null), bb);
            SetState(DockState.HomeIn, bb, $"weak beam ({_peakStrength:F2}): " +
                (_homeTrip ? "planning round a known obstacle towards it" : "driving towards it"));
        }

        MotorRequest TickHomeIn(BlackBoard bb, float dt, IrReading ir)
        {
            var c = bb.Config.behaviour;
            bool strong = ir.Strength >= c.dockAlignMinStrength;
            bool lost = bb.Time - _lastSignal > c.dockLostSignalTime;
            bool stepDone;
            MotorRequest drive;
            if (_homeTrip)
            {
                drive = TickChild(bb, dt);
                stepDone = !ChildRunning;
                // The map can be wrong (odometry drift after stalls puts marks in the wrong place).
                // If the detour can't even be planned, trust the beam instead: drive straight
                // along it; the sonar and the cliff veto still protect the robot.
                if (stepDone && Child != null && Child.Status == BehaviourStatus.Failed)
                {
                    StopChild(bb);
                    _homeTrip = false;
                    _homeStart = bb.Odometry.SignedDistance;
                    Reason = "the map path failed: following the beam straight";
                    return MotorRequest.Stop;
                }
            }
            else
            {
                stepDone = bb.Odometry.SignedDistance - _homeStart >= c.dockHomeInStep;
                drive = new MotorRequest(c.dockApproachSpeed, 0f, DriveMode.Careful);
            }
            if (stepDone || strong || (lost && !_homeTrip) || ir.CentreBand)
            {
                StopChild(bb);
                BeginScan(bb, false);     // re-face the beacon from here
                return MotorRequest.Stop;
            }
            return drive;
        }
    }
}
