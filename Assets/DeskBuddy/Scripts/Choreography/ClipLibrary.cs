using System.Collections.Generic;
using DeskBuddy.Face;
using DeskBuddy.Personality;
using UnityEngine;

namespace DeskBuddy.Choreography
{
    /// <summary>The ≥ 40 clips of spec 9.5, built in code (tweak timing here or in Expression Studio previews).</summary>
    public static class ClipLibrary
    {
        static readonly Color Warm = new Color(1f, 0.75f, 0.2f), Cool = new Color(0.2f, 0.6f, 1f), Pink = new Color(1f, 0.3f, 0.6f),
            Red = new Color(1f, 0.1f, 0.1f), Green = new Color(0.2f, 1f, 0.4f), Purple = new Color(0.6f, 0.3f, 1f), White = Color.white;

        /// <summary>Build every clip.</summary>
        public static Dictionary<string, ExpressionClip> Build()
        {
            var d = new Dictionary<string, ExpressionClip>();
            void Add(ExpressionClip c) => d[c.name] = c;

            // ---- greetings ----
            Add(C("greet_hello", 2.5f).Emotion(0f, "happy").Neck(0f, 0f, 0f).Neck(0.4f, 0f, 12f).Neck(0.9f, 0f, 0f).Body(0.2f, "nod_yes").Led(0f, Warm, LedPattern.Pulse).Sound(0.1f, Chirp.Happy).Caption(0.3f, "HI!", 1.8f).Mark(2.4f, "done"));
            Add(C("greet_welcome_back", 3f).Emotion(0f, "excited").Overlay(0.2f, "heart", 1.5f).Body(0.4f, "happy_bounce").Led(0f, Warm, LedPattern.Sparkle).Sound(0.2f, Chirp.Happy).Caption(0.5f, "WELCOME BACK", 2f).Mark(2.9f, "done"));
            Add(C("greet_morning", 3.5f).Emotion(0f, "sleepy").Emotion(1f, "happy").Body(1.1f, "stretch").Led(0f, Warm, LedPattern.Breathe).Sound(1.2f, Chirp.Happy).Caption(1.4f, "GOOD MORNING", 2f).Mark(3.4f, "done"));

            // ---- reactions ----
            Add(C("react_pat", 1.8f, 3).Emotion(0f, "happy").Overlay(0.1f, "heart", 1.2f).Neck(0f, 0f, 8f).Neck(1.6f, 0f, 0f).Led(0f, Pink, LedPattern.Breathe).Sound(0f, Chirp.Happy, 0.6f));
            Add(C("react_stroke_purr", 3f, 3).Emotion(0f, "love").Neck(0f, -8f, 6f).Neck(1.5f, 8f, 6f).Neck(2.9f, 0f, 0f).Led(0f, Pink, LedPattern.Breathe).Sound(0.3f, Chirp.Happy, 0.5f));
            Add(C("react_poke_annoyed", 1.6f, 3).Emotion(0f, "annoyed").Body(0.05f, "startle_back").Led(0f, new Color(1f, 0.4f, 0.1f)).Sound(0f, Chirp.Confused));
            Add(C("react_pickup_wee", 2f, 5).Emotion(0f, "surprised").Emotion(0.6f, "excited").Caption(0.2f, "WEE!", 1.5f).Led(0f, White, LedPattern.Sparkle).Sound(0f, Chirp.Alert));
            Add(C("react_shake_dizzy", 2.5f, 5).Emotion(0f, "confused").Overlay(0f, "sparkles", 2f).Neck(0f, -10f, 0f).Neck(0.6f, 10f, 4f).Neck(1.2f, -10f, -4f).Neck(2.4f, 0f, 0f).Led(0f, Purple, LedPattern.Chase).Sound(0.2f, Chirp.Confused));
            Add(C("react_edge_scared", 2f, 6).Emotion(0f, "scared").Body(0.05f, "startle_back").Overlay(0.1f, "exclaim", 1.5f).Led(0f, Red, LedPattern.Pulse).Sound(0f, Chirp.Alert));

            // ---- answers ----
            Add(C("answer_yes", 1.5f, 2).Emotion(0f, "happy", 0.8f).Body(0f, "nod_yes").Led(0f, Green, LedPattern.Pulse).Sound(0f, Chirp.Ack));
            Add(C("answer_no", 1.5f, 2).Emotion(0f, "determined", 0.6f).Body(0f, "shake_no").Led(0f, new Color(1f, 0.4f, 0.1f)).Sound(0f, Chirp.Confused));
            Add(C("answer_maybe", 1.8f, 2).Emotion(0f, "thinking", 0.7f).Body(0f, "maybe").Led(0f, Purple, LedPattern.Breathe));
            Add(C("answer_dont_know", 2f, 2).Emotion(0f, "confused").Overlay(0.1f, "question", 1.6f).Neck(0f, 0f, 0f).Neck(0.5f, 0f, -6f).Neck(1.9f, 0f, 0f).Sound(0.1f, Chirp.Confused));

            // ---- conversation ----
            Add(C("listen_start", 0.8f, 4).Emotion(0f, "listening").Neck(0f, 0f, 4f).Led(0f, Cool, LedPattern.Pulse).Sound(0f, Chirp.Listening, 0.6f).Mark(0.7f, "listening"));
            Add(C("listen_end", 0.6f, 4).Emotion(0f, "thinking", 0.5f).Neck(0f, 0f, 0f).Led(0f, Purple, LedPattern.Chase).Sound(0f, Chirp.Ack, 0.5f));
            Add(C("think_loop", 3f, 1).Emotion(0f, "thinking").Overlay(0f, "thinking", 3f).Neck(0f, 6f, 6f).Neck(1.5f, -6f, 6f).Neck(3f, 6f, 6f).Led(0f, Purple, LedPattern.Chase).Mark(1.5f, "loop"));
            Add(C("speak_idle", 2f, 1).Emotion(0f, "happy", 0.5f).Neck(0f, 0f, 2f).Neck(1f, 2f, 0f).Neck(2f, 0f, 2f).Led(0f, Cool, LedPattern.Breathe));

            // ---- companion ----
            Add(C("timer_done", 3f, 4).Emotion(0f, "excited").Overlay(0f, "timer", 3f).Caption(0.2f, "TIME!", 2.5f).Body(0.3f, "wiggle").Led(0f, Warm, LedPattern.Pulse).Sound(0f, Chirp.Alert).Sound(0.6f, Chirp.Alert).Mark(2.9f, "done"));
            Add(C("alarm_ring", 4f, 5).Emotion(0f, "surprised").Overlay(0f, "music", 4f).Caption(0.1f, "ALARM", 3.8f).Body(0.2f, "happy_bounce").Led(0f, Red, LedPattern.Pulse).Sound(0f, Chirp.Alert).Sound(0.8f, Chirp.Alert).Sound(1.6f, Chirp.Alert).Mark(1.6f, "ringing"));
            Add(C("reminder_nudge", 2.5f, 3).Emotion(0f, "curious").Overlay(0f, "exclaim", 2f).Neck(0f, 0f, 10f).Neck(0.6f, 0f, 0f).Led(0f, Warm, LedPattern.Pulse).Sound(0f, Chirp.Ack));
            Add(C("focus_start", 2f, 2).Emotion(0f, "focused").Caption(0.2f, "FOCUS", 1.5f).Led(0f, new Color(0.1f, 0.8f, 0.8f)).Sound(0f, Chirp.Ack));
            Add(C("focus_end_proud", 3f, 3).Emotion(0f, "proud").Overlay(0.1f, "sparkles", 2.5f).Body(0.3f, "happy_bounce").Led(0f, Warm, LedPattern.Sparkle).Sound(0.1f, Chirp.Happy).Caption(0.4f, "WELL DONE", 2f));
            Add(C("break_stretch", 3f, 2).Emotion(0f, "happy").Body(0.2f, "stretch").Caption(0.3f, "STRETCH!", 2f).Led(0f, Green, LedPattern.Breathe));

            // ---- photos ----
            Add(C("photo_countdown", 3.2f, 4).Emotion(0f, "excited").Caption(0f, "3", 1f).Caption(1f, "2", 1f).Caption(2f, "1", 1f).Led(0f, White, LedPattern.Pulse).Sound(0f, Chirp.Ack).Sound(1f, Chirp.Ack).Sound(2f, Chirp.Ack).Mark(3f, "snap", false));
            Add(C("photo_snap", 1.2f, 4).Emotion(0f, "surprised", 0.6f).Overlay(0f, "camera", 1f).Led(0f, White).Sound(0f, Chirp.Happy));

            // ---- tasks ----
            Add(C("found_it", 2f, 3).Emotion(0f, "excited").Overlay(0f, "exclaim", 1.5f).Body(0.2f, "nod_yes").Sound(0f, Chirp.Happy).Led(0f, Green, LedPattern.Sparkle));
            Add(C("searching", 4f, 1).Emotion(0f, "curious").Body(0f, "look_around").Led(0f, Cool, LedPattern.Chase).Mark(2f, "half"));
            Add(C("confused_repeat", 2f, 2).Emotion(0f, "confused").Overlay(0f, "question", 1.8f).Caption(0.2f, "AGAIN?", 1.6f).Sound(0f, Chirp.Confused));
            Add(C("low_battery", 2.5f, 4).Emotion(0f, "sleepy").Overlay(0f, "battery_1", 2.4f).Led(0f, Red, LedPattern.Breathe).Sound(0.1f, Chirp.Sad));
            Add(C("going_home", 2f, 2).Emotion(0f, "determined", 0.6f).Overlay(0f, "arrow_down", 1.5f).Caption(0.2f, "HOME", 1.5f).Led(0f, Cool));
            Add(C("charging_content", 3f, 1).Emotion(0f, "happy", 0.6f).Overlay(0f, "battery_3", 2.8f).Led(0f, Green, LedPattern.Breathe));
            Add(C("waking_up", 3f, 3).Emotion(0f, "sleepy").Emotion(1.2f, "happy").Body(1.3f, "stretch").Led(0f, Warm, LedPattern.Breathe).Sound(1.4f, Chirp.Happy));
            Add(C("falling_asleep", 3.5f, 3).Emotion(0f, "sleepy").Overlay(1f, "zzz", 2.5f).Neck(0f, 0f, 0f).Neck(3f, 0f, -12f, false).Led(0f, new Color(0.3f, 0.2f, 0.6f), LedPattern.Breathe).Sound(0.5f, Chirp.Sleepy));

            // ---- feelings ----
            Add(C("celebrate", 4f, 3).Emotion(0f, "excited").Overlay(0f, "sparkles", 4f).Body(0.2f, "happy_bounce").Body(1.4f, "wiggle").Led(0f, Warm, LedPattern.Sparkle).Sound(0f, Chirp.Happy).Sound(1.2f, Chirp.Happy));
            Add(C("dance_short", 5f, 2).Emotion(0f, "excited").Overlay(0f, "music", 5f).Body(0f, "dance_step_a").Body(3.2f, "dance_step_c").Led(0f, Pink, LedPattern.Chase).Mark(2.5f, "half"));
            Add(C("bored_sigh", 2.5f, 1).Emotion(0f, "bored").Neck(0f, 0f, 0f).Neck(1f, 10f, -8f).Neck(2.4f, 0f, 0f).Led(0f, new Color(0.4f, 0.4f, 0.6f), LedPattern.Breathe));
            Add(C("shy", 2.5f, 2).Emotion(0f, "shy").Body(0f, "shy_turn").Led(0f, Pink, LedPattern.Breathe));
            Add(C("love", 2.5f, 2).Emotion(0f, "love").Overlay(0.2f, "heart", 2f).Neck(0f, 0f, 6f).Neck(2.4f, 0f, 0f).Led(0f, Pink, LedPattern.Breathe).Sound(0f, Chirp.Happy));
            Add(C("hot_overheat", 3f, 4).Emotion(0f, "sleepy", 0.7f).Overlay(0f, "thermometer", 2.8f).Overlay(0.2f, "sweat", 2f).Caption(0.3f, "TOO HOT", 2f).Led(0f, new Color(1f, 0.3f, 0f), LedPattern.Pulse));
            Add(C("cold_brr", 2.5f, 3).Emotion(0f, "scared", 0.6f).Overlay(0f, "thermometer", 2.3f).Neck(0f, -4f, 0f).Neck(0.2f, 4f, 0f).Neck(0.4f, -4f, 0f).Neck(0.6f, 4f, 0f).Neck(0.8f, 0f, 0f).Caption(0.2f, "BRR", 1.8f).Led(0f, Cool, LedPattern.Pulse));
            Add(C("disconnected", 2f, 5).Emotion(0f, "sad", 0.6f).Overlay(0f, "wifi_off", 2f).Caption(0.1f, "OFFLINE", 1.8f).Led(0f, new Color(0.3f, 0.3f, 0.3f), LedPattern.Breathe));
            Add(C("error_oops", 2f, 5).Emotion(0f, "confused").Overlay(0f, "exclaim", 1.8f).Caption(0.1f, "OOPS", 1.8f).Led(0f, Red, LedPattern.Pulse).Sound(0f, Chirp.Sad));
            return d;
        }

        static ExpressionClip C(string name, float duration, int priority = 1) => new ExpressionClip(name, duration, priority);
    }
}
