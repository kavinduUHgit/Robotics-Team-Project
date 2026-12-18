using System;
using System.Collections.Generic;
using System.Text;
using DeskBuddy.Bridge.Protocol;
using NativeWebSocket;
using UnityEngine;

namespace DeskBuddy.Bridge
{
    /// <summary>Connection state of the PBP link.</summary>
    public enum PbpLinkState { Offline, Connecting, Connected }

    /// <summary>
    /// PBP v1 transport (spec 11): Unity is the WebSocket client, the brain the server. Reconnects with exponential
    /// backoff (0.5 → 5 s) for ever; while disconnected the robot runs Offline. Messages are dispatched on the main
    /// thread in <see cref="Update"/>. Text vs binary: a binary message starts with its 4-byte big-endian header
    /// length (first byte 0), a text message with '{'.
    /// </summary>
    public class PbpClient : MonoBehaviour
    {
        [Tooltip("Brain URL.")] public string url = "ws://127.0.0.1:8765/pbp";
        [Tooltip("Connect on start.")] public bool autoConnect = true;
        [Tooltip("First retry delay (s).")] public float backoffMin = 0.5f;
        [Tooltip("Longest retry delay (s).")] public float backoffMax = 5f;
        [Tooltip("Log traffic (debug).")] public bool verbose;

        /// <summary>Link state.</summary>
        public PbpLinkState State { get; private set; } = PbpLinkState.Offline;
        /// <summary>True when connected.</summary>
        public bool Connected => State == PbpLinkState.Connected;
        /// <summary>Messages and bytes in each direction (dashboard).</summary>
        public long SentCount, ReceivedCount, SentBytes, ReceivedBytes, DecodeErrors;

        /// <summary>The link opened.</summary>
        public event Action Opened;
        /// <summary>The link closed (or failed to open).</summary>
        public event Action Closed;
        /// <summary>A text message arrived.</summary>
        public event Action<PbpEnvelope> Received;
        /// <summary>A binary message arrived (header, payload).</summary>
        public event Action<PbpEnvelope, byte[]> ReceivedBinary;

        WebSocket _ws;
        float _retryAt, _backoff;
        readonly HashSet<string> _badLogged = new HashSet<string>();

        void Start()
        {
            _backoff = backoffMin;
            if (autoConnect) _retryAt = Time.unscaledTime;
            else _retryAt = float.PositiveInfinity;
        }

        /// <summary>Connect now (cancels the backoff wait).</summary>
        public void Connect() { _retryAt = Time.unscaledTime; _backoff = backoffMin; }

        /// <summary>Disconnect and stop retrying.</summary>
        public void Disconnect()
        {
            _retryAt = float.PositiveInfinity;
            if (_ws != null) _ = _ws.Close();
        }

        void Update()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            _ws?.DispatchMessageQueue();
#endif
            if (State == PbpLinkState.Offline && Time.unscaledTime >= _retryAt) Open();
        }

        void Open()
        {
            State = PbpLinkState.Connecting;
            _retryAt = float.PositiveInfinity;
            var ws = new WebSocket(url);
            _ws = ws;
            ws.OnOpen += () =>
            {
                if (ws != _ws) return;
                State = PbpLinkState.Connected;
                _backoff = backoffMin;
                Debug.Log($"[PBP] connected to {url}");
                Opened?.Invoke();
            };
            ws.OnMessage += bytes => { if (ws == _ws) OnBytes(bytes); };
            ws.OnError += e => { if (verbose) Debug.Log($"[PBP] {e}"); };
            ws.OnClose += code => { if (ws == _ws) Lost(); };
            _ = ConnectAsync(ws);
        }

        async System.Threading.Tasks.Task ConnectAsync(WebSocket ws)
        {
            try { await ws.Connect(); }
            catch (Exception e) { if (verbose) Debug.Log($"[PBP] connect failed: {e.Message}"); }
            if (ws == _ws && State != PbpLinkState.Offline) Lost();
        }

        void Lost()
        {
            bool was = State == PbpLinkState.Connected;
            State = PbpLinkState.Offline;
            if (_retryAt == float.PositiveInfinity && autoConnect)
            {
                _retryAt = Time.unscaledTime + _backoff;
                _backoff = Mathf.Min(backoffMax, _backoff * 2f);
            }
            if (was) Debug.Log("[PBP] disconnected: Offline mode");
            Closed?.Invoke();
        }

        void OnBytes(byte[] bytes)
        {
            ReceivedCount++;
            ReceivedBytes += bytes.Length;
            try
            {
                if (bytes.Length > 0 && bytes[0] == 0)
                {
                    var h = PbpCodec.DecodeBinary(bytes, out var data);
                    ReceivedBinary?.Invoke(h, data);
                }
                else
                {
                    var e = PbpCodec.Decode(Encoding.UTF8.GetString(bytes));
                    if (verbose) Debug.Log($"[PBP] ← {e.T}");
                    Received?.Invoke(e);
                }
            }
            catch (Exception ex)
            {
                DecodeErrors++;
                if (_badLogged.Add(ex.GetType().Name)) Debug.LogWarning($"[PBP] bad message: {ex.Message}");
            }
        }

        /// <summary>Send a text message (dropped while not connected).</summary>
        public bool Send(PbpEnvelope e)
        {
            if (!Connected) return false;
            var s = PbpCodec.Encode(e);
            SentCount++;
            SentBytes += s.Length;
            if (verbose && e.T != "telemetry" && e.T != "sensors") Debug.Log($"[PBP] → {e.T}");
            _ = _ws.SendText(s);
            return true;
        }

        /// <summary>Send a binary message (dropped while not connected).</summary>
        public bool SendBinary(PbpEnvelope header, byte[] data)
        {
            if (!Connected) return false;
            var b = PbpCodec.EncodeBinary(header, data);
            SentCount++;
            SentBytes += b.Length;
            _ = _ws.Send(b);
            return true;
        }

        async void OnDestroy()
        {
            var ws = _ws;
            _ws = null;
            if (ws != null && ws.State == WebSocketState.Open) await ws.Close();
        }
    }
}
