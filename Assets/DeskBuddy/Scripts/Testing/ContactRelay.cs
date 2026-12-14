using UnityEngine;

namespace DeskBuddy.Testing
{
    /// <summary>Forwards a robot link's collisions to the <see cref="TruthProbe"/>.</summary>
    public class ContactRelay : MonoBehaviour
    {
        /// <summary>The probe to tell.</summary>
        public TruthProbe Probe;
        void OnCollisionEnter(Collision c) { if (Probe != null) Probe.Contact(c); }
        void OnCollisionStay(Collision c) { if (Probe != null) Probe.Contact(c); }
    }
}
