using System;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Hardware
{
    /// <summary>
    /// Pi Camera Module 3 at Mount_Camera (spec 6.11). Renders the 640×480 stream at the Pi's frame rate (8 fps, not
    /// every Unity frame) with light sensor noise, and 1640×1232 photos on demand. The privacy shutter blacks the
    /// stream out and refuses photos.
    /// </summary>
    public class RobotCamera : DeviceBehaviour
    {
        [Tooltip("The head camera.")] public Camera cam;
        [Tooltip("Stream target (RT_RobotCam, 640×480).")] public RenderTexture stream;
        [Tooltip("Noise blit material (Hidden/DeskBuddy/CameraNoise). Optional.")] public Material noise;
        [Tooltip("Render every Unity frame instead of at the stream rate (smoother robot-cam view).")] public bool renderEveryFrame;

        float _accum;
        RenderTexture _scratch;

        /// <inheritdoc/>
        protected override string DefaultId => "camera";

        /// <summary>Privacy shutter closed: no image at all.</summary>
        public bool ShutterClosed { get; private set; }

        /// <summary>Stream frames rendered.</summary>
        public long FrameCount { get; private set; }

        /// <summary>Raised when the shutter opens or closes.</summary>
        public event Action<bool> ShutterChanged;

        /// <summary>Raised with each photo taken.</summary>
        public event Action<Texture2D> PhotoTaken;

        /// <inheritdoc/>
        protected override void Awake()
        {
            base.Awake();
            // Work on a copy: setting the seed on the shared asset rewrote M_CameraNoise.mat on every Play.
            if (noise != null) noise = new Material(noise) { name = noise.name + " (runtime)" };
            if (cam == null) cam = GetComponentInChildren<Camera>();
            if (cam != null && stream != null)
            {
                cam.targetTexture = stream;
                cam.enabled = false;   // rendered on our schedule
            }
        }

        void OnDestroy()
        {
            if (_scratch != null) _scratch.Release();
            if (noise != null) Destroy(noise);
        }

        void LateUpdate()
        {
            if (cam == null || stream == null) return;
            if (ShutterClosed || Health == DeviceHealth.Failed) return;
            _accum += Time.deltaTime;
            if (!renderEveryFrame && _accum < 1f / Hw.camera.streamFps) return;
            _accum = 0f;
            RenderInto(stream);
            FrameCount++;
        }

        void RenderInto(RenderTexture target)
        {
            cam.targetTexture = target;
            cam.Render();
            cam.targetTexture = stream;
            if (noise == null) return;
            if (_scratch == null || _scratch.width != target.width || _scratch.height != target.height)
            {
                if (_scratch != null) _scratch.Release();
                _scratch = new RenderTexture(target.width, target.height, 0, target.format) { name = "RobotCam noise scratch" };
            }
            noise.SetFloat("_Seed", Rng.Next(0, 1000));
            Graphics.Blit(target, _scratch, noise);
            Graphics.Blit(_scratch, target);
        }

        /// <summary>Open or close the privacy shutter.</summary>
        public void SetShutter(bool closed)
        {
            if (closed == ShutterClosed) return;
            ShutterClosed = closed;
            if (closed && stream != null) Clear(stream);
            ShutterChanged?.Invoke(closed);
            EventBus.Publish(RobotEventType.System, "CAMERA", closed ? "Camera shutter closed" : "Camera shutter open");
        }

        /// <summary>Take a full-resolution photo. Null while the shutter is closed or the camera has failed.</summary>
        public Texture2D TakePhoto()
        {
            if (ShutterClosed || Health == DeviceHealth.Failed || cam == null) return null;
            var size = Hw.camera.photo;
            var rt = RenderTexture.GetTemporary(size.x, size.y, 24, RenderTextureFormat.ARGB32);
            RenderInto(rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(size.x, size.y, TextureFormat.RGB24, false) { name = "Photo " + DateTime.Now.ToString("HHmmss") };
            tex.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            PhotoTaken?.Invoke(tex);
            EventBus.Publish(RobotEventType.Perception, "PHOTO", $"Photo taken ({size.x}×{size.y})");
            return tex;
        }

        static void Clear(RenderTexture rt)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            GL.Clear(true, true, Color.black);
            RenderTexture.active = prev;
        }

        void OnDrawGizmosSelected()
        {
            if (cam == null) return;
            Gizmos.color = ShutterClosed ? Color.red : Color.white;
            Gizmos.matrix = cam.transform.localToWorldMatrix;
            Gizmos.DrawFrustum(Vector3.zero, cam.fieldOfView, 0.5f, cam.nearClipPlane, cam.aspect);
            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
