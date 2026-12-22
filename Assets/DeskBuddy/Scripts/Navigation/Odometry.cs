using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Navigation
{
    /// <summary>
    /// Dead reckoning from the wheel encoders: integrates tick differences into a Pose2D.
    /// It drifts (encoder slip noise, real tyre slip), and that drift is shown against ground
    /// truth on the minimap. Docking re-localises it to the known dock pose.
    /// Pure C#, so the maths is unit tested.
    /// </summary>
    public class Odometry
    {
        readonly float _metresPerTick;
        readonly float _track;
        long _lastLeft, _lastRight;
        bool _hasTicks;
        float _lastGyro = float.NaN;

        /// <summary>Create from wheel geometry.</summary>
        public Odometry(float wheelRadius, int encoderCpr, float trackWidth)
        {
            _metresPerTick = 2f * Mathf.PI * wheelRadius / encoderCpr;
            _track = trackWidth;
        }

        /// <summary>Create from the robot config.</summary>
        public Odometry(RobotConfig cfg) : this(cfg.OdometryRadius, cfg.encoderCPR, cfg.effectiveTrackWidth) { }

        /// <summary>
        /// Complementary filter: share of a step's turn taken from the gyro when there is one (1 = gyro only, the D2
        /// behaviour). D3 uses 0.98: the encoders correct the gyro's slow bias drift.
        /// </summary>
        public float GyroWeight { get; set; } = 1f;

        /// <summary>
        /// Slip check (needs a gyro): the encoders turned at least this much in one update (rad) while the gyro saw less than
        /// <see cref="SlipGyroShare"/> of it. The tracks are then slipping in place (a corner caught on a keyboard, the tail
        /// up on a monitor stand), so the step moves nothing. Without it the pose crept away by up to a metre. 0 = off.
        /// </summary>
        public float SlipMinTurn { get; set; }

        /// <summary>See <see cref="SlipMinTurn"/>.</summary>
        public float SlipGyroShare { get; set; } = 0.3f;

        /// <summary>The last update was slip: tracks turning, robot not.</summary>
        public bool Slipping { get; private set; }

        /// <summary>Current pose estimate.</summary>
        public Pose2D Pose { get; private set; }

        /// <summary>Total distance driven (m, always positive).</summary>
        public float TotalDistance { get; private set; }

        /// <summary>Signed distance along the robot's forward axis since start (m).</summary>
        public float SignedDistance { get; private set; }

        /// <summary>Total heading change since start, not wrapped (rad). Spin uses this.</summary>
        public float TotalTurn { get; private set; }

        /// <summary>Distance moved in the last update (m, signed).</summary>
        public float LastStep { get; private set; }

        /// <summary>
        /// Integrate new cumulative encoder counts. With a gyro heading (not NaN) the turn comes
        /// from the gyro: wheel slip against an obstacle fools the encoders (a wheel spins, the robot
        /// doesn't turn) but not the gyro. Distance always comes from the wheels.
        /// </summary>
        public void Update(long ticksLeft, long ticksRight, float gyroHeading = float.NaN)
        {
            if (!_hasTicks)
            {
                _lastLeft = ticksLeft;
                _lastRight = ticksRight;
                _lastGyro = gyroHeading;
                _hasTicks = true;
                return;
            }
            float dl = (ticksLeft - _lastLeft) * _metresPerTick;
            float dr = (ticksRight - _lastRight) * _metresPerTick;
            _lastLeft = ticksLeft;
            _lastRight = ticksRight;
            float? turn = null;
            if (!float.IsNaN(gyroHeading) && !float.IsNaN(_lastGyro)) turn = Pose2D.WrapAngle(gyroHeading - _lastGyro);
            _lastGyro = gyroHeading;
            Integrate(dl, dr, turn);
        }

        /// <summary>
        /// Integrate one step of wheel travel (m). Uses the mid-point heading, which is exact for
        /// a constant-curvature arc to second order. <paramref name="turn"/> (rad) replaces the
        /// encoder turn when a gyro measured it.
        /// </summary>
        public void Integrate(float dl, float dr, float? turn = null)
        {
            float ds = 0.5f * (dl + dr);
            float encoder = (dl - dr) / _track;             // left wheel further = turned right = heading up
            Slipping = SlipMinTurn > 0f && turn.HasValue && Mathf.Abs(encoder) >= SlipMinTurn
                       && Mathf.Abs(turn.Value) < SlipGyroShare * Mathf.Abs(encoder);
            if (Slipping) { ds = 0f; encoder = turn.Value; }
            float dTheta = turn.HasValue ? GyroWeight * turn.Value + (1f - GyroWeight) * encoder : encoder;
            var p = Pose;
            float mid = p.Heading + 0.5f * dTheta;
            Pose = new Pose2D(p.X + ds * Mathf.Sin(mid), p.Z + ds * Mathf.Cos(mid), p.Heading + dTheta);
            TotalDistance += Mathf.Abs(ds);
            SignedDistance += ds;
            TotalTurn += dTheta;
            LastStep = ds;
        }

        /// <summary>Overwrite the pose (re-localisation on the dock, or a test placing the robot).</summary>
        public void SetPose(Pose2D pose) => Pose = pose;
    }
}
