using System.Collections.Generic;
using System.Text;

namespace DeskBuddy.Voice
{
    /// <summary>
    /// Whisper's byte-level BPE vocabulary (GPT-2 style): token id → text. Tokens are stored as
    /// "printable" characters standing for raw bytes; decoding maps them back to bytes, then UTF-8.
    /// Parses vocab.json itself (a flat {"token": id} object) so no JSON library is needed.
    /// </summary>
    public class WhisperTokenizer
    {
        readonly string[] _tokens;
        readonly Dictionary<char, byte> _charToByte = new Dictionary<char, byte>();

        /// <summary>Number of text tokens.</summary>
        public int Count => _tokens.Length;

        /// <param name="vocabJson">Contents of vocab.json.</param>
        public WhisperTokenizer(string vocabJson)
        {
            var map = ParseFlatJson(vocabJson);
            int max = 0;
            foreach (var kv in map) if (kv.Value > max) max = kv.Value;
            _tokens = new string[max + 1];
            foreach (var kv in map) _tokens[kv.Value] = kv.Key;
            BuildByteMap();
        }

        /// <summary>Text for a token id ("" for special or unknown ids).</summary>
        public string Decode(int id)
        {
            if (id < 0 || id >= _tokens.Length || _tokens[id] == null) return "";
            var bytes = new List<byte>(_tokens[id].Length);
            foreach (char c in _tokens[id])
                if (_charToByte.TryGetValue(c, out byte b)) bytes.Add(b);
            return Encoding.UTF8.GetString(bytes.ToArray());
        }

        // GPT-2 bytes_to_unicode: printable bytes map to themselves, the rest to 256 + n.
        void BuildByteMap()
        {
            int n = 0;
            for (int b = 0; b < 256; b++)
            {
                bool printable = (b >= '!' && b <= '~') || (b >= 0xA1 && b <= 0xAC) || (b >= 0xAE && b <= 0xFF);
                char c = printable ? (char)b : (char)(256 + n++);
                _charToByte[c] = (byte)b;
            }
        }

        static Dictionary<string, int> ParseFlatJson(string json)
        {
            var result = new Dictionary<string, int>(60000);
            int i = 0;
            var sb = new StringBuilder();
            while (i < json.Length)
            {
                // key
                while (i < json.Length && json[i] != '"') i++;
                if (i >= json.Length) break;
                i++;
                sb.Clear();
                while (i < json.Length && json[i] != '"')
                {
                    char c = json[i++];
                    if (c != '\\') { sb.Append(c); continue; }
                    char e = json[i++];
                    switch (e)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 't': sb.Append('\t'); break;
                        case 'r': sb.Append('\r'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'u': sb.Append((char)System.Convert.ToInt32(json.Substring(i, 4), 16)); i += 4; break;
                        default: sb.Append(e); break;
                    }
                }
                i++;
                // value
                while (i < json.Length && json[i] != ':') i++;
                i++;
                while (i < json.Length && char.IsWhiteSpace(json[i])) i++;
                int start = i;
                while (i < json.Length && (char.IsDigit(json[i]) || json[i] == '-')) i++;
                if (int.TryParse(json.Substring(start, i - start), out int id)) result[sb.ToString()] = id;
            }
            return result;
        }
    }
}
