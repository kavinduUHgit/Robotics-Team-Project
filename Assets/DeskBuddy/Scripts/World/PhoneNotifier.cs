using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.World
{
    /// <summary>
    /// The phone prop: on a notification (N key → PHONE_RING event) it vibrates (a small shake)
    /// and its screen lights up. It lies face-down, so a small light under it also spills onto
    /// the desk around its edges. This is the *world*; the robot only learns that a
    /// notification arrived (as a real companion app would over Bluetooth), never its content.
    /// </summary>
    public class PhoneNotifier : ConfiguredBehaviour
    {
        [Tooltip("Screen renderer (emission while ringing).")] public Renderer screen;

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        Vector3 _rest;
        float _ringUntil;
        Light _glow;
        MaterialPropertyBlock _block;
        System.Random _rng;

        /// <summary>True while ringing.</summary>
        public bool Ringing => Time.time < _ringUntil;

        void Awake()
        {
            _rest = transform.localPosition;
            _block = new MaterialPropertyBlock();
            _rng = SimRandom.CreateStream("phone");
            var go = new GameObject("RingGlow");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * 0.004f;
            _glow = go.AddComponent<Light>();
            _glow.type = LightType.Point;
            _glow.range = 0.18f;
            _glow.color = Cfg.personality.phoneGlow;
            _glow.shadows = LightShadows.None;
            _glow.enabled = false;
        }

        void OnEnable() => EventBus.Published += OnEvent;

        void OnDisable() => EventBus.Published -= OnEvent;

        void OnEvent(RobotEvent e)
        {
            if (e.Code == "PHONE_RING") Ring();
        }

        /// <summary>Vibrate and light up for a few seconds.</summary>
        public void Ring() => _ringUntil = Time.time + Cfg.personality.phoneRingSeconds;

        void Update()
        {
            var p = Cfg.personality;
            bool ringing = Ringing;
            // Vibration comes in bursts, like a real phone: 0.4 s on, 0.2 s off.
            bool buzz = ringing && (Time.time % 0.6f) < 0.4f;
            transform.localPosition = buzz
                ? _rest + new Vector3((float)(_rng.NextDouble() - 0.5), 0f, (float)(_rng.NextDouble() - 0.5)) * (2f * p.phoneShake)
                : _rest;
            _glow.enabled = ringing;
            _glow.intensity = ringing ? p.phoneGlowIntensity * (0.7f + 0.3f * Mathf.Sin(Time.time * 12f)) : 0f;
            if (screen != null)
            {
                screen.GetPropertyBlock(_block);
                _block.SetColor(EmissionId, ringing ? p.phoneGlow * p.phoneGlowIntensity : Color.black);
                screen.SetPropertyBlock(_block);
            }
        }
    }
}
