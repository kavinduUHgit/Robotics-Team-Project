using UnityEngine;

namespace DeskBuddy.Hardware
{
    /// <summary>Touch gestures (spec 6.9).</summary>
    public enum TouchGesture
    {
        /// <summary>No gesture.</summary>
        None,
        /// <summary>Short touch (&lt; 300 ms).</summary>
        Pat,
        /// <summary>Two pats close together.</summary>
        DoubleTap,
        /// <summary>Touch held over 1 s.</summary>
        Hold,
        /// <summary>Drag of at least 20 mm (see the direction).</summary>
        Stroke
    }

    /// <summary>
    /// Classifies one pad's touch from press/release times and travel. Pure maths: unit-tested.
    /// <see cref="Release"/> returns Pat at first; a second pat within the double-tap time returns DoubleTap.
    /// </summary>
    public class TouchGestureClassifier
    {
        readonly HardwareConfigD3.TouchSection _cfg;
        float _downTime = -1f, _lastPat = -10f;
        bool _holdSent;

        /// <summary>Direction of the last stroke in the pad's plane (unit, metres-space).</summary>
        public Vector2 StrokeDirection { get; private set; }

        /// <summary>Is the pad touched (debounced)?</summary>
        public bool Down => _downTime >= 0f;

        /// <summary>Make a classifier.</summary>
        public TouchGestureClassifier(HardwareConfigD3.TouchSection cfg) => _cfg = cfg;

        /// <summary>Finger down.</summary>
        public void Press(float time)
        {
            _downTime = time;
            _holdSent = false;
        }

        /// <summary>Call while down: returns Hold once after the hold time.</summary>
        public TouchGesture Tick(float time)
        {
            if (_downTime < 0f || _holdSent || time - _downTime < _cfg.holdMinS) return TouchGesture.None;
            _holdSent = true;
            return TouchGesture.Hold;
        }

        /// <summary>Finger up after moving <paramref name="travel"/> (m) across the pad.</summary>
        public TouchGesture Release(float time, Vector2 travel)
        {
            if (_downTime < 0f) return TouchGesture.None;
            float held = time - _downTime;
            _downTime = -1f;
            if (held < _cfg.debounceS) return TouchGesture.None;        // contact bounce
            if (travel.magnitude >= _cfg.strokeMinM) { StrokeDirection = travel.normalized; return TouchGesture.Stroke; }
            if (_holdSent) return TouchGesture.None;                     // the hold was already reported
            if (held > _cfg.patMaxS) return TouchGesture.None;
            if (time - _lastPat <= _cfg.doubleTapS) { _lastPat = -10f; return TouchGesture.DoubleTap; }
            _lastPat = time;
            return TouchGesture.Pat;
        }
    }
}
