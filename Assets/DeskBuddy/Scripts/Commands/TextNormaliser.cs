using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DeskBuddy.Commands
{
    /// <summary>
    /// Text clean-up before intent matching: lowercase, punctuation stripped (apostrophes vanish,
    /// so "what's" → "whats"), digits split from units ("20cm" → "20 cm") and number words turned
    /// into digits ("ninety" → "90", "twenty five" → "25", "three sixty" → "360").
    /// Pure C# (no Unity) so it can be unit tested.
    /// </summary>
    public static class TextNormaliser
    {
        static readonly Dictionary<string, int> Units = new Dictionary<string, int>
        {
            {"zero",0},{"oh",0},{"one",1},{"two",2},{"three",3},{"four",4},{"five",5},{"six",6},{"seven",7},
            {"eight",8},{"nine",9},{"ten",10},{"eleven",11},{"twelve",12},{"thirteen",13},{"fourteen",14},
            {"fifteen",15},{"sixteen",16},{"seventeen",17},{"eighteen",18},{"nineteen",19}
        };

        static readonly Dictionary<string, int> Tens = new Dictionary<string, int>
        {
            {"twenty",20},{"thirty",30},{"forty",40},{"fourty",40},{"fifty",50},{"sixty",60},{"seventy",70},
            {"eighty",80},{"ninety",90}
        };

        /// <summary>Normalise a sentence into space-separated tokens.</summary>
        public static string Normalise(string text) => string.Join(" ", Tokens(text));

        /// <summary>Normalise a sentence and return its tokens.</summary>
        public static List<string> Tokens(string text)
        {
            var raw = Split(text ?? "");
            // Speech-to-text hears "end focus" as "and focus"; "and" is a filler, so without this
            // the sentence would become "focus" and *start* a focus session.
            if (raw.Count >= 2 && raw[0] == "and" && raw[1] == "focus") raw[0] = "end";
            return MergeNumbers(raw);
        }

        static List<string> Split(string text)
        {
            var sb = new StringBuilder(text.Length + 8);
            char prev = ' ';
            foreach (char ch0 in text.ToLowerInvariant())
            {
                char ch = ch0;
                if (ch == '\'' || ch == '’') continue;                       // what's → whats
                if (ch == '°') { sb.Append(" degrees "); prev = ' '; continue; }
                if (char.IsLetterOrDigit(ch) || ch == '.')
                {
                    // "20cm" → "20 cm", "cm20" → "cm 20"
                    if (sb.Length > 0 && prev != ' ' && char.IsDigit(ch) != (char.IsDigit(prev) || prev == '.') && ch != '.')
                        sb.Append(' ');
                    sb.Append(ch);
                    prev = ch;
                }
                else
                {
                    sb.Append(' ');
                    prev = ' ';
                }
            }
            var list = new List<string>();
            foreach (var t in sb.ToString().Split(' '))
            {
                string w = t.Trim('.');
                if (w.Length > 0) list.Add(w);
            }
            return list;
        }

        // Number words → digits. Handles "twenty five", "a hundred and eighty", "one eighty" (180),
        // "three sixty" (360) and "two seventy" (270) - the way people say angles.
        static List<string> MergeNumbers(List<string> words)
        {
            var output = new List<string>(words.Count);
            int i = 0;
            while (i < words.Count)
            {
                if (!TryNumber(words, ref i, out int value)) { output.Add(words[i]); i++; continue; }
                output.Add(value.ToString(CultureInfo.InvariantCulture));
            }
            return output;
        }

        static bool TryNumber(List<string> w, ref int i, out int value)
        {
            value = 0;
            int start = i;
            int total = 0, current = 0;
            bool any = false;
            int j = i;
            // "a hundred"
            if (j + 1 < w.Count && (w[j] == "a" || w[j] == "an") && w[j + 1] == "hundred") j++;
            while (j < w.Count)
            {
                string t = w[j];
                if (Units.TryGetValue(t, out int u))
                {
                    // "three sixty": a single digit followed directly by tens → 3×100 + 60.
                    if (any && current > 0 && current < 10) break;
                    if (t == "oh" && !any) break;
                    current += u; any = true; j++;
                    if (j < w.Count && Tens.TryGetValue(w[j], out int tensAfter) && current < 10 && current > 0)
                    {
                        current = current * 100 + tensAfter; j++;
                        if (j < w.Count && Units.TryGetValue(w[j], out int u2) && u2 < 10 && u2 > 0) { current += u2; j++; }
                        break;
                    }
                }
                else if (Tens.TryGetValue(t, out int tv))
                {
                    if (any && current % 100 != 0) break;
                    current += tv; any = true; j++;
                }
                else if (t == "hundred")
                {
                    current = (current == 0 ? 1 : current) * 100; any = true; j++;
                }
                else if (t == "thousand")
                {
                    total += (current == 0 ? 1 : current) * 1000; current = 0; any = true; j++;
                }
                else if (t == "and" && any && j + 1 < w.Count && (Units.ContainsKey(w[j + 1]) || Tens.ContainsKey(w[j + 1])))
                {
                    j++;
                }
                else break;
            }
            if (!any) { i = start; return false; }
            value = total + current;
            i = j;
            return true;
        }

        /// <summary>Levenshtein edit distance (for the fuzzy token match).</summary>
        public static int Levenshtein(string a, string b)
        {
            if (a == b) return 0;
            if (a.Length == 0) return b.Length;
            if (b.Length == 0) return a.Length;
            var prev = new int[b.Length + 1];
            var cur = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) prev[j] = j;
            for (int i = 1; i <= a.Length; i++)
            {
                cur[0] = i;
                for (int j = 1; j <= b.Length; j++)
                {
                    int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    cur[j] = System.Math.Min(System.Math.Min(cur[j - 1] + 1, prev[j] + 1), prev[j - 1] + cost);
                }
                var tmp = prev; prev = cur; cur = tmp;
            }
            return prev[b.Length];
        }

        /// <summary>Token similarity 0..1 (1 − edit distance / longer length).</summary>
        public static float Similarity(string a, string b)
        {
            if (a == b) return 1f;
            // Also compare sound-alike spellings ("fone" ~ "phone"), as speech-to-text produces them.
            return System.Math.Max(RawSimilarity(a, b), RawSimilarity(Phonetic(a), Phonetic(b)));
        }

        static float RawSimilarity(string a, string b)
        {
            int len = System.Math.Max(a.Length, b.Length);
            return len == 0 ? 1f : 1f - Levenshtein(a, b) / (float)len;
        }

        static string Phonetic(string w) => w.Replace("ph", "f").Replace("ck", "k").Replace("z", "s");

        /// <summary>True if the token is a number (digits, maybe a decimal point).</summary>
        public static bool IsNumber(string t, out float value) =>
            float.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
