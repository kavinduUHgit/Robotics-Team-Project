namespace DeskBuddy.Choreography
{
    /// <summary>
    /// Plays one <see cref="ExpressionClip"/> at a time into an <see cref="IClipSink"/>. A clip of equal or higher priority
    /// interrupts at once; a lower one waits for the current clip's next interruptible marker (or its end).
    /// </summary>
    public class ClipPlayer
    {
        readonly IClipSink _sink;
        ExpressionClip _clip, _queued;
        float _start, _last;

        /// <summary>Create a player.</summary>
        public ClipPlayer(IClipSink sink) => _sink = sink;

        /// <summary>The playing clip, or null.</summary>
        public ExpressionClip Current => _clip;

        /// <summary>Time into the current clip (s).</summary>
        public float Time { get; private set; }

        /// <summary>Raised when a clip ends: (clip, completed = not interrupted).</summary>
        public System.Action<ExpressionClip, bool> Ended;

        /// <summary>Start (or queue) a clip.</summary>
        public void Play(ExpressionClip clip, float now)
        {
            if (clip == null) return;
            if (_clip != null && clip.priority < _clip.priority) { _queued = clip; return; }
            if (_clip != null) Ended?.Invoke(_clip, false);
            Begin(clip, now);
        }

        /// <summary>Stop the current clip.</summary>
        public void Stop()
        {
            if (_clip != null) Ended?.Invoke(_clip, false);
            _clip = _queued = null;
        }

        void Begin(ExpressionClip clip, float now)
        {
            _clip = clip;
            _start = now;
            _last = -1e-4f;
            Time = 0f;
        }

        /// <summary>Advance to <paramref name="now"/>: fire keys whose time was crossed, update the neck.</summary>
        public void Update(float now)
        {
            if (_clip == null) return;
            var c = _clip;
            float t = now - _start;
            Time = t;
            float a = _last, b = t;
            foreach (var k in c.face) if (k.t > a && k.t <= b) _sink.ClipEmotion(k.emotion, k.intensity);
            foreach (var k in c.overlays) if (k.t > a && k.t <= b) _sink.ClipOverlay(k.icon, k.seconds);
            foreach (var k in c.captions) if (k.t > a && k.t <= b) _sink.ClipCaption(k.text, k.seconds);
            foreach (var k in c.body) if (k.t > a && k.t <= b) _sink.ClipBody(k.primitive);
            foreach (var k in c.leds) if (k.t > a && k.t <= b) _sink.ClipLed(k.colour, k.pattern);
            foreach (var k in c.sounds) if (k.t > a && k.t <= b) _sink.ClipSound(k.chirp, k.volume);
            bool canSwitch = false;
            foreach (var k in c.markers)
                if (k.t > a && k.t <= b)
                {
                    _sink.ClipMarker(c.name, k.name);
                    canSwitch |= k.interruptible;
                }
            if (c.SampleNeck(t, out float pan, out float tilt, out bool rel)) _sink.ClipNeck(pan, tilt, rel);
            _last = t;

            if (t >= c.duration)
            {
                Ended?.Invoke(c, true);
                _clip = null;
                if (_queued != null) { var q = _queued; _queued = null; Begin(q, now); }
            }
            else if (canSwitch && _queued != null)
            {
                Ended?.Invoke(c, false);
                var q = _queued;
                _queued = null;
                Begin(q, now);
            }
        }
    }
}
