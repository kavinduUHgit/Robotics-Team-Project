using UnityEngine;

namespace DeskBuddy.Core
{
    /// <summary>
    /// Base class for DeskBuddy components that read the config. The installer fills in the
    /// reference; if it is missing the bootstrap's config (or in-memory defaults) is used.
    /// </summary>
    public abstract class ConfiguredBehaviour : MonoBehaviour
    {
        [Tooltip("DeskBuddyConfig asset. Leave empty to use the one on Systems/DeskBuddyBootstrap.")]
        public DeskBuddyConfig config;

        /// <summary>The config to use (never null).</summary>
        protected DeskBuddyConfig Cfg
        {
            get
            {
                if (config == null) config = DeskBuddyBootstrap.Active;
                return config;
            }
        }
    }
}
