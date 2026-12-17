using System.Collections.Generic;
using DeskBuddy.Brain;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Behaviours
{
    /// <summary>
    /// Dock homing, part 3: SEARCH (rotate and find the beam's bearing) and FACEBEACON (turn to
    /// it, listen, and decide: approach, align, home in or scan again).
    /// </summary>
    public partial class DockBehaviour
    {
        bool _scanPreTurn, _scanFull;
        float _scanStartTurn, _scanWidth, _peakStrength, _scanBegan;
        int _belowPeak;
        // (odometry turn, IR strength) samples of this scan; strength 0 = no code heard
        readonly List<Vector2> _scanSamples = new List<Vector2>();

        void BeginScan(BlackBoard bb, bool full)
        {
            if (NoIr(bb)) { BeginBlindOrSeek(bb); return; }   // nothing to scan for (D3: AprilTag in Phase 4)
            var c = bb.Config.behaviour;
            _peakStrength = 0f;
            _belowPeak = 0;
            _scanSamples.Clear();
            _scanFull = full;
            // Right in front of the dock a wide sweep swings the robot's corners into the ramp and rails.
            float half = NearDock(bb) ? c.dockSweepHalfAngleNear : c.dockSweepHalfAngle;
            _scanWidth = (full ? 360f : 2f * half) * Mathf.Deg2Rad;
            _scanPreTurn = !full;
            if (_scanPreTurn) StartChild(SpinBehaviour.By(-half, "SweepStart", DriveMode.Careful), bb);
            _scanStartTurn = bb.Odometry.TotalTurn;
            _scanBegan = bb.Time;
            SetState(DockState.Search, bb, full ? "full 360° scan" : "local sweep");
        }

        MotorRequest TickSearch(BlackBoard bb, float dt, IrReading ir)
        {
            var c = bb.Config.behaviour;
            if (_scanPreTurn)
            {
                var r = TickChild(bb, dt);
                if (ChildRunning) return r;
                _scanPreTurn = false;
                _scanStartTurn = bb.Odometry.TotalTurn;
            }
            bool seen = ir.SeesLeft || ir.SeesRight;
            // A full scan that starts already facing the beam never sees the beam's rising edge, so
            // the bearing would be one-sided: sweep across the current heading instead.
            if (_scanFull && seen && _scanSamples.Count == 0)
            {
                BeginScan(bb, false);
                return MotorRequest.Stop;
            }
            float strength = seen ? ir.Strength : 0f;
            _scanSamples.Add(new Vector2(bb.Odometry.TotalTurn, strength));
            if (strength > _peakStrength) _peakStrength = strength;

            // Past the peak once the beam has dropped clearly, twice in a row (one reading can miss a code).
            _belowPeak = _peakStrength > 0f && strength < _peakStrength * c.dockPeakDropFraction ? _belowPeak + 1 : 0;
            float turned = bb.Odometry.TotalTurn - _scanStartTurn;
            if (_belowPeak >= 2 || turned >= _scanWidth)
            {
                if (ShouldPlanTrip(bb))
                    BeginSeek(bb, $"pose known to ±{bb.PoseSigma * 1000f:F0} mm" +
                                  (bb.LastFixTime >= _scanBegan ? " (dock marker seen)" : "") + ": planning a route to the approach point");
                else if (_peakStrength > 0f)
                {
                    StartChild(SpinBehaviour.By((BeamBearingTurn(c.dockPeakDropFraction) - bb.Odometry.TotalTurn) * Mathf.Rad2Deg,
                        "FaceBeacon", DriveMode.Careful), bb);
                    _listening = false;
                    SetState(DockState.FaceBeacon, bb, $"beam found (strength {_peakStrength:F2})");
                }
                else NoBeamFound(bb);
                return MotorRequest.Stop;
            }
            return new MotorRequest(0f, c.dockSearchSpeed, DriveMode.Careful);
        }

        /// <summary>
        /// The beam's bearing (as an odometry turn): the midpoint between where the strength first rose
        /// above, and last stayed above, a fraction of the peak. The receiver's cos response is flat at the
        /// top, so "the single strongest reading" can be 20° off with noise; the midpoint is not.
        /// </summary>
        float BeamBearingTurn(float fraction)
        {
            float threshold = _peakStrength * fraction;
            int first = -1, last = -1;
            for (int i = 0; i < _scanSamples.Count; i++)
            {
                if (_scanSamples[i].y < threshold) continue;
                if (first < 0) first = i;
                last = i;
            }
            return 0.5f * (_scanSamples[first].x + _scanSamples[last].x);
        }

        MotorRequest TickFace(BlackBoard bb, float dt, IrReading ir)
        {
            if (!_listening)
            {
                var r = TickChild(bb, dt);
                if (ChildRunning) return r;
                _listening = true;
                _listenTicks = _heardLeft = _heardRight = 0;
                _stateStart = bb.Time;
                return MotorRequest.Stop;
            }
            // Listen for a moment: single readings can miss a code.
            _listenTicks++;
            if (ir.SeesLeft) _heardLeft++;
            if (ir.SeesRight) _heardRight++;
            if (bb.Time - _stateStart < bb.Config.behaviour.settleTime) return MotorRequest.Stop;

            bool left = _heardLeft * 2 > _listenTicks, right = _heardRight * 2 > _listenTicks;
            var c = bb.Config.behaviour;
            bool far = _peakStrength < c.dockAlignMinStrength;
            if (left && right) SetState(DockState.Approach, bb, "in the centre band");
            else if ((left || right) && _peakStrength >= c.dockNearStrength)
            {
                // Off the axis but already close: there is no room to turn out and cross the band here
                // (the corners hit the ramp), so back away along the beam first. Not counted as a retry.
                StartChild(new MoveExactBehaviour(-bb.Config.behaviour.dockBackoff, DriveMode.Careful, "DockBackoff"), bb);
                SetState(DockState.Backoff, bb, "off the axis and too close to align: backing off");
            }
            else if ((left || right) && far) BeginHomeIn(bb);   // far away: get closer on the beam first
            else if (left) BeginAlign(bb, +1);      // only LEFT: we are left of the axis, move right
            else if (right) BeginAlign(bb, -1);     // only RIGHT: move left
            else BeginScan(bb, true);
            _nearSince = -1f;
            return MotorRequest.Stop;
        }
    }
}
