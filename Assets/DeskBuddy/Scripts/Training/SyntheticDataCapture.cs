using System.Collections;
using DeskBuddy.Core;
using DeskBuddy.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeskBuddy.Training
{
    /// <summary>
    /// F6 in Play mode (or menu DeskBuddy/D3/Synthetic Data Capture in the editor): writes the domain-randomised
    /// detector dataset (spec 18.3) over several frames, then puts the desk back.
    /// </summary>
    public class SyntheticDataCapture : ConfiguredBehaviour
    {
        [Tooltip("Dataset settings.")] public SyntheticSettings settings = new SyntheticSettings();
        [Tooltip("Lighting presets (randomised).")] public LightingPresets lights;
        [Tooltip("Desk top height (m).")] public float deskTopY = 0.75f;
        [Tooltip("Images per frame (higher = faster, choppier).")] public int perFrame = 4;

        /// <summary>True while capturing.</summary>
        public bool Running { get; private set; }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && !Commands.InputGate.TextInputActive && kb.f6Key.wasPressedThisFrame && !Running) StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            Running = true;
            var cap = new SyntheticCapturer(settings, Cfg.nav.deskMin, Cfg.nav.deskMax, deskTopY, lights);
            Toasts.Show($"Synthetic capture: {settings.trainCount + settings.valCount} images…", ToastKind.Info);
            try
            {
                cap.WriteDataYaml();
                int total = settings.trainCount + settings.valCount;
                for (int i = 0; i < total; i++)
                {
                    cap.CaptureOne(i < settings.trainCount ? "train" : "val", i);
                    if (i % perFrame == perFrame - 1) yield return null;
                }
            }
            finally
            {
                cap.Dispose();
                Running = false;
            }
            EventBus.Publish(RobotEventType.System, "SYNTH", $"Synthetic data: {cap.Written} images, {cap.Boxes} boxes → {settings.outDir}");
            Toasts.Show($"Synthetic data done: {cap.Written} images, {cap.Boxes} boxes", ToastKind.Info);
        }
    }
}
