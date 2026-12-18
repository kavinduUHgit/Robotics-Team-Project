using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Firmware
{
    /// <summary>
    /// SafetyVeto rule 3, the cliffs. Front edge: brake, back off <c>reverseOnCliff</c> if the rear sees desk, then
    /// refuse forward until the robot has turned <c>forwardUnlockTurnDeg</c>. Rear edge (D3, when
    /// <c>forwardOnRearCliff</c> &gt; 0): brake, roll forward that far if the fronts see desk, then refuse reversing
    /// until turned away. D2 (one back sensor, forwardOnRearCliff 0): a back edge only blocks reversing.
    /// While reversing, the rear sensors may trigger on two raw samples in a row (<c>rearCliffRawWhileReversing</c>):
    /// D3's rear sensors sit only ~1 cm behind the rear track contact, so the debounce delay alone could drop it.
    /// </summary>
    public partial class SafetyVeto
    {
        bool _frontEpisode, _rearEpisode;
        bool _reversing, _forwarding;
        float _forcedStartDistance, _forcedStartTime;
        bool _forwardLocked, _reverseLocked;
        float _forwardLockHeading, _reverseLockHeading;

        /// <summary>Forward motion is locked after a front cliff.</summary>
        public bool ForwardLocked => _forwardLocked;

        /// <summary>Reverse motion is locked after a rear cliff (D3).</summary>
        public bool ReverseLocked => _reverseLocked;

        /// <summary>Count of cliff episodes stopped (a "fall prevented").</summary>
        public int CliffStops { get; private set; }

        bool RearEpisodes => _safety.forwardOnRearCliff > 0f;

        /// <summary>Returns true when the output is final for this tick.</summary>
        bool EvaluateCliffs(in SafetyInputs s, float time, ref SafetyOutput o)
        {
            bool front = s.CliffLeft || s.CliffRight;
            bool rear = s.CliffBack;

            // Front edge.
            if (front)
            {
                o.Flags |= SafetyFlags.CliffFront;
                if (!_frontEpisode)
                {
                    _frontEpisode = true;
                    _forwarding = false;
                    CliffStops++;
                    _forwardLocked = true;
                    _forwardLockHeading = s.EncoderHeading;
                    string side = s.CliffLeft && s.CliffRight ? "both" : s.CliffLeft ? "left" : "right";
                    Report("CLIFF_FRONT", $"Edge detected ({side} sensor): emergency stop", time, true);
                    if (!rear) StartForced(ref _reversing, s, time);
                    o = StopNow(o, null, null, time);
                    return true;
                }
            }
            else _frontEpisode = false;

            // Rear edge (D3).
            if (rear && RearEpisodes)
            {
                o.Flags |= SafetyFlags.CliffBack;
                if (!_rearEpisode)
                {
                    _rearEpisode = true;
                    _reversing = false;
                    CliffStops++;
                    _reverseLocked = true;
                    _reverseLockHeading = s.EncoderHeading;
                    Report("CLIFF_BACK", "Edge behind: emergency stop", time, true);
                    if (!front) StartForced(ref _forwarding, s, time);
                    o = StopNow(o, null, null, time);
                    return true;
                }
            }
            else if (!rear) _rearEpisode = false;

            // Forced moves away from an edge (ignore the brain until done).
            float moved = s.EncoderDistance - _forcedStartDistance;
            if (_reversing)
            {
                bool done = -moved >= _safety.reverseOnCliff || rear || time - _forcedStartTime > _safety.reverseTimeout;
                if (!done)
                {
                    o.Flags |= SafetyFlags.Reversing;
                    o.Applied = new MotorRequest(-_safety.reverseSpeed, 0f, DriveMode.Careful);
                    return true;
                }
                _reversing = false;
                Report("CLIFF_REVERSED", $"Backed off {-moved * 1000f:F0} mm from the edge", time, true);
            }
            if (_forwarding)
            {
                bool done = moved >= _safety.forwardOnRearCliff || front || time - _forcedStartTime > _safety.reverseTimeout;
                if (!done)
                {
                    o.Flags |= SafetyFlags.ForcedForward;
                    o.Applied = new MotorRequest(_safety.reverseSpeed, 0f, DriveMode.Careful);
                    return true;
                }
                _forwarding = false;
                Report("CLIFF_FORWARDED", $"Moved {moved * 1000f:F0} mm away from the edge behind", time, true);
            }

            // A rear edge always blocks reversing; while reversing, even one raw sample stops it.
            bool rawRear = _safety.rearCliffRawWhileReversing && s.CliffBackRaw && o.Applied.Linear < 0f;
            if ((rear || rawRear) && o.Applied.Linear < 0f)
            {
                o.Flags |= SafetyFlags.CliffBack;
                o.Applied.Linear = 0f;
                if (rawRear) o.Brake = true;
                Report("CLIFF_BACK", "Edge behind: reversing blocked", time);
            }
            else if (rear) o.Flags |= SafetyFlags.CliffBack;

            // Locks: no driving back toward an edge until the robot has turned away from it.
            Lock(ref _forwardLocked, _forwardLockHeading, front, s, time, ref o, true);
            Lock(ref _reverseLocked, _reverseLockHeading, rear, s, time, ref o, false);
            return false;
        }

        void StartForced(ref bool flag, in SafetyInputs s, float time)
        {
            flag = true;
            _forcedStartDistance = s.EncoderDistance;
            _forcedStartTime = time;
        }

        void Lock(ref bool locked, float heading, bool hazardNow, in SafetyInputs s, float time, ref SafetyOutput o, bool forward)
        {
            if (!locked) return;
            float turned = Mathf.Abs(Mathf.DeltaAngle(heading * Mathf.Rad2Deg, s.EncoderHeading * Mathf.Rad2Deg));
            if (turned >= _safety.forwardUnlockTurnDeg && !hazardNow)
            {
                locked = false;
                Report(forward ? "FORWARD_UNLOCKED" : "REVERSE_UNLOCKED", $"Turned {turned:F0}° away from the edge", time, true);
                return;
            }
            bool towardHazard = forward ? o.Applied.Linear > 0f : o.Applied.Linear < 0f;
            if (!towardHazard) return;
            o.Applied.Linear = 0f;
            o.Flags |= forward ? SafetyFlags.ForwardLocked : SafetyFlags.ReverseLocked;
            Report(forward ? "FORWARD_LOCKED" : "REVERSE_LOCKED",
                $"{(forward ? "Forward" : "Reverse")} refused near the edge: turn away first ({turned:F0}° of {_safety.forwardUnlockTurnDeg:F0}°)", time);
        }

        void ResetCliffs()
        {
            _frontEpisode = _rearEpisode = _reversing = _forwarding = _forwardLocked = _reverseLocked = false;
        }
    }
}
