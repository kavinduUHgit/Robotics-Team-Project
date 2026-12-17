using System.Collections.Generic;
using DeskBuddy.Core;
using DeskBuddy.Sensors;
using UnityEngine;

namespace DeskBuddy.Firmware
{
    /// <summary>
    /// Turns raw ToF zone ranges into what matters on a desk, the way the robot's firmware would:
    /// each zone's ray is known from the mounting (height, tilt, field of view), so where it should
    /// meet the desk plane is known too.
    /// - Shorter than the desk, with the hit point above it by more than a threshold: a low object.
    /// - Much longer than the desk, or nothing, for a nearby desk point: the desk ends (a drop-off).
    /// - About the desk distance: clear desk.
    /// Noise rejection, because a 4 mm mouse pad and an 8 mm notebook are only a few mm apart:
    /// each zone is averaged over the last few frames, a zone only counts if a neighbouring zone
    /// says the same, and the height threshold grows with range to allow for a small tilt error.
    /// Tilt: the desk is only where a zone expects it if the body sits as it does at rest. The
    /// IMU's accelerometer says which way is up, so each frame is judged against the real tilt;
    /// with a wheel up on something (several degrees) the frame is not judged at all. Without that,
    /// a nose-up body sees the desk "too far" and the robot maps desk edges in the middle of the
    /// desk, which then wall it in.
    /// </summary>
    public class TofInterpreter
    {
        readonly SensorConfig _s;
        readonly RobotConfig _r;
        readonly int _n;
        readonly Vector3[] _dirs;       // zone rays in the robot body frame (x right, y up, z ahead)
        readonly float[] _down;         // per zone, this frame: how steeply the ray points at the desk (−up·ray)
        readonly float[][] _history;    // per zone, the last few ranges (0 = no return)
        readonly int[] _class;          // per zone, this frame: 0 none, 1 low, 2 drop, 3 clear
        readonly float[] _mean;
        int _frames;
        readonly List<Vector3> _low = new List<Vector3>();
        readonly List<Vector2> _drop = new List<Vector2>(), _clear = new List<Vector2>();

        const int None = 0, Low = 1, Drop = 2, Clear = 3;

        /// <summary>Create for the configured mounting.</summary>
        public TofInterpreter(SensorConfig s, RobotConfig r)
        {
            _s = s;
            _r = r;
            _n = s.tofZones;
            _dirs = new Vector3[_n * _n];
            // The mount tilt, in the body frame; the body's own tilt comes in with each frame.
            var tilt = Quaternion.Euler(s.tofTiltDown, 0f, 0f);   // +x rotation pitches the view down
            // At rest the body sits nose-up on its skids, so "up" leans towards the body's front.
            float rest = r.restPitchUpDeg * Mathf.Deg2Rad;
            RestUp = new Vector3(0f, Mathf.Cos(rest), Mathf.Sin(rest));
            for (int row = 0; row < _n; row++)
            for (int col = 0; col < _n; col++)
                _dirs[row * _n + col] = tilt * TofVL53L5CX.ZoneDirection(row, col, _n, s.tofFov);
            _history = new float[_n * _n][];
            for (int i = 0; i < _history.Length; i++) _history[i] = new float[Mathf.Max(1, s.tofConfirmFrames)];
            _class = new int[_n * _n];
            _mean = new float[_n * _n];
            _down = new float[_n * _n];
        }

        /// <summary>"Up" in the body frame when the robot stands level on the desk (nose-up on its skids).</summary>
        public Vector3 RestUp { get; }

        /// <summary>Interpret a frame assuming the body sits as it does at rest (no IMU).</summary>
        public void Process(TofFrame f) => Process(f, RestUp);

        /// <summary>
        /// Fill the frame's low objects, drop-offs and clear desk points. <paramref name="up"/> is
        /// "up" in the body frame (unit vector) from the IMU's accelerometer.
        /// </summary>
        public void Process(TofFrame f, Vector3 up)
        {
            if (Vector3.Angle(up, RestUp) > _s.tofMaxTiltDeg)
            {
                // Riding over something: the zones don't look where they should. Start the
                // averaging afresh once the body is back down, so tipped frames don't linger.
                Reset();
                f.LowObjects = System.Array.Empty<Vector3>();
                f.DropOffs = System.Array.Empty<Vector2>();
                f.ClearDesk = System.Array.Empty<Vector2>();
                return;
            }
            int k = _history[0].Length, slot = _frames % k;
            _frames++;
            float h = _r.tofHeight, slope = Mathf.Tan(_s.tofPitchToleranceDeg * Mathf.Deg2Rad);
            for (int i = 0; i < _dirs.Length; i++)
            {
                _history[i][slot] = i < f.Ranges.Length ? f.Ranges[i] : 0f;
                _class[i] = None;
                if (_frames < k) continue;   // not enough frames yet to judge
                float down = _down[i] = -Vector3.Dot(_dirs[i], up);
                float deskRange = down > 1e-3f ? h / down : float.PositiveInfinity;
                bool nearDesk = deskRange <= _s.tofDeskMaxRange;

                int returns = 0;
                float sum = 0f;
                foreach (var r in _history[i]) if (r > 0f) { returns++; sum += r; }
                if (returns == 0) { if (nearDesk) _class[i] = Drop; continue; }
                if (returns < k) continue;   // flickering: no verdict
                float mean = _mean[i] = sum / k;
                float height = h - down * mean;
                if (height > _s.tofLowObjectHeight + mean * slope) _class[i] = Low;
                else if (nearDesk && mean > deskRange * _s.tofDropOffFactor) _class[i] = Drop;
                else if (nearDesk) _class[i] = Clear;
            }

            _low.Clear(); _drop.Clear(); _clear.Clear();
            for (int i = 0; i < _dirs.Length; i++)
            {
                var d = _dirs[i];
                if (_class[i] == Clear)
                    _clear.Add(new Vector2(d.x * _mean[i], _r.tofForward + d.z * _mean[i]));
                else if (_class[i] != None && HasNeighbour(i, _class[i]))
                {
                    if (_class[i] == Low)
                        _low.Add(new Vector3(d.x * _mean[i], _r.tofForward + d.z * _mean[i], h - _down[i] * _mean[i]));
                    else
                    {
                        float deskRange = h / _down[i];
                        _drop.Add(new Vector2(d.x * deskRange, _r.tofForward + d.z * deskRange));
                    }
                }
            }
            f.LowObjects = _low.ToArray();
            f.DropOffs = _drop.ToArray();
            f.ClearDesk = _clear.ToArray();
        }

        bool HasNeighbour(int i, int cls)
        {
            int row = i / _n, col = i % _n;
            return (row > 0 && _class[i - _n] == cls) || (row < _n - 1 && _class[i + _n] == cls) ||
                   (col > 0 && _class[i - 1] == cls) || (col < _n - 1 && _class[i + 1] == cls);
        }

        /// <summary>Forget the averaging history (after a teleport).</summary>
        public void Reset()
        {
            foreach (var h in _history) System.Array.Clear(h, 0, h.Length);
            _frames = 0;
        }
    }
}
