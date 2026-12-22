using System.Collections;
using DeskBuddy.Bridge.Protocol;
using UnityEngine;

namespace DeskBuddy.Bridge
{
    /// <summary>PBP media: TTS playback (speak / speak.state), the camera stream (subscribe → frame) and photos.</summary>
    public partial class PbpBridge
    {
        [Tooltip("Frame JPEG quality.")] public int frameQuality = 80;
        [Tooltip("Photo JPEG quality.")] public int photoQuality = 92;
        [Tooltip("Hard cap on the frame rate (spec: ≤ 15 fps).")] public float maxFps = 15f;

        string _utterance;
        bool _speaking, _subscribed, _faceSubscribed;
        float _nextFrame, _fps = 5f, _nextFace, _faceFps = 5f;
        long _faceSeq;
        Texture2D _faceTex;
        Color32[] _facePixels;
        int _w = 640, _h = 480;
        long _frameSeq;
        RenderTexture _scaled;
        Texture2D _readback;

        // ------------------------------------------------------------------ speech
        void OnSpeak(PbpSpeakHeader h, byte[] wav)
        {
            if (speaker == null) return;
            var clip = WavCodec.ToClip(wav, h.UtteranceId);
            if (clip == null) { Debug.LogWarning("[PBP] speak: unsupported WAV (PCM16 only)"); return; }
            StopSpeech(true);
            _utterance = h.UtteranceId;
            _speaking = true;
            speaker.Play(clip);
            if (!string.IsNullOrEmpty(h.Emotion) && h.Emotion != "neutral") face?.SetEmotion(h.Emotion, 0.7f, clip.length);
            client?.Send(PbpCodec.Make("speak.state", new PbpSpeakState { UtteranceId = h.UtteranceId, State = "started" }, SimMs));
        }

        void UpdateSpeech()
        {
            PollStateEvents();
            if (!_speaking || speaker == null || speaker.Playing) return;
            _speaking = false;
            client?.Send(PbpCodec.Make("speak.state", new PbpSpeakState { UtteranceId = _utterance, State = "finished" }, SimMs));
        }

        void StopSpeech(bool interrupted)
        {
            if (!_speaking) return;
            _speaking = false;
            speaker?.Stop();
            client?.Send(PbpCodec.Make("speak.state", new PbpSpeakState { UtteranceId = _utterance, State = interrupted ? "interrupted" : "finished" }, SimMs));
        }

        // ------------------------------------------------------------------ camera
        void OnSubscribe(PbpSubscribe s)
        {
            // Subscriptions are per stream: the face mirror (dashboard) and the camera (vision) are independent.
            if (s.Stream == "face") { _faceSubscribed = s.Enabled; _faceFps = Mathf.Clamp((float)s.Fps, 0.5f, maxFps); return; }
            if (s.Stream != "robotcam") return;
            _subscribed = s.Enabled;
            _fps = Mathf.Clamp((float)s.Fps, 0.5f, maxFps);
            _w = Mathf.Clamp(s.W, 64, 1280);
            _h = Mathf.Clamp(s.H, 48, 960);
        }

        void UpdateStreams()
        {
            UpdateFaceStream();
            if (!_subscribed || robotCamera == null || robotCamera.stream == null || robotCamera.ShutterClosed) return;
            if (Time.time < _nextFrame) return;
            _nextFrame = Time.time + 1f / _fps;
            var jpg = Grab(robotCamera.stream, _w, _h, frameQuality);
            if (jpg == null) return;
            var header = new PbpFrameHeader
            {
                W = _w, H = _h, Seq = ++_frameSeq, Ts = SimMs, Q = frameQuality,
                Neck = new PbpNeck { PanCmd = neck != null ? neck.Pan.CommandedAngle : 0, TiltCmd = neck != null ? neck.Tilt.CommandedAngle : 0 },
            };
            client.SendBinary(PbpCodec.Make("frame", header, SimMs), jpg);
        }

        /// <summary>OLED mirror as greyscale PNG (128×64) for the dashboard, from the panel's own frame buffer.</summary>
        void UpdateFaceStream()
        {
            var oled = face != null ? face.oled : null;
            if (!_faceSubscribed || oled == null || oled.Pixels == null || Time.time < _nextFace) return;
            _nextFace = Time.time + 1f / _faceFps;
            int w = oled.Width, h = oled.Height;
            if (_faceTex == null || _faceTex.width != w || _faceTex.height != h)
            {
                _faceTex = new Texture2D(w, h, TextureFormat.RGB24, false);
                _facePixels = new Color32[w * h];
            }
            // The panel's buffer starts at the top row, textures at the bottom one.
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    byte v = oled.Pixels[y * w + x];
                    _facePixels[(h - 1 - y) * w + x] = new Color32(v, v, v, 255);
                }
            _faceTex.SetPixels32(_facePixels);
            var header = new PbpFrameHeader { Stream = "face", W = w, H = h, Seq = ++_faceSeq, Ts = SimMs, Q = 100, Format = "png" };
            client.SendBinary(PbpCodec.Make("frame", header, SimMs), _faceTex.EncodeToPNG());
        }

        byte[] Grab(Texture src, int w, int h, int quality)
        {
            if (_scaled == null || _scaled.width != w || _scaled.height != h)
            {
                if (_scaled != null) _scaled.Release();
                _scaled = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32);
                _readback = new Texture2D(w, h, TextureFormat.RGB24, false);
            }
            Graphics.Blit(src, _scaled);
            var prev = RenderTexture.active;
            RenderTexture.active = _scaled;
            _readback.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            _readback.Apply(false);
            RenderTexture.active = prev;
            return _readback.EncodeToJPG(quality);
        }

        void OnPhotoRequest(PbpPhotoRequest r) => StartCoroutine(Photo(r));

        IEnumerator Photo(PbpPhotoRequest r)
        {
            if (r.CountdownS > 0.05)
            {
                face?.SetMode("photo_countdown", ((int)System.Math.Ceiling(r.CountdownS)).ToString());
                yield return new WaitForSeconds((float)r.CountdownS);
            }
            if (r.Flash) ledBar?.SetHeadlights(1f);
            yield return new WaitForEndOfFrame();
            Texture2D tex = r.Res == "full" && robotCamera != null ? robotCamera.TakePhoto() : null;
            byte[] jpg = null;
            int w = 0, h = 0;
            if (tex != null) { jpg = tex.EncodeToJPG(photoQuality); w = tex.width; h = tex.height; Destroy(tex); }
            else if (robotCamera != null && robotCamera.stream != null && !robotCamera.ShutterClosed) { w = _w; h = _h; jpg = Grab(robotCamera.stream, w, h, photoQuality); }
            if (r.Flash) ledBar?.SetHeadlights(0f);
            if (r.CountdownS > 0.05) face?.SetMode("eyes");
            if (jpg == null) { SendEvent("fault", "photo failed (shutter closed or camera down)"); yield break; }
            face?.PlayClip("photo_snap");
            client?.SendBinary(PbpCodec.Make("photo", new PbpPhotoHeader { RequestId = r.RequestId, W = w, H = h, Q = photoQuality }, SimMs), jpg);
        }

        void OnDestroy()
        {
            if (_scaled != null) _scaled.Release();
        }
    }
}
