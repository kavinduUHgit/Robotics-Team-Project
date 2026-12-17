using System;
using DeskBuddy.Core;

namespace DeskBuddy.Firmware.Protocol
{
    /// <summary>
    /// Packs firmware telemetry for the link at configured rates. The UART body layout matches
    /// percy/hal/uart_codec.py Telemetry ("&lt;iihhbbHhIB"); the PBP bridge (P6) builds its JSON payloads from the
    /// same <see cref="Telemetry"/> snapshot, gated by <see cref="Due"/>.
    /// </summary>
    public class TelemetryPacker
    {
        readonly float _period;
        float _next;

        /// <summary>Create a packer that sends at <paramref name="hz"/>.</summary>
        public TelemetryPacker(float hz) => _period = hz > 0f ? 1f / hz : 0f;

        /// <summary>True (and re-armed) when a frame is due at <paramref name="now"/>.</summary>
        public bool Due(float now)
        {
            if (now < _next) return false;
            _next = Math.Max(now, _next + _period);
            return true;
        }

        /// <summary>Cliff bitmask: bit0 FL, bit1 FR, bit2 rear (either rear sensor).</summary>
        public static byte CliffBits(in Telemetry t) => (byte)((t.CliffLeft ? 1 : 0) | (t.CliffRight ? 2 : 0) | (t.CliffBack ? 4 : 0));

        /// <summary>The TELEMETRY body (29 bytes).</summary>
        public static byte[] Pack(in Telemetry t)
        {
            var b = new byte[29];
            int i = 0;
            PutI32(b, ref i, (int)t.TicksLeft);
            PutI32(b, ref i, (int)t.TicksRight);
            PutI16(b, ref i, (int)Math.Round(t.WheelSpeedLeft * 1000f));
            PutI16(b, ref i, (int)Math.Round(t.WheelSpeedRight * 1000f));
            b[i++] = (byte)(sbyte)Math.Round(t.PwmLeft * 100f);
            b[i++] = (byte)(sbyte)Math.Round(t.PwmRight * 100f);
            int mv = (int)Math.Round(t.BatteryVoltage * 1000f);
            b[i++] = (byte)mv;
            b[i++] = (byte)(mv >> 8);
            PutI16(b, ref i, (int)Math.Round(t.BatteryCurrent * 1000f));
            uint flags = (uint)t.Safety;
            for (int k = 0; k < 4; k++) b[i++] = (byte)(flags >> (8 * k));
            b[i++] = CliffBits(t);
            return b;
        }

        static void PutI32(byte[] b, ref int i, int v)
        {
            for (int k = 0; k < 4; k++) b[i++] = (byte)(v >> (8 * k));
        }

        static void PutI16(byte[] b, ref int i, int v)
        {
            v = Math.Max(short.MinValue, Math.Min(short.MaxValue, v));
            b[i++] = (byte)v;
            b[i++] = (byte)(v >> 8);
        }
    }
}
