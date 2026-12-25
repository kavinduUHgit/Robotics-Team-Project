using UnityEngine;
using UnityEngine.Rendering;

namespace DeskBuddy.EditorTools
{
    /// <summary>Small particle effects: steam from the coffee and dust in the sunbeam.</summary>
    public static class RealismEffects
    {
        static ParticleSystem System(Transform parent, string name, Vector3 pos, string material)
        {
            var go = DBGeo.Empty(name, parent, pos);
            var ps = go.AddComponent<ParticleSystem>();
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = RealismMaterials.Get(material);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        static Gradient Fade(float peak)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(peak, 0.25f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        /// <summary>Thin steam rising from hot coffee.</summary>
        public static void Steam(Transform parent, Vector3 pos)
        {
            var ps = System(parent, "Steam", pos, "Steam");
            ps.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3.4f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.022f, 0.04f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.032f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            m.maxParticles = 40;
            m.prewarm = true;
            var e = ps.emission; e.rateOverTime = 9f;
            var s = ps.shape; s.shapeType = ParticleSystemShapeType.Cone; s.angle = 6f; s.radius = 0.016f;
            var c = ps.colorOverLifetime; c.enabled = true; c.color = Fade(1f);
            var z = ps.sizeOverLifetime; z.enabled = true; z.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));
            var n = ps.noise; n.enabled = true; n.strength = 0.012f; n.frequency = 9f; n.scrollSpeed = 0.35f;
        }

        /// <summary>Dust motes hanging in the light from the window.</summary>
        public static void Dust(Transform parent, Vector3 pos, Vector3 size)
        {
            var ps = System(parent, "DustMotes", pos, "Dust");
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(8f, 14f);
            m.startSpeed = 0f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.0008f, 0.002f);
            m.maxParticles = 160;
            m.prewarm = true;
            var e = ps.emission; e.rateOverTime = 14f;
            var s = ps.shape; s.shapeType = ParticleSystemShapeType.Box; s.scale = size;
            var c = ps.colorOverLifetime; c.enabled = true; c.color = Fade(0.8f);
            var n = ps.noise; n.enabled = true; n.strength = 0.012f; n.frequency = 0.8f; n.scrollSpeed = 0.1f;
        }
    }
}
