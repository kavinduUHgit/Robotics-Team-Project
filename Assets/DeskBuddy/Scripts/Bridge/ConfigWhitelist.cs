namespace DeskBuddy.Bridge
{
    /// <summary>
    /// The only keys a brain may set with <c>config.set</c> (spec 11, safety rule 2). Safety settings (vetoes, cliff
    /// thresholds, servo limits, the watchdog, speed caps) are deliberately absent and can never be added here:
    /// <see cref="IsAllowed"/> also refuses any key that looks safety-related, as a second line of defence.
    /// </summary>
    public static class ConfigWhitelist
    {
        /// <summary>Allowed keys (mirrors percy.protocol.models.CONFIG_WHITELIST).</summary>
        public static readonly string[] Keys = { "volume", "colour_mode", "sim_time_scale", "privacy.camera", "privacy.mic", "privacy.memory", "ui.sensors" };

        static readonly string[] Forbidden = { "safety", "veto", "cliff", "watchdog", "servo", "limit", "estop", "speed", "heartbeat" };

        /// <summary>True only for a whitelisted, non-safety key.</summary>
        public static bool IsAllowed(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            string k = key.ToLowerInvariant();
            foreach (var f in Forbidden) if (k.Contains(f)) return false;
            foreach (var a in Keys) if (a == k) return true;
            return false;
        }
    }
}
