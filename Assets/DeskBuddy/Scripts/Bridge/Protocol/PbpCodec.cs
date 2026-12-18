using System;
using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;

namespace DeskBuddy.Bridge.Protocol
{
    /// <summary>
    /// PBP v1 codec (mirrors Brain/src/percy/protocol/codec.py). Text: one JSON envelope. Binary: 4-byte big-endian
    /// header length + JSON envelope + payload bytes. Payload DTOs use PascalCase properties mapped to snake_case.
    /// </summary>
    public static class PbpCodec
    {
        /// <summary>Largest message (bytes).</summary>
        public const int MaxMessage = 2 * 1024 * 1024;

        /// <summary>Serializer settings: snake_case, nulls omitted, unknown members ignored.</summary>
        public static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            ContractResolver = new DefaultContractResolver { NamingStrategy = new SnakeCaseNamingStrategy() },
            NullValueHandling = NullValueHandling.Ignore,
            MissingMemberHandling = MissingMemberHandling.Ignore,
            FloatParseHandling = FloatParseHandling.Double,
        };

        /// <summary>Serializer built from <see cref="Settings"/>.</summary>
        public static readonly JsonSerializer Serializer = JsonSerializer.Create(Settings);

        /// <summary>Payload type per message type.</summary>
        public static readonly Dictionary<string, Type> Payloads = new Dictionary<string, Type>
        {
            ["hello"] = typeof(PbpHello), ["telemetry"] = typeof(PbpTelemetry), ["sensors"] = typeof(PbpSensors), ["event"] = typeof(PbpEvent),
            ["action.feedback"] = typeof(PbpActionFeedback), ["action.result"] = typeof(PbpActionResult), ["frame"] = typeof(PbpFrameHeader),
            ["photo"] = typeof(PbpPhotoHeader), ["speak.state"] = typeof(PbpSpeakState), ["ui.input"] = typeof(PbpUiInput),
            ["hello.ack"] = typeof(PbpHelloAck), ["heartbeat"] = typeof(PbpHeartbeat), ["action.request"] = typeof(PbpActionRequest),
            ["action.cancel"] = typeof(PbpActionCancel), ["face"] = typeof(PbpFace), ["led"] = typeof(PbpLed), ["headlights"] = typeof(PbpHeadlights), ["sim.world"] = typeof(PbpSimWorld),
            ["speak"] = typeof(PbpSpeakHeader), ["speak.stop"] = typeof(PbpSpeakStop), ["sound"] = typeof(PbpSound), ["subscribe"] = typeof(PbpSubscribe),
            ["photo.request"] = typeof(PbpPhotoRequest), ["mood.nudge"] = typeof(PbpMoodNudge), ["config.set"] = typeof(PbpConfigSet), ["ui"] = typeof(PbpUi),
            ["vision.results"] = typeof(PbpVisionResults),
        };

        static long _next;

        /// <summary>A new message id ("u-000001").</summary>
        public static string NextId(string prefix = "u") => $"{prefix}-{++_next:000000}";

        /// <summary>Wrap a payload.</summary>
        public static PbpEnvelope Make(string t, object payload, long tsMs, string src = "unity") => new PbpEnvelope
        {
            T = t, Id = NextId(src == "brain" ? "b" : "u"), Ts = tsMs, Src = src,
            P = payload as JObject ?? JObject.FromObject(payload, Serializer)
        };

        /// <summary>Envelope → JSON text.</summary>
        public static string Encode(PbpEnvelope e) => JsonConvert.SerializeObject(e, Formatting.None, Settings);

        /// <summary>JSON text → envelope (throws JsonException on bad input).</summary>
        public static PbpEnvelope Decode(string text)
        {
            if (text.Length > MaxMessage) throw new JsonException("message too large");
            var e = JsonConvert.DeserializeObject<PbpEnvelope>(text, Settings);
            if (e == null || string.IsNullOrEmpty(e.T)) throw new JsonException("not a PBP envelope");
            return e;
        }

        /// <summary>Typed payload, or null for an unknown type.</summary>
        public static object PayloadOf(PbpEnvelope e) =>
            Payloads.TryGetValue(e.T, out var type) ? (e.P ?? new JObject()).ToObject(type, Serializer) : null;

        /// <summary>Typed payload.</summary>
        public static T PayloadOf<T>(PbpEnvelope e) where T : class => (e.P ?? new JObject()).ToObject<T>(Serializer);

        /// <summary>Header + data → binary message.</summary>
        public static byte[] EncodeBinary(PbpEnvelope header, byte[] data)
        {
            var h = Encoding.UTF8.GetBytes(Encode(header));
            int n = 4 + h.Length + (data?.Length ?? 0);
            if (n > MaxMessage) throw new JsonException($"binary message too large ({n} bytes)");
            var b = new byte[n];
            b[0] = (byte)(h.Length >> 24); b[1] = (byte)(h.Length >> 16); b[2] = (byte)(h.Length >> 8); b[3] = (byte)h.Length;
            Buffer.BlockCopy(h, 0, b, 4, h.Length);
            if (data != null) Buffer.BlockCopy(data, 0, b, 4 + h.Length, data.Length);
            return b;
        }

        /// <summary>Binary message → header + data.</summary>
        public static PbpEnvelope DecodeBinary(byte[] blob, out byte[] data)
        {
            if (blob == null || blob.Length < 4) throw new JsonException("binary message too short");
            int n = blob[0] << 24 | blob[1] << 16 | blob[2] << 8 | blob[3];
            if (n < 0 || n > blob.Length - 4) throw new JsonException("binary header length past the end");
            var e = Decode(Encoding.UTF8.GetString(blob, 4, n));
            data = new byte[blob.Length - 4 - n];
            Buffer.BlockCopy(blob, 4 + n, data, 0, data.Length);
            return e;
        }
    }
}
