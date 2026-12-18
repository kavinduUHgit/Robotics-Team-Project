using DeskBuddy.Core;
using DeskBuddy.Hardware;
using DeskBuddy.Motion;
using UnityEngine;

namespace DeskBuddy.Attention
{
    /// <summary>A thing worth looking at, in the body frame.</summary>
    public struct AttentionCandidate
    {
        /// <summary>Source name (voice, face, touch, motion, brain, idle).</summary>
        public string Name;
        /// <summary>Pan (deg, + = right).</summary>
        public float Pan;
        /// <summary>Tilt (deg, + = up).</summary>
        public float Tilt;
        /// <summary>Salience 0..1.</summary>
        public float Score;
    }

    /// <summary>
    /// Chooses where to look, every frame, from simulated senses only: voice direction (high, decays over 2 s),
    /// faces (high, from vision in P10 via <see cref="FaceSource"/>), touch (very high, 1 s), moving objects
    /// (medium, <see cref="MotionSource"/>), the brain's look_at / track_face (configurable), idle glances (low).
    /// The winner must beat the current target by a margin (no flicker). A target too far round turns the body
    /// through the action server when nothing else is driving.
    /// </summary>
    public class AttentionManager : MonoBehaviour
    {
        [Tooltip("Motion config (attention section).")] public MotionConfigD3 config;
        public LookAtController lookAt;
        public MicArray mics;
        public TouchPads touch;
        [Tooltip("Turns the body for far targets (optional).")] public ActionServer actions;
        [Tooltip("Show the target and score in the corner of the screen.")] public bool showHud = true;

        /// <summary>Vision hook: the best face in view (P10), or null.</summary>
        public System.Func<AttentionCandidate?> FaceSource;

        /// <summary>Vision hook: the most salient moving object, or null.</summary>
        public System.Func<AttentionCandidate?> MotionSource;

        AttentionCandidate _voice, _touch, _brain, _idle, _current;
        float _voiceAt = float.NegativeInfinity, _touchAt = float.NegativeInfinity, _brainUntil = float.NegativeInfinity, _nextIdle;
        bool _trackFace;
        System.Random _rng;

        /// <summary>The current target (Score 0 = none).</summary>
        public AttentionCandidate Current => _current;

        MotionConfigD3.AttentionSection C => (config != null ? config : (config = ScriptableObject.CreateInstance<MotionConfigD3>())).attention;

        void Awake() => _rng = SimRandom.CreateStream("attention");

        void OnEnable()
        {
            if (touch != null) touch.OnTouch += OnTouch;
            if (lookAt != null) lookAt.BodyTurnRequested += OnBodyTurn;
        }

        void OnDisable()
        {
            if (touch != null) touch.OnTouch -= OnTouch;
            if (lookAt != null) lookAt.BodyTurnRequested -= OnBodyTurn;
        }

        /// <summary>Brain look_at: a fixed direction for <paramref name="seconds"/> (≤ 0 = until cleared).</summary>
        public void SetBrainTarget(float panDeg, float tiltDeg, float seconds)
        {
            _trackFace = false;
            _brain = new AttentionCandidate { Name = "brain", Pan = panDeg, Tilt = tiltDeg, Score = C.brain };
            _brainUntil = seconds > 0f ? Time.time + seconds : float.PositiveInfinity;
        }

        /// <summary>Brain track_face: follow the best face for <paramref name="seconds"/>.</summary>
        public void TrackFace(float seconds)
        {
            _trackFace = true;
            _brainUntil = seconds > 0f ? Time.time + seconds : float.PositiveInfinity;
        }

        /// <summary>Drop the brain's target.</summary>
        public void ClearBrainTarget()
        {
            _trackFace = false;
            _brainUntil = float.NegativeInfinity;
        }

        void OnTouch(TouchEvent e)
        {
            float pan = 0f, tilt = 20f;
            switch (e.Pad)
            {
                case "left": pan = -60f; tilt = 0f; break;
                case "right": pan = 60f; tilt = 0f; break;
                case "top": tilt = 25f; break;
            }
            _touch = new AttentionCandidate { Name = "touch", Pan = pan, Tilt = tilt, Score = C.touch };
            _touchAt = Time.time;
        }

        void OnBodyTurn(float degrees)
        {
            if (actions == null || actions.MotionBusy) return;
            actions.Submit(RobotAction.Make("turn_angle", ActionPriority.Attention).With("degrees", degrees), out _);
            lookAt.OnBodyTurned(degrees);
        }

        void Update()
        {
            var c = C;
            float now = Time.time;
            SenseVoice(c, now);
            var best = new AttentionCandidate { Name = "", Score = 0f };
            Consider(ref best, Decayed(_voice, now - _voiceAt, c.voiceDecayS));
            Consider(ref best, now - _touchAt < c.touchS ? _touch : default);
            var face = FaceSource?.Invoke();
            if (face.HasValue) Consider(ref best, new AttentionCandidate { Name = "face", Pan = face.Value.Pan, Tilt = face.Value.Tilt, Score = c.face * face.Value.Score });
            var moving = MotionSource?.Invoke();
            if (moving.HasValue) Consider(ref best, new AttentionCandidate { Name = "motion", Pan = moving.Value.Pan, Tilt = moving.Value.Tilt, Score = c.motion * moving.Value.Score });
            if (now < _brainUntil)
            {
                if (_trackFace && face.HasValue) Consider(ref best, new AttentionCandidate { Name = "brain:face", Pan = face.Value.Pan, Tilt = face.Value.Tilt, Score = c.brain });
                else if (!_trackFace) Consider(ref best, _brain);
            }
            if (now >= _nextIdle)
            {
                _nextIdle = now + Mathf.Lerp(c.idleInterval.x, c.idleInterval.y, (float)_rng.NextDouble());
                _idle = new AttentionCandidate { Name = "idle", Pan = Mathf.Lerp(-40f, 40f, (float)_rng.NextDouble()), Tilt = Mathf.Lerp(-10f, 15f, (float)_rng.NextDouble()), Score = c.idle };
            }
            Consider(ref best, _idle);

            // Hysteresis: keep the current source unless the new one is clearly better.
            bool same = best.Name == _current.Name;
            if (same || best.Score > _current.Score + c.switchMargin || _current.Score <= 0f) _current = best;
            else _current.Score = CurrentScore(c, now, face);
            if (lookAt == null) return;
            if (_current.Score > 0f) lookAt.SetTarget(_current.Name, _current.Pan, _current.Tilt);
            else lookAt.ClearTarget();
        }

        float CurrentScore(MotionConfigD3.AttentionSection c, float now, AttentionCandidate? face)
        {
            switch (_current.Name)
            {
                case "voice": return Decayed(_voice, now - _voiceAt, c.voiceDecayS).Score;
                case "touch": return now - _touchAt < c.touchS ? c.touch : 0f;
                case "face": return face.HasValue ? c.face * face.Value.Score : 0f;
                case "idle": return c.idle;
                default: return now < _brainUntil ? c.brain : 0f;
            }
        }

        void SenseVoice(MotionConfigD3.AttentionSection c, float now)
        {
            if (mics == null) return;
            var r = mics.Latest;
            if (!r.Active) return;
            bool back = r.MirrorConfidence > r.Confidence;
            float conf = back ? r.MirrorConfidence : r.Confidence;
            if (conf < c.minDoaConfidence) return;
            // θ is relative to the head; the body-frame pan adds the neck's own pan.
            float headPan = lookAt != null && lookAt.neck != null ? lookAt.neck.PanCommand : 0f;
            _voice = new AttentionCandidate { Name = "voice", Pan = Mathf.DeltaAngle(0f, headPan + (back ? r.Mirror : r.Theta)), Tilt = c.voiceTiltDeg, Score = c.voice };
            _voiceAt = now;
        }

        static AttentionCandidate Decayed(AttentionCandidate a, float age, float decay)
        {
            a.Score *= Mathf.Clamp01(1f - age / Mathf.Max(0.01f, decay));
            return a;
        }

        static void Consider(ref AttentionCandidate best, AttentionCandidate c)
        {
            if (c.Score > best.Score) best = c;
        }

        void OnGUI()
        {
            if (!showHud || _current.Score <= 0f) return;
            GUI.Label(new Rect(10, Screen.height - 28, 320, 22), $"Attention: {_current.Name} {_current.Score:F2} ({_current.Pan:F0}°, {_current.Tilt:F0}°)");
        }
    }
}
