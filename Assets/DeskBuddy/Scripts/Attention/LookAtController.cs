using System;
using DeskBuddy.Core;
using DeskBuddy.Firmware;
using DeskBuddy.Motion;
using UnityEngine;

namespace DeskBuddy.Attention
{
    /// <summary>
    /// Points the gaze at a target given in the body frame (pan + = right, tilt + = up, deg). The eyes jump first;
    /// the neck follows ~80 ms later as a critically damped spring (4 Hz). Small changes (&lt; 2°) are ignored.
    /// A target beyond ±70° asks for a body turn (<see cref="BodyTurnRequested"/>) that brings it within ±30°.
    /// With no target the eyes make tiny idle saccades. Tasks (docking, primitives) can override the neck
    /// directly through <see cref="Override"/>; their pose wins while it is fresh.
    /// </summary>
    public class LookAtController : MonoBehaviour
    {
        [Tooltip("Motion config (look-at section).")] public MotionConfigD3 config;
        [Tooltip("The neck firmware (the only path to the servos).")] public NeckFirmware neck;

        const float OverrideFreshS = 0.3f;

        Vector2 _target, _neckGoal, _pos, _vel, _eyes, _saccade, _targetVel;
        bool _hasTarget;
        float _targetChangedAt, _targetUpdatedAt, _overrideAt = float.NegativeInfinity, _nextSaccade;
        Vector2 _override;
        bool _bodyTurnAsked;
        System.Random _rng;

        /// <summary>Additive neck offset (deg) layered on top of whatever the neck is doing (expression clips).</summary>
        public Vector2 Additive { get; set; }

        /// <summary>Raised when the target is too far round for the neck: degrees the body should turn (+ = right).</summary>
        public event Action<float> BodyTurnRequested;

        /// <summary>Eye gaze offset on the face (deg, x = right, y = up), for the face engine.</summary>
        public Vector2 EyeOffset => _eyes + _saccade;

        /// <summary>Name of the current target ("" = none).</summary>
        public string TargetName { get; private set; } = "";

        /// <summary>Current target (body frame, deg).</summary>
        public Vector2 Target => _target;

        /// <summary>True while a task overrides the neck.</summary>
        public bool Overridden => _held || Time.time - _overrideAt < OverrideFreshS;

        bool _held;

        /// <summary>
        /// A behaviour holds the neck at a pose until it asks for (0, 0), which releases it back to attention
        /// (this is what <c>BlackBoard.LookRequest</c> maps to: docking tilts down, primitives animate).
        /// </summary>
        public void TaskHold(float panDeg, float tiltDeg)
        {
            _held = Mathf.Abs(panDeg) > 0.01f || Mathf.Abs(tiltDeg) > 0.01f;
            Override(panDeg, tiltDeg);
        }

        MotionConfigD3.LookAtSection C => (config != null ? config : (config = ScriptableObject.CreateInstance<MotionConfigD3>())).lookAt;

        void Awake() => _rng = SimRandom.CreateStream("lookat");

        /// <summary>Look at a body-frame direction.</summary>
        public void SetTarget(string name, float panDeg, float tiltDeg)
        {
            var c = C;
            var t = new Vector2(panDeg, tiltDeg);
            bool same = _hasTarget && name == TargetName;
            if (same && t == _target) return;   // the same detection again (attention repeats it every frame)
            // Hysteresis keeps a still target from jittering; a moving one needs every new detection, or near a turnaround
            // (small steps) the updates stop and the lead keeps extrapolating the old direction.
            bool moving = _targetVel.magnitude * c.trackLeadS > c.hysteresisDeg;
            if (same && !moving && (t - _target).magnitude < c.hysteresisDeg) return;
            bool tracking = _hasTarget && name == TargetName && (t - _target).magnitude < c.trackJumpDeg;
            float now = Time.time;
            if (tracking)
            {
                // The same target moved a little: estimate its angular velocity (from the robot's own detections) so the
                // neck can aim where it is now, not where the camera saw it; and no new eye lead (that's for new targets).
                float dt = now - _targetUpdatedAt;
                if (dt > 1e-3f)
                {
                    var v = Vector2.ClampMagnitude((t - _target) / dt, c.trackMaxDps);
                    // Moving against the estimate = it turned round: take the new direction now, or the lead overshoots.
                    _targetVel = Vector2.Dot(v, _targetVel) < 0f ? v : Vector2.Lerp(_targetVel, v, c.trackVelocityGain);
                }
            }
            else
            {
                _bodyTurnAsked = false;
                _targetVel = Vector2.zero;
                _targetChangedAt = now;
            }
            _target = t;
            _targetUpdatedAt = now;
            _hasTarget = true;
            TargetName = name;
        }

        /// <summary>Stop looking at anything in particular (gaze drifts back to centre).</summary>
        public void ClearTarget()
        {
            _hasTarget = false;
            TargetName = "";
            _target = Vector2.zero;
            _targetVel = Vector2.zero;
            _targetChangedAt = Time.time;
        }

        /// <summary>A task drives the neck directly (pan, tilt deg) for the next ~0.3 s.</summary>
        public void Override(float panDeg, float tiltDeg)
        {
            _override = new Vector2(panDeg, tiltDeg);
            _overrideAt = Time.time;
        }

        /// <summary>The body turned by this much: shift the target the other way so the gaze stays on it.</summary>
        public void OnBodyTurned(float degrees)
        {
            _target.x -= degrees;
            _bodyTurnAsked = false;
        }

        void Update()
        {
            if (neck == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            var c = C;
            if (Overridden)
            {
                neck.RequestPose(_override.x + Additive.x, _override.y + Additive.y, c.neckSpeedDps);
                _pos = _override;
                _vel = Vector2.zero;
                _eyes = Vector2.Lerp(_eyes, Vector2.zero, 10f * dt);
                return;
            }

            // The neck goal follows the target after the eye lead.
            if (Time.time - _targetChangedAt >= c.eyeLeadS)
            {
                // Lead a moving target; the lead fades if updates stop (a lost face doesn't send the neck flying).
                float age = Time.time - _targetUpdatedAt;
                float fade = Mathf.Clamp01(1f - Mathf.Max(0f, age - c.trackLeadS) / Mathf.Max(0.05f, c.trackLeadS));
                _neckGoal = _target + _targetVel * (c.trackLeadS + Mathf.Min(age, c.trackLeadS)) * fade;
            }
            if (_hasTarget && !_bodyTurnAsked && Mathf.Abs(_target.x) > c.bodyTurnPanDeg)
            {
                _bodyTurnAsked = true;
                BodyTurnRequested?.Invoke(_target.x - Mathf.Sign(_target.x) * c.bodyTurnKeepDeg);
            }

            // Critically damped spring x'' = ω²(goal − x) − 2ω x', stepped with its exact solution: stable at any dt.
            // (Explicit Euler diverged once 2ω·dt > 2, i.e. below ~25 fps at 4 Hz, and the NaN then stuck: T11.)
            float w = 2f * Mathf.PI * c.neckHz;
            var e = _pos - _neckGoal;
            var j = _vel + w * e;
            float decay = Mathf.Exp(-w * dt);
            _pos = _neckGoal + (e + j * dt) * decay;
            _vel = (_vel - w * j * dt) * decay;
            if (!Finite(_pos) || !Finite(_vel)) { _pos = new Vector2(neck.PanCommand, neck.TiltCommand); _vel = Vector2.zero; }
            neck.RequestPose(_pos.x + Additive.x, _pos.y + Additive.y, c.neckSpeedDps);

            // Eyes cover what the neck has not reached yet (they lead), within their range.
            var actual = new Vector2(neck.PanCommand, neck.TiltCommand);
            _eyes = Vector2.ClampMagnitude(_target - actual, c.eyeRangeDeg);
            UpdateSaccades(c);
        }

        static bool Finite(Vector2 v) => !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsInfinity(v.x) && !float.IsInfinity(v.y);

        void UpdateSaccades(MotionConfigD3.LookAtSection c)
        {
            if (Time.time < _nextSaccade) return;
            _nextSaccade = Time.time + Mathf.Lerp(c.saccadeInterval.x, c.saccadeInterval.y, (float)_rng.NextDouble());
            float a = (float)_rng.NextDouble() * 2f * Mathf.PI;
            _saccade = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * c.saccadeDeg * (float)_rng.NextDouble();
        }
    }
}
