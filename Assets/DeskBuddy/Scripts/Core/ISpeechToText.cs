using System;

namespace DeskBuddy.Core
{
    /// <summary>
    /// Speech-to-text engine: 16 kHz mono samples in, text out (asynchronously, so the
    /// simulation never freezes while it thinks).
    /// </summary>
    public interface ISpeechToText
    {
        /// <summary>Engine name for the HUD.</summary>
        string EngineName { get; }

        /// <summary>True if the engine loaded and can transcribe.</summary>
        bool Available { get; }

        /// <summary>True while a transcription is running.</summary>
        bool Busy { get; }

        /// <summary>Why it is unavailable, or its current state.</summary>
        string Status { get; }

        /// <summary>Transcribe 16 kHz mono audio. <paramref name="done"/> gets the text (null on failure).</summary>
        void Transcribe(float[] samples, Action<string> done);
    }
}
