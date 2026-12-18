namespace DeskBuddy.UI.V2
{
    /// <summary>Control panel modes, cycled with Tab: Full → Debug → Minimal → Off.</summary>
    public enum PanelMode
    {
        /// <summary>All panels.</summary>
        Full,
        /// <summary>All panels plus debug detail (4× face mirror, true pose on the minimap, latency numbers).</summary>
        Debug,
        /// <summary>Top bar only.</summary>
        Minimal,
        /// <summary>Nothing (clean view for recording).</summary>
        Off,
        /// <summary>Slim HUD: status card + action dock; the web control panel does the rest (default).</summary>
        Hud
    }
}
