using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace IronKnuckle.Core
{
    public enum Lang { TR = 0, EN = 1 }

    /// <summary>
    /// Turkish language support. The game's texts are written in English at the source; Loc turns them into Turkish
    /// on the way to the screen: first by exact match, then by replacing known phrases (longest first), so composed
    /// strings such as "CONTRACT T1: Land 3 Counters (0/3) -> +160 Scrap" are translated too.
    /// </summary>
    public static class Loc
    {
        private const string PrefKey = "ik_lang";
        private static readonly CultureInfo Tr = new CultureInfo("tr-TR");
        private static Lang current = Lang.TR;
        private static bool loaded;
        private static Dictionary<string, string> exact;
        private static List<KeyValuePair<string, string>> phrases;
        private static List<KeyValuePair<Regex, string>> patterns;
        private static readonly Dictionary<string, string> cache = new Dictionary<string, string>(512);

        public static System.Action Changed;

        public static Lang Current
        {
            get { EnsureLoaded(); return current; }
            set
            {
                EnsureLoaded();
                if (current == value) return;
                current = value;
                PlayerPrefs.SetInt(PrefKey, (int)value);
                PlayerPrefs.Save();
                cache.Clear();
                Changed?.Invoke();
            }
        }

        public static bool IsTurkish => Current == Lang.TR;

        public static void Toggle() => Current = current == Lang.TR ? Lang.EN : Lang.TR;

        private static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            current = (Lang)PlayerPrefs.GetInt(PrefKey, (int)Lang.TR);
            exact = new Dictionary<string, string>(1024);
            var list = new List<KeyValuePair<string, string>>(1024);
            patterns = new List<KeyValuePair<Regex, string>>();
            foreach (var pair in LocData.Pairs)
            {
                if (pair[0].Contains("{#}"))
                {
                    // "Land {#} Counters" => "{#} Karsi saldiri isabet ettir": {#} is any run of digits.
                    var parts = pair[0].Split(new[] { "{#}" }, System.StringSplitOptions.None);
                    for (int k = 0; k < parts.Length; k++) parts[k] = Regex.Escape(parts[k]);
                    string rx = @"(?<!\w)" + string.Join(@"(\d+)", parts) + @"(?!\w)";
                    string rep = pair[1].Replace("{#}", "$1");
                    patterns.Add(new KeyValuePair<Regex, string>(new Regex(rx, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), rep));
                    continue;
                }
                string key = pair[0].ToLowerInvariant();
                if (!exact.ContainsKey(key)) exact[key] = pair[1];
                list.Add(new KeyValuePair<string, string>(pair[0], pair[1]));
            }
            list.Sort((a, b) => b.Key.Length.CompareTo(a.Key.Length));
            phrases = list;
        }

        /// <summary>Translates a UI string. English mode and unknown text pass through unchanged.</summary>
        public static string T(string en)
        {
            if (string.IsNullOrEmpty(en)) return en;
            EnsureLoaded();
            if (current == Lang.EN) return en;
            if (cache.TryGetValue(en, out var hit)) return hit;
            string result = Translate(en);
            if (cache.Count > 4000) cache.Clear();
            cache[en] = result;
            return result;
        }

        /// <summary>Same as T but formats afterwards: Loc.F("Win {0} bouts", n).</summary>
        public static string F(string en, params object[] args) => string.Format(T(en), args);

        public static bool HasLetters(string s)
        {
            for (int i = 0; i < s.Length; i++) if (char.IsLetter(s[i])) return true;
            return false;
        }

        private static string Translate(string src)
        {
            if (!HasLetters(src)) return src;
            string trimmed = src.Trim();
            if (exact.TryGetValue(trimmed.ToLowerInvariant(), out var direct))
                return src.Replace(trimmed, MatchCase(trimmed, direct));

            string s = src;
            for (int q = 0; q < patterns.Count; q++) s = patterns[q].Key.Replace(s, patterns[q].Value);
            for (int p = 0; p < phrases.Count; p++)
            {
                string en = phrases[p].Key;
                if (s.Length < en.Length) continue;
                int from = 0;
                while (true)
                {
                    int i = s.IndexOf(en, from, System.StringComparison.OrdinalIgnoreCase);
                    if (i < 0) break;
                    bool leftOk = i == 0 || !char.IsLetter(s[i - 1]);
                    int end = i + en.Length;
                    bool rightOk = end >= s.Length || !char.IsLetter(s[end]);
                    if (!leftOk || !rightOk) { from = i + 1; continue; }
                    string found = s.Substring(i, en.Length);
                    string rep = MatchCase(found, phrases[p].Value);
                    s = s.Substring(0, i) + rep + s.Substring(end);
                    from = i + rep.Length;
                }
            }
            return s;
        }

        // ALL-CAPS source stays ALL-CAPS (Turkish aware: i -> İ), otherwise the written case is kept.
        private static string MatchCase(string source, string tr)
        {
            bool hasLower = false, hasUpper = false;
            for (int i = 0; i < source.Length; i++)
            {
                if (char.IsLower(source[i])) hasLower = true;
                else if (char.IsUpper(source[i])) hasUpper = true;
            }
            if (hasUpper && !hasLower && source.Length > 1) return tr.ToUpper(Tr);
            return tr;
        }
    }
}
