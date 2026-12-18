using System;
using System.Collections.Generic;
using DeskBuddy.Face;
using DeskBuddy.Personality;
using UnityEngine;

namespace DeskBuddy.Choreography
{
    /// <summary>
    /// A short choreographed expression (≤ 6 s; spec 9.5): timed keys for the face (emotion, overlay, caption, mode),
    /// the neck (absolute or relative = additive on top of attention), body primitive triggers, LED colour/pattern,
    /// sound cues and markers sent back to the brain. A clip can be interrupted at markers flagged interruptible
    /// (or at any time by a clip of higher priority).
    /// </summary>
    [Serializable]
    public class ExpressionClip
    {
        /// <summary>Longest allowed clip (s).</summary>
        public const float MaxDuration = 6f;

        [Serializable] public struct FaceKey { public float t; public string emotion; public float intensity; }
        [Serializable] public struct OverlayKey { public float t; public string icon; public float seconds; }
        [Serializable] public struct CaptionKey { public float t; public string text; public float seconds; }
        [Serializable] public struct NeckKey { public float t; public float pan; public float tilt; public bool relative; }
        [Serializable] public struct BodyKey { public float t; public string primitive; }
        [Serializable] public struct LedKey { public float t; public Color colour; public LedPattern pattern; }
        [Serializable] public struct SoundKey { public float t; public Chirp chirp; public float volume; }
        [Serializable] public struct MarkerKey { public float t; public string name; public bool interruptible; }

        public string name;
        public float duration = 2f;
        public int priority = 1;
        [Tooltip("Neck keys add to the attention pose instead of replacing it.")] public bool additiveNeck = true;
        public List<FaceKey> face = new List<FaceKey>();
        public List<OverlayKey> overlays = new List<OverlayKey>();
        public List<CaptionKey> captions = new List<CaptionKey>();
        public List<NeckKey> neck = new List<NeckKey>();
        public List<BodyKey> body = new List<BodyKey>();
        public List<LedKey> leds = new List<LedKey>();
        public List<SoundKey> sounds = new List<SoundKey>();
        public List<MarkerKey> markers = new List<MarkerKey>();

        /// <summary>New clip.</summary>
        public ExpressionClip(string name, float duration, int priority = 1)
        {
            this.name = name;
            this.duration = Mathf.Min(duration, MaxDuration);
            this.priority = priority;
        }

        // ---- fluent builders ----
        public ExpressionClip Emotion(float t, string emotion, float intensity = 1f) { face.Add(new FaceKey { t = t, emotion = emotion, intensity = intensity }); return this; }
        public ExpressionClip Overlay(float t, string icon, float seconds) { overlays.Add(new OverlayKey { t = t, icon = icon, seconds = seconds }); return this; }
        public ExpressionClip Caption(float t, string text, float seconds) { captions.Add(new CaptionKey { t = t, text = text, seconds = seconds }); return this; }
        public ExpressionClip Neck(float t, float pan, float tilt, bool relative = true) { neck.Add(new NeckKey { t = t, pan = pan, tilt = tilt, relative = relative }); return this; }
        public ExpressionClip Body(float t, string primitive) { body.Add(new BodyKey { t = t, primitive = primitive }); return this; }
        public ExpressionClip Led(float t, Color c, LedPattern p = LedPattern.Solid) { leds.Add(new LedKey { t = t, colour = c, pattern = p }); return this; }
        public ExpressionClip Sound(float t, Chirp chirp, float volume = 1f) { sounds.Add(new SoundKey { t = t, chirp = chirp, volume = volume }); return this; }
        public ExpressionClip Mark(float t, string name, bool interruptible = true) { markers.Add(new MarkerKey { t = t, name = name, interruptible = interruptible }); return this; }

        /// <summary>Neck pose at time t (linear between keys with smooth easing), or null without neck keys.</summary>
        public bool SampleNeck(float t, out float pan, out float tilt, out bool relative)
        {
            pan = tilt = 0f;
            relative = additiveNeck;
            if (neck.Count == 0) return false;
            if (t <= neck[0].t) { pan = neck[0].pan; tilt = neck[0].tilt; relative = neck[0].relative; return true; }
            for (int i = 0; i < neck.Count - 1; i++)
            {
                var a = neck[i];
                var b = neck[i + 1];
                if (t > b.t) continue;
                float k = Ease.InOut((t - a.t) / Mathf.Max(1e-3f, b.t - a.t));
                pan = Mathf.Lerp(a.pan, b.pan, k);
                tilt = Mathf.Lerp(a.tilt, b.tilt, k);
                relative = b.relative;
                return true;
            }
            var last = neck[neck.Count - 1];
            pan = last.pan; tilt = last.tilt; relative = last.relative;
            return true;
        }
    }
}
