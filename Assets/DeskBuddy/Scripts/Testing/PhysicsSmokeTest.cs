// TEST helper: quick physics sanity check for PerceptBot. Not part of the robot.
// Add it to the PerceptBot root (or enable runOnStart) and press Play. It:
//   1. lets the robot settle and records min/max height and tilt (sinking / bouncing),
//   2. drives straight forward for `driveSeconds` through DiffDriveTest,
//   3. measures body speed vs. wheel surface speed (slip) and that the wheels stay on their axles,
//   4. logs one "[SmokeTest]" summary line (and writes it to TestResults/ if possible).
using System.IO;
using System.Text;
using UnityEngine;

namespace DeskBuddy.Testing
{
    public class PhysicsSmokeTest : MonoBehaviour
    {
        public bool runOnStart = true;
        public float settleSeconds = 1.0f;
        public float driveSeconds = 1.0f;
        public float coastSeconds = 0.5f;
        [Tooltip("Turn command during the drive (-1..1). 0 = straight.")]
        public float turn = 0f;

        DiffDriveTest _drive;
        ArticulationBody _root, _wl, _wr;
        Vector3 _wlLocal, _wrLocal;
        float _t0;
        int _phase = -1;
        float _minY = float.MaxValue, _maxY = float.MinValue, _maxTilt, _settleVy;
        Vector3 _driveStart;
        float _speedSum, _wheelSurfSum; int _speedN;
        float _maxWheelOffset;

        void Start()
        {
            _drive = GetComponent<DiffDriveTest>();
            _root = GetComponent<ArticulationBody>();
            _wl = transform.Find("Wheel_L").GetComponent<ArticulationBody>();
            _wr = transform.Find("Wheel_R").GetComponent<ArticulationBody>();
            _wlLocal = _wl.transform.localPosition;
            _wrLocal = _wr.transform.localPosition;
            if (runOnStart) Begin();
        }

        public void Begin() { _phase = 0; _t0 = Time.time; }

        void FixedUpdate()
        {
            if (_phase < 0) return;
            float t = Time.time - _t0;
            float y = transform.position.y;
            float tilt = Vector3.Angle(transform.up, Vector3.up);
            _maxWheelOffset = Mathf.Max(_maxWheelOffset,
                (_wl.transform.localPosition - _wlLocal).magnitude, (_wr.transform.localPosition - _wrLocal).magnitude);

            switch (_phase)
            {
                case 0: // settle
                    if (t > 0.2f) // ignore the first contact frames
                    {
                        _minY = Mathf.Min(_minY, y); _maxY = Mathf.Max(_maxY, y);
                        _maxTilt = Mathf.Max(_maxTilt, tilt);
                        _settleVy = Mathf.Max(_settleVy, Mathf.Abs(_root.linearVelocity.y));
                    }
                    if (t >= settleSeconds)
                    {
                        _driveStart = transform.position;
                        _drive.DriveFor(1f, turn, driveSeconds);
                        _phase = 1; _t0 = Time.time;
                    }
                    break;
                case 1: // drive
                    if (t > driveSeconds * 0.5f)
                    {   // steady-state part of the run
                        _speedSum += Vector3.Dot(_root.linearVelocity, transform.forward);
                        float wl = _wl.jointVelocity[0], wr = _wr.jointVelocity[0]; // rad/s
                        _wheelSurfSum += 0.5f * (wl + wr) * _drive.wheelRadius;
                        _speedN++;
                    }
                    _maxTilt = Mathf.Max(_maxTilt, tilt);
                    if (t >= driveSeconds) { _phase = 2; _t0 = Time.time; }
                    break;
                case 2: // coast / stop
                    if (t >= coastSeconds) { Report(); _phase = -1; }
                    break;
            }
        }

        void Report()
        {
            float dist = Vector3.Distance(Flat(transform.position), Flat(_driveStart));
            float v = _speedN > 0 ? _speedSum / _speedN : 0f;
            float vw = _speedN > 0 ? _wheelSurfSum / _speedN : 0f;
            float slip = vw > 1e-4f ? 1f - v / vw : 0f;
            float yaw = Vector3.SignedAngle(Vector3.forward, Flat(transform.forward), Vector3.up);
            var sb = new StringBuilder("[SmokeTest] ");
            sb.Append($"settle: y {_minY:F5}..{_maxY:F5} (range {(_maxY - _minY) * 1000f:F2} mm), max |vy| {_settleVy * 1000f:F2} mm/s; ");
            sb.Append($"drive {driveSeconds:F1}s: distance {dist:F3} m, steady speed {v:F3} m/s, wheel surface speed {vw:F3} m/s, slip {slip * 100f:F1}%, ");
            sb.Append($"heading change {yaw:F1} deg, max tilt {_maxTilt:F2} deg, max wheel axle drift {_maxWheelOffset * 1000f:F2} mm, final y {transform.position.y:F5}");
            Debug.Log(sb.ToString());
            try
            {
                var dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "TestResults");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "smoke_test.log"), System.DateTime.Now.ToString("s") + " " + sb + "\n");
            }
            catch { /* logging only */ }
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
