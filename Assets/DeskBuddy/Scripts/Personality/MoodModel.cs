using System;
using System.Collections.Generic;
using DeskBuddy.Core;

namespace DeskBuddy.Personality
{
    /// <summary>
    /// Three needs, each 0..1: energy (battery and rest), curiosity (+1 %/s while idle, spent
    /// while exploring) and social (rises when the user interacts, decays slowly). The mood is
    /// derived from them and drives the robot's autonomous choices, speed and gesture energy.
    /// Pure logic, unit-testable.
    /// </summary>
    public class MoodModel
    {
        /// <summary>What the robot is doing this tick (inputs to the model).</summary>
        public struct Inputs
        {
            /// <summary>Battery 0..100 %.</summary>
            public float BatteryPercent;
            /// <summary>Resting: asleep or on the dock.</summary>
            public bool Resting;
            /// <summary>Exploring right now.</summary>
            public bool Exploring;
            /// <summary>Driving (any motion).</summary>
            public bool Moving;
            /// <summary>Doing nothing at all.</summary>
            public bool Idle;
            /// <summary>Charging on the dock.</summary>
            public bool Charging;
            /// <summary>Focus mode on.</summary>
            public bool Focusing;
        }

        /// <summary>One sample of the mood history (for the sparkline).</summary>
        public struct Sample
        {
            /// <summary>Time (s).</summary>
            public float Time;
            /// <summary>Energy 0..1.</summary>
            public float Energy;
            /// <summary>Curiosity 0..1.</summary>
            public float Curiosity;
            /// <summary>Social 0..1.</summary>
            public float Social;
            /// <summary>Mood then.</summary>
            public Mood Mood;
        }

        readonly PersonalityConfig _cfg;
        readonly List<Sample> _history = new List<Sample>();
        float _rest = 1f;
        float _nextSample;

        /// <summary>Energy 0..1.</summary>
        public float Energy { get; private set; } = 1f;
        /// <summary>Curiosity 0..1.</summary>
        public float Curiosity { get; set; } = 0.3f;
        /// <summary>Social 0..1.</summary>
        public float Social { get; set; } = 0.6f;
        /// <summary>Current mood.</summary>
        public Mood Mood { get; private set; } = Mood.Happy;
        /// <summary>Recent samples, oldest first.</summary>
        public IReadOnlyList<Sample> History => _history;

        /// <summary>Raised when the mood changes: (old, new).</summary>
        public event Action<Mood, Mood> Changed;

        /// <param name="cfg">Mood dynamics and thresholds.</param>
        public MoodModel(PersonalityConfig cfg) { _cfg = cfg; }

        /// <summary>The user did something with the robot.</summary>
        public void Interact(float amount = 1f) => Social = Clamp(Social + _cfg.socialGainPerInteraction * amount);

        /// <summary>Speed scale from mood (tired = slower, curious/happy = a little brisker).</summary>
        public float SpeedScale => Mood == Mood.Sleepy ? _cfg.sleepySpeedScale : Mood == Mood.Curious || Mood == Mood.Happy ? _cfg.livelySpeedScale : 1f;

        /// <summary>Gesture size scale from mood.</summary>
        public float GestureScale => Mood == Mood.Sleepy || Mood == Mood.Lonely ? _cfg.subduedGestureScale : 1f;

        /// <summary>Advance the model.</summary>
        public void Tick(float now, float dt, Inputs i)
        {
            float battery = Clamp(i.BatteryPercent / 100f);
            _rest = Clamp(_rest + (i.Resting ? _cfg.energyRestGain : i.Moving ? -_cfg.energyActivityCost : 0f) * dt);
            Energy = Clamp(_cfg.energyBatteryWeight * battery + (1f - _cfg.energyBatteryWeight) * _rest);
            if (i.Exploring) Curiosity = Clamp(Curiosity - _cfg.curiositySpendExploring * dt);
            else if (i.Idle || i.Resting) Curiosity = Clamp(Curiosity + _cfg.curiosityGainIdle * dt);
            Social = Clamp(Social - _cfg.socialDecay * dt);

            var m = Derive(i);
            if (m != Mood) { var old = Mood; Mood = m; Changed?.Invoke(old, m); }

            if (now >= _nextSample)
            {
                _nextSample = now + _cfg.moodSampleInterval;
                _history.Add(new Sample { Time = now, Energy = Energy, Curiosity = Curiosity, Social = Social, Mood = Mood });
                if (_history.Count > _cfg.moodHistoryLength) _history.RemoveAt(0);
            }
        }

        Mood Derive(Inputs i)
        {
            if (i.Focusing) return Mood.Focused;
            if (i.Charging && i.BatteryPercent < _cfg.chargingMoodBelow) return Mood.Charging;
            if (Energy < _cfg.napEnergy + _cfg.sleepyMargin) return Mood.Sleepy;
            if (Social < _cfg.seekAttentionSocial) return Mood.Lonely;
            if (Curiosity > _cfg.exploreCuriosity) return Mood.Curious;
            return Mood.Happy;
        }

        /// <summary>One number for memory: −1 (sad) .. +1 (happy).</summary>
        public float Valence => Clamp(0.5f * (Energy + Social) + 0.25f * Curiosity) * 2f - 1f;

        static float Clamp(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
