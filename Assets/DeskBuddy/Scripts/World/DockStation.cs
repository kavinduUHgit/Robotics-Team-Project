using System.Collections.Generic;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.World
{
    /// <summary>
    /// The charging dock. It works out whether the robot's charge pads touch the dock's copper
    /// contacts (the robot's firmware sees this as "charge voltage present") and lights the
    /// dock's green LED while charging.
    /// </summary>
    /// <remarks>Uses ground truth (positions): it is the physics of the electrical contacts.</remarks>
    public class DockStation : MonoBehaviour
    {
        static readonly List<DockStation> s_all = new List<DockStation>();

        /// <summary>All docks in the scene.</summary>
        public static IReadOnlyList<DockStation> All => s_all;

        [Tooltip("Left copper contact.")] public Transform contactLeft;
        [Tooltip("Right copper contact.")] public Transform contactRight;
        [Tooltip("Trigger volume over the contacts.")] public Collider dockTrigger;
        [Tooltip("Object switched on while charging (the LED's glow).")] public GameObject chargeGlow;
        [Tooltip("Renderer of the charge LED (its emission is changed).")] public Renderer chargeLed;

        [Header("Contact tolerance (m, dock frame)")]
        [Tooltip("How far sideways the pads may be from the contacts' centre.")] public float lateralTolerance = 0.014f;
        [Tooltip("How far forward/back the pads may be.")] public float longitudinalTolerance = 0.014f;
        [Tooltip("How high above the contacts the pads may be.")] public float heightTolerance = 0.02f;

        /// <summary>True while a robot is charging here.</summary>
        public bool IsCharging { get; private set; }

        MaterialPropertyBlock _mpb;

        void OnEnable() { if (!s_all.Contains(this)) s_all.Add(this); }
        void OnDisable() => s_all.Remove(this);

        /// <summary>Contact centre in world space.</summary>
        public Vector3 ContactCentre =>
            contactLeft && contactRight ? (contactLeft.position + contactRight.position) * 0.5f : transform.position;

        /// <summary>True if a robot charge pad at this world position touches the contacts.</summary>
        public bool PadsTouchContacts(Vector3 padWorld)
        {
            Vector3 local = transform.InverseTransformPoint(padWorld);
            Vector3 centre = transform.InverseTransformPoint(ContactCentre);
            bool inTrigger = dockTrigger == null || dockTrigger.bounds.Contains(padWorld) ||
                             dockTrigger.bounds.SqrDistance(padWorld) < 0.0001f;
            return inTrigger &&
                   Mathf.Abs(local.x - centre.x) <= lateralTolerance &&
                   Mathf.Abs(local.z - centre.z) <= longitudinalTolerance &&
                   local.y - centre.y <= heightTolerance && local.y - centre.y >= -0.01f;
        }

        /// <summary>Switch the charge LED (called by the robot's firmware via the contacts).</summary>
        public void SetCharging(bool charging)
        {
            if (charging == IsCharging) return;
            IsCharging = charging;
            if (chargeGlow != null) chargeGlow.SetActive(charging);
            if (chargeLed != null)
            {
                _mpb ??= new MaterialPropertyBlock();
                chargeLed.GetPropertyBlock(_mpb);
                _mpb.SetColor("_EmissionColor", charging ? new Color(0.1f, 2.5f, 0.3f) : new Color(0.02f, 0.08f, 0.02f));
                chargeLed.SetPropertyBlock(_mpb);
            }
        }

        /// <summary>Find the dock whose contacts the pads touch (null if none).</summary>
        public static DockStation FindTouching(Vector3 padWorld)
        {
            foreach (var d in s_all)
                if (d.PadsTouchContacts(padWorld)) return d;
            return null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_all.Clear();
    }
}
