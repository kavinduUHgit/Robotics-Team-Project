using System.Collections.Generic;
using System.Linq;

namespace DeskBuddy.Commands
{
    /// <summary>
    /// Text → Intent, shared by the console and voice. Normalises the text, then scores it
    /// against every phrase in <see cref="IntentPhrases"/> with a token-based fuzzy match
    /// (Levenshtein per token, so "explor" and "fone" still work). Below the confidence threshold
    /// it returns Unknown with the two best suggestions. Pure C# so it can be unit tested.
    /// </summary>
    public class IntentParser
    {
        // A pattern token counts as present if an input token is at least this similar.
        const float TokenMatch = 0.7f;
        // Object and place words are short, so they need to be a closer match.
        const float SlotMatch = 0.75f;
        // Each unexplained input word costs this much (in pattern-token units).
        const float ExtraWordCost = 0.5f;

        readonly float _threshold;

        /// <param name="threshold">Confidence below which nothing is acted on (VoiceConfig, 0.6).</param>
        public IntentParser(float threshold) { _threshold = threshold; }

        /// <summary>Parse a sentence.</summary>
        public Intent Parse(string text)
        {
            var tokens = TextNormaliser.Tokens(text);
            var result = new Intent { Normalised = string.Join(" ", tokens) };
            if (tokens.Count > 0 && TextNormaliser.Similarity(tokens[0], "override") >= 0.8f)
            {
                result.Override = true;
                tokens.RemoveAt(0);
            }

            var scored = new List<(IntentPhrases.Phrase phrase, float score, float value, string target)>();
            foreach (var p in IntentPhrases.All)
            {
                float s = Score(p, tokens, out float value, out string target);
                if (s > 0f) scored.Add((p, s, value, target));
            }
            // Stable sort: earlier phrases win ties.
            var ranked = scored.Select((x, i) => (x, i)).OrderByDescending(t => t.x.score).ThenBy(t => t.i).Select(t => t.x).ToList();

            if (ranked.Count == 0 || ranked[0].score < _threshold)
            {
                result.Confidence = ranked.Count > 0 ? ranked[0].score : 0f;
                result.Suggestions = ranked.Select(r => r.phrase).GroupBy(p => p.Type).Take(2)
                    .Select(g => Example(g.First())).ToArray();
                return result;
            }

            var best = ranked[0];
            result.Type = best.phrase.Type;
            result.Value = best.value;
            result.Target = best.phrase.Target ?? best.target;
            result.Confidence = best.score;
            // Explore durations are in seconds; "explore for 2 minutes" means 120.
            if (result.Type == CommandType.Explore && result.Value > 0f && tokens.Any(t => t.StartsWith("min")))
                result.Value *= 60f;
            // "go to your dock" through the GoTo pattern is just Dock.
            if (result.Type == CommandType.GoTo && result.Target == "dock") { result.Type = CommandType.Dock; result.Target = null; }
            return result;
        }

        static string Example(IntentPhrases.Phrase p) =>
            p.Text.Replace("#", p.Type == CommandType.Focus ? "25" : p.Type == CommandType.Move ? "10 cm" : p.Type == CommandType.App ? "2" : "90")
                  .Replace("@o", "phone").Replace("@p", "centre");

        static float Score(IntentPhrases.Phrase p, List<string> input, out float value, out string target)
        {
            value = float.NaN;
            target = null;
            var pattern = p.Text.Split(' ').Where(t => !IntentPhrases.Fillers.Contains(t)).ToList();
            var used = new bool[input.Count];
            int literals = 0, slots = 0;
            float sum = 0f;
            bool wantNumber = false;

            foreach (var t in pattern)
            {
                if (t == "#") { wantNumber = true; slots++; continue; }
                if (t == "@o" || t == "@p")
                {
                    slots++;
                    if (!FindSlot(input, used, t == "@p", out target)) return 0f;
                    continue;
                }
                literals++;
                int bestJ = -1;
                float bestSim = 0f;
                for (int j = 0; j < input.Count; j++)
                {
                    if (used[j] || TextNormaliser.IsNumber(input[j], out _)) continue;
                    float sim = TextNormaliser.Similarity(t, input[j]);
                    if (sim > bestSim) { bestSim = sim; bestJ = j; }
                }
                if (bestJ >= 0 && bestSim >= TokenMatch) { used[bestJ] = true; sum += bestSim; }
            }

            // Number slot (and the unit after it).
            float number = float.NaN;
            float unitScale = float.NaN;
            for (int j = 0; j < input.Count; j++)
            {
                if (used[j] || !TextNormaliser.IsNumber(input[j], out float n)) continue;
                if (!wantNumber) break;
                number = n;
                used[j] = true;
                if (j + 1 < input.Count && IntentPhrases.LengthUnitsToMetres.TryGetValue(input[j + 1], out float scale))
                { unitScale = scale; used[j + 1] = true; }
                break;
            }
            if (wantNumber && float.IsNaN(number)) return 0f;

            int extras = 0;
            for (int j = 0; j < input.Count; j++)
            {
                if (used[j]) continue;
                string w = input[j];
                if (IntentPhrases.Fillers.Contains(w) || IntentPhrases.OtherUnits.Contains(w)) continue;
                extras++;
            }

            int size = literals + slots;
            if (size == 0) return 0f;
            float coverage = (sum + slots) / size;
            float score = coverage * size / (size + ExtraWordCost * extras);

            float v = !float.IsNaN(number) ? number : p.Default;
            if (!float.IsNaN(v))
            {
                if (p.Type == CommandType.Move)
                    v *= float.IsNaN(unitScale) ? 0.01f : unitScale;     // centimetres unless a unit says otherwise
                v *= p.Sign;
            }
            value = v;
            return score;
        }

        // Look for an object (or, for @p, a place or an object) among the unused tokens.
        static bool FindSlot(List<string> input, bool[] used, bool placeAllowed, out string label)
        {
            label = null;
            float best = 0f;
            int bestJ = -1;
            for (int j = 0; j < input.Count; j++)
            {
                if (used[j]) continue;
                if (placeAllowed) Match(IntentPhrases.Places, input[j], j, ref best, ref bestJ, ref label);
                Match(IntentPhrases.Objects, input[j], j, ref best, ref bestJ, ref label);
            }
            if (bestJ < 0 || best < SlotMatch) { label = null; return false; }
            used[bestJ] = true;
            // "cell phone": swallow the word "phone" after "cell".
            if (label == "cell phone" && bestJ + 1 < input.Count && input[bestJ + 1] == "phone") used[bestJ + 1] = true;
            return true;
        }

        static void Match(Dictionary<string, string> vocab, string word, int j, ref float best, ref int bestJ, ref string label)
        {
            foreach (var kv in vocab)
            {
                float s = TextNormaliser.Similarity(kv.Key, word);
                if (s > best) { best = s; bestJ = j; label = kv.Value; }
            }
        }
    }
}
