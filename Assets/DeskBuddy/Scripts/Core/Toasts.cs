using System;
using UnityEngine;

namespace DeskBuddy.Core
{
    /// <summary>Kinds of toast (sets the colour and the chirp that goes with it).</summary>
    public enum ToastKind
    {
        /// <summary>Plain information.</summary>
        Info,
        /// <summary>Good news ("Found your phone!").</summary>
        Success,
        /// <summary>Attention ("Break time!", "Your phone is ringing").</summary>
        Alert,
        /// <summary>Refused or not understood.</summary>
        Refused
    }

    /// <summary>
    /// Short on-screen messages for the user (the robot has no screen; on the real system these
    /// would appear in the companion app). Anyone can raise one; the HUD's ToastPanel shows them.
    /// </summary>
    public static class Toasts
    {
        /// <summary>Raised for every toast: (message, kind).</summary>
        public static event Action<string, ToastKind> Shown;

        /// <summary>Show a toast.</summary>
        public static void Show(string message, ToastKind kind = ToastKind.Info) => Shown?.Invoke(message, kind);

        // Domain reload is disabled, so reset statics on entering Play mode.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Shown = null;
    }
}
