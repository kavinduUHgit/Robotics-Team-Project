using System.Collections.Generic;
using UnityEngine;

namespace DeskBuddy.Motion
{
    /// <summary>
    /// The primitives of spec 8.7, built from <see cref="PrimitiveConfig"/>. Head: nod_yes, shake_no, maybe,
    /// look_around, look_down_at_desk, stretch, shy_turn. Body: wiggle, happy_bounce, startle_back, dizzy,
    /// peek_edge, spin_360, dance_step_a..d, bow.
    /// </summary>
    public static class PrimitiveLibrary
    {
        const float N = float.NaN;
        const float TwoPi = 2f * Mathf.PI;

        /// <summary>Build every primitive.</summary>
        public static Dictionary<string, MotionPrimitive> Build(PrimitiveConfig c)
        {
            var d = new Dictionary<string, MotionPrimitive>();
            void Add(MotionPrimitive p) => d[p.Name] = p;

            // ---- head ----
            Add(Osc("nod_yes", c.nod, (a, s) => F(0f, a * s)));
            Add(Osc("shake_no", c.shake, (a, s) => F(a * s, 0f)));
            Add(new MotionPrimitive("maybe", c.maybe.y * 2f, false, t =>
            {
                float s = Mathf.Sin(TwoPi * t / c.maybe.y);
                return F(c.maybe.x * 0.6f * s, c.maybe.x * 0.4f * Mathf.Abs(s));
            }));
            Add(new MotionPrimitive("look_around", 4f * c.lookAround.y + 2f, false, t =>
            {
                float seg = c.lookAround.y + 0.5f;
                float[] pans = { -c.lookAround.x, c.lookAround.x, -c.lookAround.x * 0.3f, 0f };
                int i = Mathf.Min(pans.Length - 1, (int)(t / seg));
                float prev = i == 0 ? 0f : pans[i - 1];
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - i * seg) / 0.5f));
                return F(Mathf.Lerp(prev, pans[i], k), 5f);
            }));
            Add(Hold("look_down_at_desk", 0f, c.lookDown.x, c.lookDown.y));
            Add(Hold("stretch", 0f, c.stretch.x, c.stretch.y));
            Add(Hold("shy_turn", c.shy.x, c.shy.y, c.shy.z));
            Add(Hold("bow", 0f, c.bow.x, c.bow.y, true));

            // ---- body ----
            Add(new MotionPrimitive("wiggle", c.wiggle.y * c.wiggle.z, true, t =>
                B(0f, c.wiggle.x * Mathf.Sign(Mathf.Sin(TwoPi * t / c.wiggle.z)))));
            Add(new MotionPrimitive("happy_bounce", c.bounce.y * c.bounce.z, true, t =>
            {
                float s = Mathf.Sin(TwoPi * t / c.bounce.z);
                var f = B(c.bounce.x * Mathf.Sign(s), 0f);
                f.Tilt = 8f * Mathf.Abs(s);
                return f;
            }));
            Add(new MotionPrimitive("startle_back", c.startle.y + 0.6f, true, t =>
            {
                var f = B(t < c.startle.y ? -c.startle.x : 0f, 0f);
                f.Tilt = c.startle.z;
                return f;
            }));
            Add(new MotionPrimitive("dizzy", c.dizzy.y + 1.2f, true, t =>
            {
                var f = B(0f, t < c.dizzy.y ? c.dizzy.x : 0f);
                f.Pan = c.dizzy.z * Mathf.Sin(TwoPi * t / 0.7f);
                f.Tilt = 0.5f * c.dizzy.z * Mathf.Cos(TwoPi * t / 0.9f);
                return f;
            }));
            Add(new MotionPrimitive("peek_edge", 2f * c.peek.y + 1f, true, t =>
            {
                // Creep, look down over the edge, creep back. The cliff veto still has the final say.
                float v = t < c.peek.y ? c.peek.x : t > c.peek.y + 1f ? -c.peek.x : 0f;
                var f = B(v, 0f);
                f.Tilt = c.peek.z;
                return f;
            }));
            Add(new MotionPrimitive("spin_360", TwoPi / Mathf.Max(0.1f, c.spinRate), true, t => B(0f, c.spinRate)));
            Add(Dance("dance_step_a", c, (beat, s) => B(0f, c.dance.y * s)));
            Add(Dance("dance_step_b", c, (beat, s) => B(c.dance.x * s, 0f)));
            Add(Dance("dance_step_c", c, (beat, s) => { var f = B(0f, beat % 2 == 0 ? c.dance.y : -c.dance.y); f.Tilt = 10f * s; return f; }));
            Add(Dance("dance_step_d", c, (beat, s) => { var f = B(c.dance.x * 0.5f * s, c.dance.y * 0.5f); f.Pan = 25f * s; return f; }));
            return d;
        }

        static PrimitiveFrame F(float pan, float tilt) => new PrimitiveFrame { Pan = pan, Tilt = tilt };
        static PrimitiveFrame B(float v, float w) => new PrimitiveFrame { Pan = N, Tilt = N, Linear = v, Angular = w };

        static MotionPrimitive Osc(string name, Vector3 p, System.Func<float, float, PrimitiveFrame> f) =>
            new MotionPrimitive(name, p.y * p.z, false, t => f(p.x, Mathf.Sin(TwoPi * t / p.z)));

        /// <summary>Ease into a pose, hold, ease back to centre.</summary>
        static MotionPrimitive Hold(string name, float pan, float tilt, float hold, bool body = false)
        {
            const float ease = 0.4f;
            return new MotionPrimitive(name, hold + 2f * ease, body, t =>
            {
                float k = t < ease ? t / ease : t > ease + hold ? 1f - (t - ease - hold) / ease : 1f;
                k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k));
                return F(pan * k, tilt * k);
            });
        }

        static MotionPrimitive Dance(string name, PrimitiveConfig c, System.Func<int, float, PrimitiveFrame> f) =>
            new MotionPrimitive(name, 8f * c.dance.z, true, t =>
            {
                int beat = (int)(t / c.dance.z);
                return f(beat, beat % 2 == 0 ? 1f : -1f);
            });
    }
}
