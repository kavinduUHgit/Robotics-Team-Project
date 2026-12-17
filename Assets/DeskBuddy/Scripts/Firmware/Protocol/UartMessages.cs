using System;

namespace DeskBuddy.Firmware.Protocol
{
    /// <summary>Fixed-point little-endian message bodies (same layouts as percy/hal/uart_codec.py).</summary>
    public static class UartMessages
    {
        /// <summary>DRIVE_VELOCITY: int16 mm/s, int16 mrad/s, uint8 mode.</summary>
        public static byte[] PackDrive(float linear, float angular, byte mode)
        {
            var b = new byte[5];
            PutI16(b, 0, (int)Math.Round(linear * 1000.0));
            PutI16(b, 2, (int)Math.Round(angular * 1000.0));
            b[4] = mode;
            return b;
        }

        /// <summary>Inverse of <see cref="PackDrive"/>.</summary>
        public static void UnpackDrive(byte[] b, out float linear, out float angular, out byte mode)
        {
            linear = GetI16(b, 0) / 1000f;
            angular = GetI16(b, 2) / 1000f;
            mode = b[4];
        }

        /// <summary>NECK_POSE: int16 centi-deg pan, int16 centi-deg tilt, uint16 deg/s.</summary>
        public static byte[] PackNeck(float panDeg, float tiltDeg, float speedDps)
        {
            var b = new byte[6];
            PutI16(b, 0, (int)Math.Round(panDeg * 100.0));
            PutI16(b, 2, (int)Math.Round(tiltDeg * 100.0));
            int s = (int)Math.Round(speedDps);
            b[4] = (byte)s;
            b[5] = (byte)(s >> 8);
            return b;
        }

        /// <summary>Inverse of <see cref="PackNeck"/>.</summary>
        public static void UnpackNeck(byte[] b, out float panDeg, out float tiltDeg, out float speedDps)
        {
            panDeg = GetI16(b, 0) / 100f;
            tiltDeg = GetI16(b, 2) / 100f;
            speedDps = b[4] | b[5] << 8;
        }

        static void PutI16(byte[] b, int at, int v)
        {
            v = Math.Max(short.MinValue, Math.Min(short.MaxValue, v));
            b[at] = (byte)v;
            b[at + 1] = (byte)(v >> 8);
        }

        static short GetI16(byte[] b, int at) => (short)(b[at] | b[at + 1] << 8);
    }
}
