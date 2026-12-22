using System.Globalization;
using System.Linq;
using DeskBuddy.Bridge.Protocol;
using DeskBuddy.Core;
using DeskBuddy.Face;
using DeskBuddy.Motion;
using DeskBuddy.Personality;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace DeskBuddy.Bridge
{
    /// <summary>PBP inbound: every brain request goes through the robot's normal, safety-checked paths.</summary>
    public partial class PbpBridge
    {
        readonly System.Collections.Generic.HashSet<string> _unknownLogged = new System.Collections.Generic.HashSet<string>();

        void OnReceived(PbpEnvelope e)
        {
            switch (e.T)
            {
                case "hello.ack":
                    var ack = PbpCodec.PayloadOf<PbpHelloAck>(e);
                    _helloAcked = ack.Accepted;
                    _lastHeartbeat = Time.time;
                    if (!ack.Accepted) Debug.LogWarning($"[PBP] brain refused hello: {ack.Reason}");
                    break;
                case "heartbeat":
                    var hb = PbpCodec.PayloadOf<PbpHeartbeat>(e);
                    _lastHeartbeat = Time.time;
                    if (!_helloAcked) _helloAcked = true;   // a brain that skipped the ack still counts once it beats
                    firmware?.BrainHeartbeat();               // the firmware watchdog (stops brain-owned motion if this stops)
                    _modules.Clear();
                    foreach (var kv in hb.Modules) _modules[kv.Key] = kv.Value;
                    break;
                case "action.request": OnActionRequest(PbpCodec.PayloadOf<PbpActionRequest>(e)); break;
                case "action.cancel":
                    var c = PbpCodec.PayloadOf<PbpActionCancel>(e);
                    if (actions != null && !actions.Cancel(c.ActionId))
                        client.Send(PbpCodec.Make("action.result", new PbpActionResult { ActionId = c.ActionId, Status = "failed", Detail = "unknown or finished" }, SimMs));
                    break;
                case "face": OnFace(PbpCodec.PayloadOf<PbpFace>(e)); break;
                case "led": OnLed(PbpCodec.PayloadOf<PbpLed>(e)); break;
                case "headlights": ledBar?.SetHeadlights(Mathf.Clamp01((float)PbpCodec.PayloadOf<PbpHeadlights>(e).Level)); break;
                case "sim.world": OnSimWorld(PbpCodec.PayloadOf<PbpSimWorld>(e)); break;
                case "speak.stop": StopSpeech(true); break;
                case "sound": OnSound(PbpCodec.PayloadOf<PbpSound>(e)); break;
                case "subscribe": OnSubscribe(PbpCodec.PayloadOf<PbpSubscribe>(e)); break;
                case "photo.request": OnPhotoRequest(PbpCodec.PayloadOf<PbpPhotoRequest>(e)); break;
                case "mood.nudge": OnMoodNudge(PbpCodec.PayloadOf<PbpMoodNudge>(e)); break;
                case "config.set": OnConfigSet(PbpCodec.PayloadOf<PbpConfigSet>(e)); break;
                case "ui": OnUi(PbpCodec.PayloadOf<PbpUi>(e)); break;
                case "vision.results": OnVision(PbpCodec.PayloadOf<PbpVisionResults>(e)); break;
                default:
                    if (_unknownLogged.Add(e.T)) Debug.Log($"[PBP] ignoring unknown message type '{e.T}'");
                    break;
            }
        }

        /// <summary>Simulation only: the world changes (a phone rings); nothing here touches the robot itself.</summary>
        void OnSimWorld(PbpSimWorld w)
        {
            var phone = DeskBuddy.World.PhoneNotifier.Active;
            if (phone == null) { Debug.Log("[PBP] sim.world: no phone in this scene"); return; }
            if (w.Event == "phone_ring") phone.Ring((float)w.Seconds);
            else if (w.Event == "phone_silence") phone.Silence();
        }

        void OnReceivedBinary(PbpEnvelope h, byte[] data)
        {
            if (h.T == "speak") OnSpeak(PbpCodec.PayloadOf<PbpSpeakHeader>(h), data);
            else if (_unknownLogged.Add(h.T)) Debug.Log($"[PBP] ignoring binary '{h.T}'");
        }

        // ------------------------------------------------------------------ actions
        void OnActionRequest(PbpActionRequest r)
        {
            if (actions == null) { Reject(r.ActionId, "no action server"); return; }
            // Remote drive (F43): repeating the same drive_velocity id refreshes its deadman instead of pre-empting.
            if (r.Type == "drive_velocity" && actions.CurrentMotion != null && actions.CurrentMotion.Id == r.ActionId && !actions.CurrentMotion.Done)
            {
                float lin = r.Args?["linear"]?.Value<float>() ?? 0f, ang = r.Args?["angular"]?.Value<float>() ?? 0f;
                actions.RefreshVelocity(r.ActionId, lin, ang);
                return;
            }
            var a = RobotAction.Make(r.Type, Mathf.Clamp(r.Priority, 0, 100));
            a.Id = string.IsNullOrEmpty(r.ActionId) ? a.Id : r.ActionId;
            a.TimeoutS = (float)r.TimeoutS;
            a.FromBrain = true;
            if (r.Args != null)
                foreach (var p in r.Args.Properties())
                    a.With(p.Name, p.Value.Type == JTokenType.Float || p.Value.Type == JTokenType.Integer
                        ? ((double)p.Value).ToString(CultureInfo.InvariantCulture) : p.Value.ToString());
            // The action server applies its own checks; motion still passes the arbiter, the SafetyVeto and the watchdog.
            if (!actions.Submit(a, out string error)) Reject(a.Id, error);
        }

        void Reject(string id, string why) =>
            client?.Send(PbpCodec.Make("action.result", new PbpActionResult { ActionId = id, Status = "rejected", Detail = why ?? "" }, SimMs));

        // ------------------------------------------------------------------ face, LEDs, sounds
        void OnFace(PbpFace f)
        {
            if (face == null) return;
            switch (f.Op)
            {
                case "emotion": face.SetEmotion(f.Name, (float)(f.Intensity ?? 1.0), (float)(f.DurationS ?? 0.0)); break;
                case "clip": face.PlayClip(f.Name); break;
                case "mode": face.SetMode(f.Mode ?? f.Name ?? "eyes", f.Args ?? f.Text ?? ""); break;
                case "overlay": face.ShowOverlay(f.Name, (float)(f.Seconds ?? 2.0)); break;
                case "caption": face.Caption(f.Text ?? "", (float)(f.Seconds ?? 3.0)); break;
                case "gaze":
                    if (f.Gaze == null || f.Gaze.Count < 2) face.SetGaze(null);
                    else face.SetGaze(new Vector2((float)f.Gaze[0], (float)f.Gaze[1]));
                    break;
            }
        }

        void OnLed(PbpLed l)
        {
            if (face == null) return;
            ColorUtility.TryParseHtmlString(l.Colour ?? "#33aaff", out var c);
            c *= Mathf.Clamp01((float)l.Brightness);
            var p = l.Pattern == "solid" ? LedPattern.Solid : l.Pattern == "breathe" ? LedPattern.Breathe : l.Pattern == "chase" || l.Pattern == "progress" ? LedPattern.Chase
                : l.Pattern == "rainbow" ? LedPattern.Sparkle : LedPattern.Off;
            face.OverrideLeds(c, p, (float)l.Seconds);
        }

        void OnSound(PbpSound s)
        {
            if (chirps == null) return;
            if (System.Enum.TryParse(s.Name, true, out Chirp ch)) chirps.Play(ch, Mathf.Clamp01((float)s.Volume));
        }

        void OnMoodNudge(PbpMoodNudge n)
        {
            var mood = brain != null && brain.Ready ? brain.BlackBoard.Mood : null;
            if (mood == null) return;
            // Bounded nudges only; energy is battery-driven and stays the robot's own.
            mood.Curiosity = Mathf.Clamp01(mood.Curiosity + Mathf.Clamp((float)n.Curiosity, -0.2f, 0.2f));
            mood.Social = Mathf.Clamp01(mood.Social + Mathf.Clamp((float)n.Social, -0.2f, 0.2f));
        }

        /// <summary>The web panel asked to show or hide the sensor view on this screen.</summary>
        public event System.Action<bool> SensorViewRequested;

        void OnConfigSet(PbpConfigSet c)
        {
            if (!ConfigWhitelist.IsAllowed(c.Key))
            {
                Debug.LogWarning($"[PBP] config.set '{c.Key}' refused (not whitelisted; safety settings are never settable)");
                SendEvent("veto", "config.set refused", new JObject { ["key"] = c.Key });
                return;
            }
            switch (c.Key.ToLowerInvariant())
            {
                case "volume": AudioListener.volume = Mathf.Clamp01(c.Value.Value<float>()); break;
                case "sim_time_scale": Time.timeScale = Mathf.Clamp(c.Value.Value<float>(), 0.1f, 4f); break;
                case "privacy.camera": robotCamera?.SetShutter(c.Value.Value<bool>()); break;
                case "privacy.mic": if (mics != null) mics.Muted = c.Value.Value<bool>(); break;
                case "ui.sensors": SensorViewRequested?.Invoke(c.Value.Value<bool>()); break;   // display only
                default: break;   // colour_mode, privacy.memory: brain-side settings, acknowledged
            }
        }

        void OnUi(PbpUi u)
        {
            if (u.Kind == "toast" && u.Toast != null) Toasts.Show(u.Toast.Text);
            else if (u.Kind == "panel" && u.Panel != null) Panel = u.Panel;
        }

        void OnVision(PbpVisionResults v)
        {
            LastVision = v;
            LastVisionAt = Time.time;
            // Webcam mode: the real user's head drives the avatar (world side, never robot logic).
            if (v.Source == "webcam" && v.UserHead != null && v.UserHead.Count >= 2 && avatar != null)
                avatar.WebcamHeadOffset = new Vector2((float)v.UserHead[0] * 0.12f, (float)v.UserHead[1] * 0.06f);
            if (attention == null) return;
            var faceDet = v.Detections.Where(d => d.Label == "face" && d.Az.HasValue).OrderByDescending(d => d.Conf).FirstOrDefault();
            _lastFace = faceDet;
            _lastFaceTime = Time.time;
            if (attention.FaceSource == null) attention.FaceSource = BrainFace;
        }

        PbpDetection _lastFace;
        float _lastFaceTime = -10f;

        /// <summary>Vision from the brain as an attention source (face bearing in head-camera degrees).</summary>
        Attention.AttentionCandidate? BrainFace()
        {
            if (_lastFace == null || Time.time - _lastFaceTime > 0.5f || !BrainOnline) return null;
            float pan = (float)_lastFace.Az.Value + (neck != null ? neck.Pan.CommandedAngle : 0f);
            float tilt = (float)(_lastFace.El ?? 0.0) + (neck != null ? neck.Tilt.CommandedAngle : 0f);
            return new Attention.AttentionCandidate { Name = _lastFace.Name ?? "face", Pan = pan, Tilt = tilt, Score = 0.8f * (float)_lastFace.Conf };
        }
    }
}
