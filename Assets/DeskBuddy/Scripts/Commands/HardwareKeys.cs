using System;
using System.IO;
using DeskBuddy.Core;
using DeskBuddy.Hardware;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeskBuddy.Commands
{
    /// <summary>
    /// Hardware hotkeys (Appendix B): X = camera privacy shutter, P = take a photo. Offline, photos go to
    /// <c>Brain/data/photos/</c> (git-ignored); with the brain connected it stores them (P10).
    /// </summary>
    public class HardwareKeys : MonoBehaviour
    {
        [Tooltip("Hotkey registry.")] public KeyboardCommandSource keyboard;
        [Tooltip("The head camera.")] public RobotCamera robotCamera;
        [Tooltip("Folder for offline photos, relative to the project root.")] public string photoFolder = "Brain/data/photos";

        /// <summary>
        /// Set by the PBP bridge: returns true when the brain took the photo (online: countdown + QR gallery link), so the
        /// offline save is skipped. Reset on play (domain reload is off).
        /// </summary>
        public static System.Func<bool> PhotoRoute;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => PhotoRoute = null;

        /// <summary>Path of the last saved photo.</summary>
        public string LastPhotoPath { get; private set; }

        void Start()
        {
            if (keyboard == null || robotCamera == null) return;
            keyboard.Bind(Key.X, "camera privacy shutter", () => robotCamera.SetShutter(!robotCamera.ShutterClosed));
            keyboard.Bind(Key.P, "take a photo", TakePhoto);
        }

        /// <summary>Take a photo and save it (offline mode).</summary>
        public void TakePhoto()
        {
            if (PhotoRoute != null && PhotoRoute()) return;
            var tex = robotCamera.TakePhoto();
            if (tex == null)
            {
                EventBus.Publish(RobotEventType.Perception, "PHOTO", "No photo: the camera shutter is closed");
                return;
            }
            try
            {
                string dir = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", photoFolder);
                Directory.CreateDirectory(dir);
                LastPhotoPath = Path.Combine(dir, "photo_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".jpg");
                File.WriteAllBytes(LastPhotoPath, tex.EncodeToJPG(90));
                EventBus.Publish(RobotEventType.Perception, "PHOTO", "Photo saved: " + Path.GetFileName(LastPhotoPath));
            }
            finally { Destroy(tex); }
        }
    }
}
