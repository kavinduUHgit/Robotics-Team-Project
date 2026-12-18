using System.Collections.Generic;
using DeskBuddy.Personality;
using UnityEngine;

namespace DeskBuddy.Face
{
    /// <summary>The 18 emotions of spec 9.4 with their default parameters (the source for the Data/Emotions assets).</summary>
    public static class EmotionLibrary
    {
        /// <summary>Names in spec order (the 14 core emotions first).</summary>
        public static readonly string[] Names =
        {
            "happy", "curious", "listening", "thinking", "surprised", "scared", "sleepy", "sad", "annoyed", "love",
            "excited", "confused", "proud", "focused", "neutral", "bored", "shy", "determined"
        };

        /// <summary>Build every default emotion (runtime fallback when no assets are assigned).</summary>
        public static Dictionary<string, EmotionDef> Defaults()
        {
            var d = new Dictionary<string, EmotionDef>();
            foreach (var n in Names) d[n] = Make(n);
            return d;
        }

        /// <summary>One default emotion.</summary>
        public static EmotionDef Make(string name)
        {
            var e = ScriptableObject.CreateInstance<EmotionDef>();
            e.name = e.emotionName = name;
            var p = EyePose.Neutral;
            var cyan = new Color(0.2f, 0.7f, 1f);
            e.ledColour = cyan;
            switch (name)
            {
                case "happy":
                    Both(ref p, (ref EyeParams x) => { x.arc = 0.55f; x.height = 30f; });
                    p.rise = -2f; e.idle = IdleAnim.Bob; e.ledColour = new Color(1f, 0.75f, 0.2f); e.chirp = Chirp.Happy; break;
                case "curious":
                    p.left.height = 34f; p.left.width = 28f; p.right.height = 25f; p.right.upperLid = 0.15f; p.tilt = 7f;
                    e.idle = IdleAnim.Wander; e.ledColour = new Color(0.3f, 1f, 0.6f); e.chirp = Chirp.Confused; break;
                case "listening":
                    Both(ref p, (ref EyeParams x) => { x.height = 32f; x.radius = 10f; });
                    p.tilt = 9f; e.idle = IdleAnim.Pulse; e.ledColour = new Color(0.2f, 0.5f, 1f); e.ledPattern = LedPattern.Pulse; e.chirp = Chirp.Listening; break;
                case "thinking":
                    Both(ref p, (ref EyeParams x) => { x.offset = new Vector2(5f, -5f); x.upperLid = 0.2f; x.lidAngle = -6f; x.height = 26f; });
                    e.idle = IdleAnim.Sway; e.ledColour = new Color(0.6f, 0.3f, 1f); e.ledPattern = LedPattern.Chase; e.overlay = "thinking"; break;
                case "surprised":
                    Both(ref p, (ref EyeParams x) => { x.width = 30f; x.height = 38f; x.radius = 15f; x.pupilRadius = 3f; });
                    p.rise = -3f; e.ledColour = Color.white; e.ledPattern = LedPattern.Pulse; e.chirp = Chirp.Alert; e.playChirp = true; e.overlay = "exclaim"; break;
                case "scared":
                    Both(ref p, (ref EyeParams x) => { x.width = 22f; x.height = 34f; x.upperLid = 0.12f; x.lidAngle = -14f; x.pupilRadius = 2.5f; });
                    p.spacing = 42f; e.idle = IdleAnim.Jitter; e.ledColour = new Color(1f, 0.25f, 0.6f); e.ledPattern = LedPattern.Pulse; e.chirp = Chirp.Alert; e.overlay = "sweat"; break;
                case "sleepy":
                    Both(ref p, (ref EyeParams x) => { x.upperLid = 0.58f; x.brightness = 0.6f; x.lidAngle = -4f; });
                    p.rise = 3f; e.idle = IdleAnim.Droop; e.ledColour = new Color(0.3f, 0.2f, 0.6f); e.ledPattern = LedPattern.Breathe; e.chirp = Chirp.Sleepy; e.overlay = "zzz"; break;
                case "sad":
                    Both(ref p, (ref EyeParams x) => { x.upperLid = 0.32f; x.lidAngle = -18f; x.height = 27f; });
                    p.rise = 5f; e.idle = IdleAnim.Droop; e.ledColour = new Color(0.2f, 0.3f, 0.8f); e.chirp = Chirp.Sad; e.overlay = "rain"; break;
                case "annoyed":
                    Both(ref p, (ref EyeParams x) => { x.upperLid = 0.45f; x.lowerLid = 0.15f; x.lidAngle = 8f; });
                    e.ledColour = new Color(1f, 0.4f, 0.1f); e.ledPattern = LedPattern.Solid; e.chirp = Chirp.Confused; break;
                case "love":
                    p.shape = EyeShape.Heart; e.idle = IdleAnim.Pulse; e.ledColour = new Color(1f, 0.2f, 0.5f); e.ledPattern = LedPattern.Breathe; e.chirp = Chirp.Happy; e.playChirp = true; e.overlay = "heart"; break;
                case "excited":
                    Both(ref p, (ref EyeParams x) => { x.width = 30f; x.height = 36f; x.radius = 12f; x.arc = 0.25f; });
                    p.rise = -3f; e.idle = IdleAnim.Bounce; e.ledColour = new Color(1f, 0.85f, 0.1f); e.ledPattern = LedPattern.Sparkle; e.chirp = Chirp.Happy; e.playChirp = true; e.overlay = "sparkles"; break;
                case "confused":
                    p.left.upperLid = 0.3f; p.left.lidAngle = 14f; p.right.squash = 0.8f; p.right.offset = new Vector2(0f, -3f); p.tilt = -6f;
                    e.idle = IdleAnim.Sway; e.ledColour = new Color(0.9f, 0.6f, 1f); e.chirp = Chirp.Confused; e.overlay = "question"; break;
                case "proud":
                    Both(ref p, (ref EyeParams x) => { x.arc = 0.7f; x.width = 28f; });
                    p.rise = -4f; e.ledColour = new Color(1f, 0.8f, 0.3f); e.ledPattern = LedPattern.Sparkle; e.chirp = Chirp.Happy; break;
                case "focused":
                    Both(ref p, (ref EyeParams x) => { x.height = 18f; x.width = 30f; x.radius = 6f; x.upperLid = 0.2f; });
                    e.ledColour = new Color(0.1f, 0.8f, 0.8f); e.ledPattern = LedPattern.Solid; break;
                case "neutral":
                    e.idle = IdleAnim.Wander; break;
                case "bored":
                    Both(ref p, (ref EyeParams x) => { x.upperLid = 0.45f; x.offset = new Vector2(7f, 2f); });
                    e.idle = IdleAnim.Wander; e.ledColour = new Color(0.4f, 0.4f, 0.6f); e.ledPattern = LedPattern.Breathe; break;
                case "shy":
                    Both(ref p, (ref EyeParams x) => { x.offset = new Vector2(-7f, 6f); x.lowerLid = 0.22f; x.height = 26f; });
                    p.tilt = -5f; e.ledColour = new Color(1f, 0.5f, 0.6f); e.ledPattern = LedPattern.Breathe; break;
                case "determined":
                    Both(ref p, (ref EyeParams x) => { x.upperLid = 0.3f; x.lidAngle = 20f; x.width = 28f; });
                    e.ledColour = new Color(1f, 0.5f, 0f); e.ledPattern = LedPattern.Solid; break;
            }
            e.pose = p;
            return e;
        }

        delegate void EyeEdit(ref EyeParams e);

        static void Both(ref EyePose p, EyeEdit f)
        {
            f(ref p.left);
            f(ref p.right);
        }
    }
}
