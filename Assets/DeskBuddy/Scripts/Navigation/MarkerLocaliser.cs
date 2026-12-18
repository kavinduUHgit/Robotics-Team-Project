using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Navigation
{
    /// <summary>
    /// Re-localises odometry from sightings of the dock's ArUco marker: the "indoor GPS". The brain
    /// knows where the dock is (it starts on it), so a sighting (range, bearing, marker yaw) says
    /// where the camera must be. That is blended with odometry by their uncertainties, one scalar
    /// Kalman step for heading and one for position:
    /// - odometry's uncertainty grows with distance driven and with every stall (wheels slip);
    /// - a sighting's uncertainty grows with range (the marker gets smaller in the image), and its
    ///   heading comes from the marker's tilt, the noisiest part of a small-marker pose solve.
    /// So a close, square-on sighting after a long bumpy drive corrects a lot; a far one nudges.
    /// Pure maths (no Unity objects): EditMode-tested.
    /// </summary>
    public class MarkerLocaliser
    {
        readonly NavConfig _nav;
        readonly float _cameraForward;
        float _posSigma, _headSigma;   // odometry's current 1σ: metres, radians

        /// <summary>Odometry's current position uncertainty (m, 1σ).</summary>
        public float PositionSigma => _posSigma;
        /// <summary>Odometry's current heading uncertainty (deg, 1σ).</summary>
        public float HeadingSigmaDeg => _headSigma * Mathf.Rad2Deg;

        /// <summary>Create for a robot whose camera is <paramref name="cameraForward"/> ahead of its centre.</summary>
        public MarkerLocaliser(NavConfig nav, float cameraForward)
        {
            _nav = nav;
            _cameraForward = cameraForward;
            PoseKnown();
        }

        /// <summary>The pose is known to a few millimetres: on the dock (charge contacts closed), or placed by a test.</summary>
        public void PoseKnown()
        {
            _posSigma = 0.003f;
            _headSigma = 1f * Mathf.Deg2Rad;
        }

        /// <summary>Set the current uncertainty directly (tests: a robot that has been driving about).</summary>
        public void SetUncertainty(float positionSigma, float headingSigmaDeg)
        {
            _posSigma = positionSigma;
            _headSigma = headingSigmaDeg * Mathf.Deg2Rad;
        }

        /// <summary>True if heading comes from a gyro (it then drifts with time, not with wheel slip).</summary>
        public bool HasGyro { get; set; }

        /// <summary>The robot drove this far (m): odometry drifts in proportion.</summary>
        public void Moved(float metres)
        {
            _posSigma += _nav.odometryDriftPerMetre.x * Mathf.Abs(metres);
            if (!HasGyro) _headSigma += _nav.odometryDriftPerMetre.y * Mathf.Deg2Rad * Mathf.Abs(metres);
        }

        /// <summary>Time passed (s): a gyro's heading creeps with its residual bias.</summary>
        public void Elapsed(float seconds)
        {
            if (HasGyro) _headSigma += _nav.gyroDriftPerMinuteDeg / 60f * Mathf.Deg2Rad * Mathf.Max(0f, seconds);
        }

        /// <summary>A stall: the wheels slipped while pushing, so odometry is less certain.</summary>
        public void Stalled()
        {
            _posSigma += _nav.odometryDriftPerStall.x;
            if (!HasGyro) _headSigma += _nav.odometryDriftPerStall.y * Mathf.Deg2Rad;
        }

        /// <summary>True if <paramref name="id"/> is one of the dock's markers.</summary>
        public bool Knows(int id) => _nav.dockMarkers != null && id >= 0 && id < _nav.dockMarkers.Length;

        /// <summary>A marker's centre and the heading its face points along, in the map frame.</summary>
        public void MarkerPose(Pose2D dock, int id, out Vector2 position, out float facing)
        {
            var m = _nav.dockMarkers[id];
            var right = new Vector2(Mathf.Cos(dock.Heading), -Mathf.Sin(dock.Heading));
            position = dock.Position + dock.Forward * m.x + right * m.y;
            facing = dock.Heading + m.z * Mathf.Deg2Rad;
        }

        /// <summary>The robot pose this sighting alone implies, given a camera heading.</summary>
        public Pose2D PoseFrom(MarkerSighting s, Pose2D dock, float cameraHeading)
        {
            MarkerPose(dock, s.Id, out var marker, out _);
            float sight = cameraHeading + s.Bearing;
            var camera = marker - new Vector2(Mathf.Sin(sight), Mathf.Cos(sight)) * s.Range;
            var fwd = new Vector2(Mathf.Sin(cameraHeading), Mathf.Cos(cameraHeading));
            var centre = camera - fwd * _cameraForward;
            return new Pose2D(centre.x, centre.y, Pose2D.WrapAngle(cameraHeading));
        }

        /// <summary>The camera heading this sighting alone implies (from the marker's tilt).</summary>
        public float HeadingFrom(MarkerSighting s, Pose2D dock)
        {
            MarkerPose(dock, s.Id, out _, out float facing);
            // RelativeYaw = facing − sightLine − π  →  sightLine = facing − π − RelativeYaw.
            float sight = facing - Mathf.PI - s.RelativeYaw;
            return Pose2D.WrapAngle(sight - s.Bearing);
        }

        /// <summary>
        /// Blend one sighting into the odometry pose. Returns the corrected pose; the uncertainties
        /// shrink accordingly.
        /// </summary>
        public Pose2D Fuse(Pose2D odometry, MarkerSighting s, Pose2D dock)
        {
            float bearingSigma = _nav.markerBearingSigmaDeg * Mathf.Deg2Rad;
            float yawSigma = (_nav.markerYawSigmaDeg.x + _nav.markerYawSigmaDeg.y * s.Range) * Mathf.Deg2Rad;
            // A small tag's facing is poorly known at range (perspective across few pixels): don't let it swing the heading.
            float yawPerspective = _nav.markerYawSigmaPerM2 * s.Range * s.Range;
            yawSigma = Mathf.Sqrt(yawSigma * yawSigma + yawPerspective * yawPerspective);
            float rangeSigma = _nav.markerRangeSigma.x + _nav.markerRangeSigma.y * s.Range;

            // Heading: odometry vs the marker's tilt.
            float measVar = yawSigma * yawSigma + bearingSigma * bearingSigma;
            float odoVar = _headSigma * _headSigma;
            float kh = odoVar / (odoVar + measVar);
            float heading = Pose2D.WrapAngle(odometry.Heading + kh * Pose2D.WrapAngle(HeadingFrom(s, dock) - odometry.Heading));
            float headVar = (1f - kh) * odoVar;

            // Position: where the sighting puts the robot with that heading, vs odometry. An error in
            // heading swings the position sideways by range × angle.
            var measured = PoseFrom(s, dock, heading);
            float sightVar = headVar + bearingSigma * bearingSigma;
            float posMeasVar = rangeSigma * rangeSigma + s.Range * s.Range * sightVar;
            float posOdoVar = _posSigma * _posSigma;
            float kp = posOdoVar / (posOdoVar + posMeasVar);
            var position = odometry.Position + kp * (measured.Position - odometry.Position);

            _headSigma = Mathf.Sqrt(headVar);
            _posSigma = Mathf.Sqrt((1f - kp) * posOdoVar);
            return new Pose2D(position.x, position.y, heading);
        }
    }
}
