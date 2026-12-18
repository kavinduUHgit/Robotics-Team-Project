namespace DeskBuddy.Hardware
{
    /// <summary>
    /// One output of the head mics' sound-event classifier (a small on-device audio model, simulated): which kind of
    /// non-speech sound is playing and where from. Direction is relative to the head, with the two-mic front/back mirror.
    /// </summary>
    public struct SoundReading
    {
        /// <summary>Label of a phone ringtone.</summary>
        public const string Ringtone = "ringtone";

        /// <summary>A sound was classified this reading.</summary>
        public bool Active;
        /// <summary>Its class (e.g. <see cref="Ringtone"/>).</summary>
        public string Label;
        /// <summary>Front-half-plane direction relative to the head (deg, + = right).</summary>
        public float Theta;
        /// <summary>The mirrored direction behind (deg).</summary>
        public float Mirror;
        /// <summary>Classifier score × direction confidence for <see cref="Theta"/> (0-1).</summary>
        public float Confidence;
        /// <summary>Same for <see cref="Mirror"/> (0-1).</summary>
        public float MirrorConfidence;
        /// <summary>Sound level at the head (dB SPL).</summary>
        public float LevelDb;
    }
}
