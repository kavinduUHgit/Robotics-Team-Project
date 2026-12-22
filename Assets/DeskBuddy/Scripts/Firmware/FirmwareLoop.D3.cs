using DeskBuddy.Core;
using DeskBuddy.Hardware;
using UnityEngine;

namespace DeskBuddy.Firmware
{
    /// <summary>
    /// Firmware part: the D3 devices feeding SafetyVeto v2. All optional (null on D2, where nothing here runs).
    /// - ToF 8×8: the centre 4×2 zones against the flat-desk model → obstacle range (joins the forward veto);
    ///   the bottom row → drop-off ahead (slow + cliff check).
    /// - IR proximity ×2: "something right in front".
    /// - IMU: picked-up event and tilt.
    /// - Thermal: SoC temperature. Battery: terminal voltage for the low-battery warning.
    /// - Brain heartbeat: the PBP bridge calls <see cref="BrainHeartbeat"/>; when the brain owns an action and
    ///   the heartbeat stops, the veto ramps the robot to a stop and the bridge drops to Offline mode.
    /// </summary>
    public partial class FirmwareLoop
    {
        [Header("D3 devices")]
        public Tof8x8 tof8x8;
        public IrProximity irLeft;
        public IrProximity irRight;
        public ImuIcm42688 imu;
        public ThermalDevice thermal;

        float _lastHeartbeat = float.NegativeInfinity;
        float _imuHeading, _gyroBiasY, _stillTime;
        float _tofObstacle = float.PositiveInfinity;
        bool _tofDropOff;
        int _lastTof8Sequence = -1;

        /// <summary>The safety decision of the last tick (servo hold/relax, flags, cliff check).</summary>
        public SafetyOutput LastSafety { get; private set; }

        /// <summary>The brain owns the current motion action (set by the PBP bridge / action server).</summary>
        public bool BrainOwnsMotion { get; set; }

        /// <summary>Seconds since the brain's last heartbeat.</summary>
        public float BrainHeartbeatAge => SimClock.Now - _lastHeartbeat;

        /// <summary>The brain is alive (called by the bridge for every heartbeat/message).</summary>
        public void BrainHeartbeat() => _lastHeartbeat = SimClock.Now;

        /// <summary>
        /// Pi + Hailo + peripherals at the battery (A). D3: the compute state's battery-side power (spec 4.5, already
        /// through the 5 V buck) at the pack's terminal voltage, so an LLM chat drains it twice as fast as idling;
        /// without the Pi model (D2): the fixed idle current.
        /// </summary>
        float BaseLoadCurrent(BatteryConfig b)
        {
            if (thermal == null) return b.idleCurrent;
            return thermal.ComputeW / Mathf.Max(b.vCutoff, Battery.TerminalVoltage);
        }

        /// <summary>Nearest obstacle the ToF sees in the robot's path (m), or +∞.</summary>
        public float TofObstacleRange => _tofObstacle;

        /// <summary>The ToF bottom row sees a drop-off ahead.</summary>
        public bool TofDropOff => _tofDropOff;

        void UpdateTof8x8()
        {
            var frame = tof8x8 != null ? tof8x8.Latest : null;
            var floor = tof8x8 != null ? tof8x8.Floor : null;
            if (frame == null || floor == null || frame.Sequence == _lastTof8Sequence) return;
            _lastTof8Sequence = frame.Sequence;
            var t = tof8x8.hardware != null ? tof8x8.hardware.tof : null;
            if (t == null) return;
            int n = floor.Zones;
            // Centre 4×2 (8×8) or 2×2 (4×4) zones, rows just below the horizon: what the robot would hit.
            int c0 = n / 4, c1 = n - n / 4, r0 = n / 2 - 1, r1 = n / 2 + 1;
            float best = float.PositiveInfinity;
            for (int r = r0; r < r1; r++)
            for (int c = c0; c < c1; c++)
            {
                int z = floor.Index(r, c);
                if (floor.IsObstacle(z, frame.RangeMm[z] * 0.001f, frame.Status[z], t.obstacleDeltaMm * 0.001f))
                    best = Mathf.Min(best, frame.RangeMm[z] * 0.001f);
            }
            _tofObstacle = best;
            bool drop = false;
            for (int c = c0; c < c1 && !drop; c++)
            {
                int z = floor.Index(n - 1, c);
                drop = floor.IsDropOff(z, frame.RangeMm[z] * 0.001f, frame.Status[z], t.dropoffDeltaMm * 0.001f);
            }
            _tofDropOff = drop;
        }

        /// <summary>ToF mount distance ahead of the robot origin (m): fixed by the CAD, read once.</summary>
        float Tof8Forward => tof8x8 != null ? transform.InverseTransformPoint(tof8x8.transform.position).z : 0f;

        /// <summary>ICM-42688 yaw rate integrated (rad, + = right), or NaN without the IMU.</summary>
        public float ImuHeading => imu != null ? _imuHeading : float.NaN;

        /// <summary>Integrate the IMU's yaw rate (body Y: + = turning right in Unity's left-handed frame).</summary>
        void UpdateImuHeading(float dt)
        {
            if (imu == null) return;
            float rate = imu.Latest.GyroDps.y;
            // Zero-velocity update: motors off and encoders at rest → the body isn't turning, so the reading is bias
            // (mostly temperature drift). The firmware's own signals only.
            if (imu.hardware == null) { _imuHeading = Pose2D.WrapAngle(_imuHeading + rate * Mathf.Deg2Rad * dt); return; }
            var hw = imu.hardware.imu;
            bool still = _driver.PwmLeft == 0f && _driver.PwmRight == 0f &&
                         Mathf.Abs(_encLeft.Speed) < StillSpeed && Mathf.Abs(_encRight.Speed) < StillSpeed;
            _stillTime = still ? _stillTime + dt : 0f;
            if (_stillTime > hw.gyroBiasStillS && hw.gyroBiasTauS > 0f && Mathf.Abs(rate) < hw.gyroBiasMaxDps)
                _gyroBiasY += (rate - _gyroBiasY) * Mathf.Clamp01(dt / hw.gyroBiasTauS);
            _imuHeading = Pose2D.WrapAngle(_imuHeading + (rate - _gyroBiasY) * Mathf.Deg2Rad * dt);
        }

        const float StillSpeed = 1e-4f;   // m/s: encoder speed counted as stopped (one count per tick is ~0.4 mm/s)

        /// <summary>Current gyro yaw-rate bias estimate (deg/s), from the zero-velocity updates.</summary>
        public float GyroBiasY => _gyroBiasY;

        /// <summary>Add the D3 readings to this tick's safety inputs.</summary>
        void FillD3Inputs(ref SafetyInputs s)
        {
            UpdateTof8x8();
            if (!float.IsPositiveInfinity(_tofObstacle) && (!s.SonarEcho || _tofObstacle < s.SonarDistance))
            {
                s.SonarDistance = _tofObstacle;
                s.SonarEcho = true;
            }
            s.DropOffAhead = _tofDropOff;
            // Two raw samples in a row: a single-sample glitch used to stop every reverse (and send docking into recovery).
            s.CliffBackRaw = cliffBack != null && cliffBack.RawCliffTwice || cliffBackRight != null && cliffBackRight.RawCliffTwice;
            s.ProximityNear = irLeft != null && irLeft.Near || irRight != null && irRight.Near;
            if (imu != null)
            {
                s.PickedUp = imu.PickedUp;
                s.TiltDeg = imu.Events != null ? imu.Events.TiltDeg : 0f;
            }
            s.SocTempC = thermal != null && thermal.Model != null ? thermal.Model.TempC : 0f;
            s.BatteryVolts = _voltage.Value;
            s.BrainOwnsMotion = BrainOwnsMotion;
            s.BrainHeartbeatAge = BrainHeartbeatAge;
        }
    }
}
