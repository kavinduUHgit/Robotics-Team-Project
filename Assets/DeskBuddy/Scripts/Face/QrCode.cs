using System.Collections.Generic;
using System.Text;

namespace DeskBuddy.Face
{
    /// <summary>
    /// Minimal QR encoder: version 2 (25×25), byte mode, error correction L (34 data + 10 EC codewords, up to 32 bytes),
    /// mask 0. Enough for a Wi-Fi setup string or a short URL on the 128×64 panel at 2 px per module.
    /// Follows ISO/IEC 18004 (placement as in Nayuki's reference implementation).
    /// </summary>
    public static class QrCode
    {
        /// <summary>Modules per side.</summary>
        public const int Size = 25;
        /// <summary>Largest payload (bytes).</summary>
        public const int MaxBytes = 32;
        const int DataCodewords = 34, EcCodewords = 10;

        /// <summary>Encode text (UTF-8). Returns [row, col] true = dark, or null if too long.</summary>
        public static bool[,] Encode(string text)
        {
            var data = Encoding.UTF8.GetBytes(text ?? "");
            if (data.Length > MaxBytes) return null;
            var codewords = AddEcc(BuildData(data));
            var modules = new bool[Size, Size];
            var function = new bool[Size, Size];
            DrawFunctionPatterns(modules, function);
            DrawCodewords(modules, function, codewords);
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    if (!function[y, x] && (x + y) % 2 == 0) modules[y, x] = !modules[y, x];   // mask 0
            DrawFormatBits(modules, function, 0);
            return modules;
        }

        static byte[] BuildData(byte[] data)
        {
            var bits = new List<bool>();
            void Put(int value, int count) { for (int i = count - 1; i >= 0; i--) bits.Add(((value >> i) & 1) != 0); }
            Put(0b0100, 4);              // byte mode
            Put(data.Length, 8);         // character count (versions 1–9)
            foreach (var b in data) Put(b, 8);
            int capacity = DataCodewords * 8;
            Put(0, System.Math.Min(4, capacity - bits.Count));   // terminator
            while (bits.Count % 8 != 0) bits.Add(false);
            var result = new byte[DataCodewords];
            int n = bits.Count / 8;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < 8; j++)
                    if (bits[i * 8 + j]) result[i] |= (byte)(0x80 >> j);
            for (int i = n, k = 0; i < DataCodewords; i++, k++) result[i] = (byte)(k % 2 == 0 ? 0xEC : 0x11);
            return result;
        }

        static byte[] AddEcc(byte[] data)
        {
            var gen = Generator(EcCodewords);
            var ecc = new byte[EcCodewords];
            foreach (var b in data)
            {
                int factor = b ^ ecc[0];
                System.Array.Copy(ecc, 1, ecc, 0, EcCodewords - 1);
                ecc[EcCodewords - 1] = 0;
                for (int i = 0; i < EcCodewords; i++) ecc[i] ^= Mul(gen[i], factor);
            }
            var all = new byte[data.Length + EcCodewords];
            data.CopyTo(all, 0);
            ecc.CopyTo(all, data.Length);
            return all;
        }

        /// <summary>Reed–Solomon generator polynomial coefficients (highest degree dropped), GF(256)/0x11D.</summary>
        static byte[] Generator(int degree)
        {
            var result = new byte[degree];
            result[degree - 1] = 1;
            int root = 1;
            for (int i = 0; i < degree; i++)
            {
                for (int j = 0; j < degree; j++)
                {
                    result[j] = Mul(result[j], root);
                    if (j + 1 < degree) result[j] ^= result[j + 1];
                }
                root = Mul(root, 0x02);
            }
            return result;
        }

        static byte Mul(int x, int y)
        {
            int z = 0;
            for (int i = 7; i >= 0; i--)
            {
                z = (z << 1) ^ ((z >> 7) * 0x11D);
                z ^= ((y >> i) & 1) * x;
            }
            return (byte)z;
        }

        static void Set(bool[,] m, bool[,] f, int x, int y, bool dark)
        {
            m[y, x] = dark;
            f[y, x] = true;
        }

        static void DrawFunctionPatterns(bool[,] m, bool[,] f)
        {
            for (int i = 0; i < Size; i++) { Set(m, f, 6, i, i % 2 == 0); Set(m, f, i, 6, i % 2 == 0); }
            Finder(m, f, 3, 3);
            Finder(m, f, Size - 4, 3);
            Finder(m, f, 3, Size - 4);
            // Alignment pattern (version 2: centre 18, 18).
            for (int dy = -2; dy <= 2; dy++)
                for (int dx = -2; dx <= 2; dx++)
                    Set(m, f, 18 + dx, 18 + dy, System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dy)) != 1);
            DrawFormatBits(m, f, 0);   // reserve the format areas (real bits drawn after masking)
        }

        static void Finder(bool[,] m, bool[,] f, int cx, int cy)
        {
            for (int dy = -4; dy <= 4; dy++)
                for (int dx = -4; dx <= 4; dx++)
                {
                    int x = cx + dx, y = cy + dy;
                    if (x < 0 || y < 0 || x >= Size || y >= Size) continue;
                    int dist = System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dy));
                    Set(m, f, x, y, dist != 2 && dist != 4);
                }
        }

        /// <summary>Format bits for EC level L (format value 1) and a mask.</summary>
        public static int FormatBits(int mask)
        {
            int data = 1 << 3 | mask;
            int rem = data;
            for (int i = 0; i < 10; i++) rem = (rem << 1) ^ ((rem >> 9) * 0x537);
            return (data << 10 | rem) ^ 0x5412;
        }

        static void DrawFormatBits(bool[,] m, bool[,] f, int mask)
        {
            int bits = FormatBits(mask);
            bool Bit(int i) => ((bits >> i) & 1) != 0;
            for (int i = 0; i <= 5; i++) Set(m, f, 8, i, Bit(i));
            Set(m, f, 8, 7, Bit(6));
            Set(m, f, 8, 8, Bit(7));
            Set(m, f, 7, 8, Bit(8));
            for (int i = 9; i < 15; i++) Set(m, f, 14 - i, 8, Bit(i));
            for (int i = 0; i < 8; i++) Set(m, f, Size - 1 - i, 8, Bit(i));
            for (int i = 8; i < 15; i++) Set(m, f, 8, Size - 15 + i, Bit(i));
            Set(m, f, 8, Size - 8, true);   // the dark module
        }

        static void DrawCodewords(bool[,] m, bool[,] f, byte[] data)
        {
            int i = 0;
            for (int right = Size - 1; right >= 1; right -= 2)
            {
                if (right == 6) right = 5;
                for (int vert = 0; vert < Size; vert++)
                    for (int j = 0; j < 2; j++)
                    {
                        int x = right - j;
                        bool upward = ((right + 1) & 2) == 0;
                        int y = upward ? Size - 1 - vert : vert;
                        if (f[y, x] || i >= data.Length * 8) continue;
                        m[y, x] = ((data[i >> 3] >> (7 - (i & 7))) & 1) != 0;
                        i++;
                    }
            }
        }
    }
}
