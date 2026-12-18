using System.Collections.Generic;
using System.Linq;
using DeskBuddy.Attention;
using DeskBuddy.Brain;
using DeskBuddy.Bridge.Protocol;
using DeskBuddy.Core;
using DeskBuddy.Face;
using DeskBuddy.Firmware;
using DeskBuddy.Hardware;
using DeskBuddy.Motion;
using DeskBuddy.Personality;
using DeskBuddy.World;
using UnityEngine;

namespace DeskBuddy.Bridge
{
    /// <summary>
    /// The Unity side of PBP v1 (spec 11): says hello, streams telemetry and sensors at 10 Hz, forwards events and
    /// action feedback, and carries out the brain's requests through the same paths as everything else (ActionServer,
    /// FaceController, LedBar, speaker, camera). The brain is optional: while it is away (no link, or no heartbeat
    /// for <see cref="heartbeatTimeout"/>) the robot is in Offline mode, brain actions are cancelled and the firmware
    /// watchdog stops any motion it owned. Nothing here can reach the SafetyVeto, the cliff veto, servo limits or the
    /// watchdog settings (safety rule 2; see <see cref="ConfigWhitelist"/>).
    /// </summary>
    public partial class PbpBridge : MonoBehaviour
    {
        public PbpClient client;
        public RobotBrain brain;
        public FirmwareLoop firmware;
        public ActionServer actions;
        public FaceController face;
        public AttentionManager attention;
        public LookAtController lookAt;
        public NeckServos neck;
        public LedBar ledBar;
        public SpeakerDevice speaker;
        public ChirpSynth chirps;
        public RobotCamera robotCamera;
        public MicArray mics;
        public TouchPads touch;
        public ImuIcm42688 imu;
        public IrProximity irLeft, irRight;
        public Tof8x8 tof;
        public ThermalDevice thermal;
        public RoomEnvironment room;
        [Tooltip("The simulated user (webcam mode moves its head).")] public UserAvatar avatar;
        [Tooltip("Telemetry and sensors rate (Hz).")] public float telemetryHz = 10f;
        [Tooltip("Offline if no heartbeat for this long (s).")] public float heartbeatTimeout = 1f;
        [Tooltip("Robot name in hello.")] public string robotName = "perceptbot-d3";
        [Tooltip("LAN token (empty on localhost).")] public string token = "";

        /// <summary>The brain is connected and its heartbeat is fresh.</summary>
        public bool BrainOnline => client != null && client.Connected && _helloAcked && Time.time - _lastHeartbeat < heartbeatTimeout;
        /// <summary>Latest module states reported by the brain (stt, llm, vision...).</summary>
        public IReadOnlyDictionary<string, string> BrainModules => _modules;
        /// <summary>Latest panel data from the brain (timers, transcript, latency...).</summary>
        public PbpPanel Panel { get; private set; }
        /// <summary>The WebSocket is connected (the heartbeat may still be stale).</summary>
        public bool Linked => client != null && client.Connected;
        /// <summary>Milliseconds since the last brain heartbeat (link health in the panel).</summary>
        public float HeartbeatAgeMs => (Time.time - _lastHeartbeat) * 1000f;
        /// <summary>The brain is subscribed to the robot camera.</summary>
        public bool Streaming => _subscribed;
        /// <summary>Latest vision results from the brain (boxes for the camera panel).</summary>
        public PbpVisionResults LastVision { get; private set; }
        /// <summary>Time (s) the last vision results arrived.</summary>
        public float LastVisionAt { get; private set; } = -100f;
        /// <summary>Brain went on/offline.</summary>
        public event System.Action<bool> OnlineChanged;

        float _lastHeartbeat = -100f, _nextTelemetry;
        bool _helloAcked, _wasOnline;
        readonly Dictionary<string, string> _modules = new Dictionary<string, string>();
        static long SimMs => (long)(Time.timeAsDouble * 1000.0);

        void OnEnable()
        {
            if (client == null) client = GetComponent<PbpClient>();
            if (client != null)
            {
                client.Opened += SendHello;
                client.Closed += OnClosed;
                client.Received += OnReceived;
                client.ReceivedBinary += OnReceivedBinary;
            }
            HookEvents(true);
            HookKeys();
            ConsoleCommands.Register("pbp", RunConsole);
        }

        void OnDisable()
        {
            if (client != null)
            {
                client.Opened -= SendHello;
                client.Closed -= OnClosed;
                client.Received -= OnReceived;
                client.ReceivedBinary -= OnReceivedBinary;
            }
            HookEvents(false);
        }

        void Update()
        {
            bool online = BrainOnline;
            if (online != _wasOnline)
            {
                _wasOnline = online;
                if (!online) GoOffline(client != null && client.Connected ? "brain heartbeat lost" : "brain disconnected");
                else Toasts.Show("Brain online");
                if (face != null && !online && client != null && !client.Connected) face.ShowOverlay("wifi_off", 2f);
                OnlineChanged?.Invoke(online);
            }
            if (client == null || !client.Connected) return;
            if (Time.time >= _nextTelemetry)
            {
                _nextTelemetry = Time.time + 1f / Mathf.Max(1f, telemetryHz);
                client.Send(PbpCodec.Make("telemetry", BuildTelemetry(), SimMs));
                client.Send(PbpCodec.Make("sensors", BuildSensors(), SimMs));
            }
            UpdateStreams();
            UpdateKeys();
            UpdateSpeech();
            UpdateVoiceInput();
        }

        void SendHello()
        {
            _helloAcked = false;
            var caps = new PbpCaps
            {
                Sensors = new List<string> { "tof8x8", "cliff4", "ir2", "imu", "touch4", "mic2", "camera", "room" },
                Actions = ActionServer.MotionTypes.Concat(ActionServer.NeckTypes).Concat(ActionServer.ChoreoTypes).Concat(ActionServer.VisionTypes).ToList(),
                Emotions = face != null ? face.Engine.Emotions.Keys.ToList() : new List<string>(),
                Clips = face != null ? face.Engine.ClipLibraryMap.Keys.ToList() : new List<string>(),
                FaceModes = System.Enum.GetNames(typeof(FaceMode)).Select(Snake).ToList(),
            };
            client.Send(PbpCodec.Make("hello", new PbpHello
            {
                Robot = robotName, Sim = true, FwVersion = "d3-p06", Caps = caps, ConfigHash = ConfigHash(),
                Token = string.IsNullOrEmpty(token) ? null : token,
            }, SimMs));
        }

        string ConfigHash()
        {
            var cfg = brain != null && brain.Ready ? brain.BlackBoard.Config : null;
            return cfg == null ? "none" : JsonUtility.ToJson(cfg.safety).GetHashCode().ToString("x8");
        }

        void OnClosed()
        {
            _helloAcked = false;
            _lastHeartbeat = -100f;
        }

        /// <summary>Offline mode: cancel everything the brain asked for; the robot carries on with its own behaviours.</summary>
        void GoOffline(string why)
        {
            if (actions != null)
                foreach (var a in actions.History.Where(x => x.FromBrain && !x.Done).ToList()) actions.Cancel(a.Id);
            StopSpeech(true);
            _subscribed = _faceSubscribed = false;
            attention?.ClearBrainTarget();
            Toasts.Show("Offline mode: " + why, ToastKind.Alert);
        }

        static string Snake(string pascal)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < pascal.Length; i++)
            {
                if (i > 0 && char.IsUpper(pascal[i])) sb.Append('_');
                sb.Append(char.ToLowerInvariant(pascal[i]));
            }
            return sb.ToString();
        }

        string RunConsole(string[] a)
        {
            if (a.Length > 0 && a[0] == "connect") { client?.Connect(); return "connecting"; }
            if (a.Length > 0 && a[0] == "disconnect") { client?.Disconnect(); return "disconnected (no retry)"; }
            if (client == null) return "no client";
            return $"link {client.State}, brain {(BrainOnline ? "online" : "offline")}, sent {client.SentCount} ({client.SentBytes / 1024} KiB), " +
                   $"received {client.ReceivedCount}, bad {client.DecodeErrors}, modules: {string.Join(" ", _modules.Select(kv => kv.Key + "=" + kv.Value))}";
        }
    }
}
