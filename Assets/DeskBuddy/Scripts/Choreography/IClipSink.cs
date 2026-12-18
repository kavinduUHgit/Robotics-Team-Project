using DeskBuddy.Face;
using DeskBuddy.Personality;
using UnityEngine;

namespace DeskBuddy.Choreography
{
    /// <summary>Where a playing clip's keys go (the FaceController implements it; tests use a recorder).</summary>
    public interface IClipSink
    {
        /// <summary>Set an emotion.</summary>
        void ClipEmotion(string emotion, float intensity);
        /// <summary>Show an overlay icon.</summary>
        void ClipOverlay(string icon, float seconds);
        /// <summary>Show a caption.</summary>
        void ClipCaption(string text, float seconds);
        /// <summary>Neck pose for this frame (relative = additive on attention).</summary>
        void ClipNeck(float pan, float tilt, bool relative);
        /// <summary>Trigger a body (or head) primitive.</summary>
        void ClipBody(string primitive);
        /// <summary>LED colour/pattern.</summary>
        void ClipLed(Color colour, LedPattern pattern);
        /// <summary>Sound cue.</summary>
        void ClipSound(Chirp chirp, float volume);
        /// <summary>Marker reached (sent back to the brain).</summary>
        void ClipMarker(string clip, string marker);
    }
}
