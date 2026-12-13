namespace DeskBuddy.Behaviours
{
    /// <summary>States of the IR dock-homing state machine.</summary>
    public enum DockState
    {
        /// <summary>Rotate and scan for the beacon (full turn, or a local sweep).</summary>
        Search,
        /// <summary>Turn back to the strongest reading.</summary>
        FaceBeacon,
        /// <summary>No beam: drive towards the remembered dock approach point.</summary>
        Seek,
        /// <summary>Weak beam (far away): drive towards the strongest reading, then scan again.</summary>
        HomeIn,
        /// <summary>Only LEFT or only RIGHT seen: cross over into the centre band.</summary>
        Align,
        /// <summary>In the centre band: drive in, steering on the codes, slowing in the near field.</summary>
        Approach,
        /// <summary>No contact in time: reverse and try again.</summary>
        Backoff,
        /// <summary>Contacts touch: stop and let the charger start.</summary>
        Contact
    }
}
