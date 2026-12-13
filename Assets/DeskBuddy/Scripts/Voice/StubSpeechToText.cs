using System;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Voice
{
    /// <summary>
    /// Fallback when Whisper can't run: logs "voice unavailable" and returns nothing. The console
    /// (backtick) uses the same intent parser, so every command still works by typing.
    /// </summary>
    public class StubSpeechToText : ISpeechToText
    {
        readonly string _why;

        /// <param name="why">Why real speech recognition is unavailable.</param>
        public StubSpeechToText(string why) { _why = why; }

        /// <inheritdoc/>
        public string EngineName => "none";
        /// <inheritdoc/>
        public bool Available => false;
        /// <inheritdoc/>
        public bool Busy => false;
        /// <inheritdoc/>
        public string Status => "voice unavailable: " + _why;

        /// <inheritdoc/>
        public void Transcribe(float[] samples, Action<string> done)
        {
            Debug.LogWarning("[DeskBuddy] voice unavailable: " + _why + " (use the console: backtick)");
            done?.Invoke(null);
        }
    }
}
