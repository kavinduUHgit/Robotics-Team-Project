using System;
using System.Collections.Generic;

namespace DeskBuddy.Firmware.Protocol
{
    /// <summary>Message ids of the Pi ↔ RP2040 UART link (docs/firmware_protocol.md). Pi → MCU below 0x20.</summary>
    public enum UartMsgId : byte
    {
        Heartbeat = 0x01, DriveVelocity = 0x10, NeckPose = 0x11, EStop = 0x12, LedSet = 0x13, ConfigSet = 0x14,
        Telemetry = 0x20, SafetyEvent = 0x21, ServoState = 0x22, SensorsCliff = 0x23, Ack = 0x7F
    }

    /// <summary>A decoded UART frame.</summary>
    public readonly struct UartFrame
    {
        /// <summary>Message id.</summary>
        public readonly byte Id;
        /// <summary>Sequence number (wraps at 256).</summary>
        public readonly byte Seq;
        /// <summary>Message body.</summary>
        public readonly byte[] Body;

        /// <summary>Create a frame.</summary>
        public UartFrame(byte id, byte seq, byte[] body)
        {
            Id = id;
            Seq = seq;
            Body = body;
        }
    }

    /// <summary>
    /// Binary UART codec: COBS(id | seq | body | crc16 big-endian) + 0x00. CRC-16/CCITT-FALSE over id | seq | body.
    /// Mirrors Brain/src/percy/hal/uart_codec.py; both are checked against Protocol/uart_vectors.json.
    /// </summary>
    public static class UartCodec
    {
        /// <summary>Largest body (bytes).</summary>
        public const int MaxBody = 250;

        /// <summary>CRC-16/CCITT-FALSE (poly 0x1021, init 0xFFFF). "123456789" → 0x29B1.</summary>
        public static ushort Crc16(byte[] data, int offset, int count)
        {
            int crc = 0xFFFF;
            for (int i = offset; i < offset + count; i++)
            {
                crc ^= data[i] << 8;
                for (int b = 0; b < 8; b++) crc = (crc & 0x8000) != 0 ? ((crc << 1) ^ 0x1021) & 0xFFFF : (crc << 1) & 0xFFFF;
            }
            return (ushort)crc;
        }

        /// <summary>COBS-encode (no 0x00 in the output, delimiter not added).</summary>
        public static byte[] CobsEncode(byte[] data)
        {
            var output = new List<byte>(data.Length + data.Length / 254 + 2) { 0 };
            int codeIndex = 0;
            byte code = 1;
            foreach (byte b in data)
            {
                if (b == 0)
                {
                    output[codeIndex] = code;
                    codeIndex = output.Count;
                    output.Add(0);
                    code = 1;
                    continue;
                }
                output.Add(b);
                if (++code == 0xFF)
                {
                    output[codeIndex] = code;
                    codeIndex = output.Count;
                    output.Add(0);
                    code = 1;
                }
            }
            output[codeIndex] = code;
            return output.ToArray();
        }

        /// <summary>COBS-decode (input without the delimiter). Throws FormatException on bad input.</summary>
        public static byte[] CobsDecode(byte[] data, int count)
        {
            var output = new List<byte>(count);
            int i = 0;
            while (i < count)
            {
                int code = data[i];
                if (code == 0) throw new FormatException("zero byte inside a COBS frame");
                i++;
                int end = i + code - 1;
                if (end > count) throw new FormatException("COBS code runs past the frame");
                for (; i < end; i++) output.Add(data[i]);
                if (code != 0xFF && i < count) output.Add(0);
            }
            return output.ToArray();
        }

        /// <summary>Build one wire frame, delimiter included.</summary>
        public static byte[] Encode(byte id, byte seq, byte[] body)
        {
            body = body ?? new byte[0];
            if (body.Length > MaxBody) throw new ArgumentException($"body too long ({body.Length} > {MaxBody})");
            var raw = new byte[body.Length + 4];
            raw[0] = id;
            raw[1] = seq;
            Buffer.BlockCopy(body, 0, raw, 2, body.Length);
            ushort crc = Crc16(raw, 0, body.Length + 2);
            raw[raw.Length - 2] = (byte)(crc >> 8);
            raw[raw.Length - 1] = (byte)crc;
            var cobs = CobsEncode(raw);
            var frame = new byte[cobs.Length + 1];
            Buffer.BlockCopy(cobs, 0, frame, 0, cobs.Length);
            return frame;
        }

        /// <summary>Decode one frame (with or without the trailing 0x00). False on COBS, length or CRC errors.</summary>
        public static bool TryDecode(byte[] frame, int count, out UartFrame result)
        {
            result = default;
            if (count > 0 && frame[count - 1] == 0) count--;
            byte[] raw;
            try { raw = CobsDecode(frame, count); }
            catch (FormatException) { return false; }
            if (raw.Length < 4) return false;
            ushort crc = (ushort)(raw[raw.Length - 2] << 8 | raw[raw.Length - 1]);
            if (Crc16(raw, 0, raw.Length - 2) != crc) return false;
            var body = new byte[raw.Length - 4];
            Buffer.BlockCopy(raw, 2, body, 0, body.Length);
            result = new UartFrame(raw[0], raw[1], body);
            return true;
        }
    }
}
