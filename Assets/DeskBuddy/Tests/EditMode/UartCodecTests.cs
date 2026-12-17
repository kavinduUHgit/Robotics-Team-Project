using System.Collections.Generic;
using System.IO;
using DeskBuddy.Firmware.Protocol;
using NUnit.Framework;
using UnityEngine;

namespace DeskBuddy.Tests
{
    /// <summary>The UART codec against the golden vectors shared with the Python brain.</summary>
    public class UartCodecTests
    {
        [System.Serializable] class Vector { public string name; public int id; public int seq; public string body; public string frame; }
        [System.Serializable] class VectorFile { public Vector[] vectors; }

        static VectorFile Load()
        {
            string path = Path.Combine(Application.dataPath, "..", "Protocol", "uart_vectors.json");
            return JsonUtility.FromJson<VectorFile>(File.ReadAllText(path));
        }

        static byte[] Hex(string h)
        {
            var b = new byte[h.Length / 2];
            for (int i = 0; i < b.Length; i++) b[i] = System.Convert.ToByte(h.Substring(2 * i, 2), 16);
            return b;
        }

        [Test]
        public void Crc_KnownValue()
        {
            var data = System.Text.Encoding.ASCII.GetBytes("123456789");
            Assert.That(UartCodec.Crc16(data, 0, data.Length), Is.EqualTo(0x29B1));
        }

        [Test]
        public void GoldenVectors_EncodeAndDecode()
        {
            var file = Load();
            Assert.That(file.vectors.Length, Is.GreaterThanOrEqualTo(8));
            foreach (var v in file.vectors)
            {
                var frame = UartCodec.Encode((byte)v.id, (byte)v.seq, Hex(v.body));
                Assert.That(frame, Is.EqualTo(Hex(v.frame)), v.name);
                Assert.That(UartCodec.TryDecode(frame, frame.Length, out var f), Is.True, v.name);
                Assert.That(f.Body, Is.EqualTo(Hex(v.body)), v.name);
            }
        }

        [Test]
        public void Reader_SplitsStream_AndDropsCorruptFrames()
        {
            var file = Load();
            var stream = new List<byte>();
            foreach (var v in file.vectors) stream.AddRange(Hex(v.frame));
            var bad = UartCodec.Encode(1, 9, new byte[] { 1, 2, 3 });
            bad[2] ^= 0x40;
            stream.AddRange(bad);
            var reader = new UartFrameReader();
            var frames = new List<UartFrame>();
            var bytes = stream.ToArray();
            reader.Feed(bytes, bytes.Length, frames);
            Assert.That(frames.Count, Is.EqualTo(file.vectors.Length));
            Assert.That(reader.Errors, Is.EqualTo(1));
        }

        [Test]
        public void Drive_RoundTrip()
        {
            UartMessages.UnpackDrive(UartMessages.PackDrive(-0.06f, -1.2f, 1), out float v, out float w, out byte m);
            Assert.That(v, Is.EqualTo(-0.06f).Within(1e-3f));
            Assert.That(w, Is.EqualTo(-1.2f).Within(1e-3f));
            Assert.That(m, Is.EqualTo(1));
        }
    }
}
