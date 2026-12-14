using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace CordycepBO4AssetExporter.Core
{
    /// <summary>
    /// Effects' runner links Cordycep can't give (its BO4 loader points every runner at one empty placeholder), captured once
    /// from the running game and kept, so exports never need the game (user, 2026-11-02):
    ///   dictionaries\bo4_fx_runner_slots.tsv - the runner slots Cordycep's loads leave as placeholders (written on Load:
    ///     effect hash, element, visual) - what a capture looks for;
    ///   dictionaries\bo4_fx_runners.tsv - captured links (effect hash, element, visual, runner effect hash), names after
    ///     them for reading.
    /// A link is fixed game data (BO4 isn't updated any more), so captures from every map add up.
    /// </summary>
    public static class Bo4FxRunners
    {
        public const string SlotsFile = "bo4_fx_runner_slots.tsv", RunnersFile = "bo4_fx_runners.tsv";

        static readonly object sync = new object();
        static readonly Dictionary<Tuple<long, int, int>, long> runners = new Dictionary<Tuple<long, int, int>, long>();
        static readonly HashSet<Tuple<long, int, int>> slots = new HashSet<Tuple<long, int, int>>();
        static bool loaded;

        static string Dir { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dictionaries"); } }

        static long Hex(string s) { return Convert.ToInt64(s.Trim(), 16) & 0x7FFFFFFFFFFFFFFFL; }

        static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            foreach (var cols in Rows(Path.Combine(Dir, RunnersFile)))
                try { if (cols.Length >= 4) runners[Tuple.Create(Hex(cols[0]), int.Parse(cols[1]), int.Parse(cols[2]))] = Hex(cols[3]); } catch (Exception) { }
            foreach (var cols in Rows(Path.Combine(Dir, SlotsFile)))
                try { if (cols.Length >= 3) slots.Add(Tuple.Create(Hex(cols[0]), int.Parse(cols[1]), int.Parse(cols[2]))); } catch (Exception) { }
        }

        static IEnumerable<string[]> Rows(string path)
        {
            if (!File.Exists(path)) yield break;
            foreach (var line in File.ReadAllLines(path))
                if (line.Length > 0 && !line.StartsWith("#")) yield return line.Split('\t');
        }

        /// <summary>The runner effect captured for this effect's element / visual (0: none).</summary>
        public static long Get(long fxHash, int elem, int visual)
        {
            lock (sync)
            {
                EnsureLoaded();
                long r;
                return runners.TryGetValue(Tuple.Create(fxHash & 0x7FFFFFFFFFFFFFFFL, elem, visual), out r) ? r : 0;
            }
        }

        public static int CapturedCount { get { lock (sync) { EnsureLoaded(); return runners.Count; } } }
        public static int SlotCount { get { lock (sync) { EnsureLoaded(); return slots.Count; } } }

        /// <summary>The placeholder slots no capture has filled yet.</summary>
        public static List<Tuple<long, int, int>> Missing()
        {
            lock (sync) { EnsureLoaded(); return slots.Where(s => !runners.ContainsKey(s)).ToList(); }
        }

        /// <summary>Adds the placeholder slots a Cordycep load has (kept across loads); returns how many were new.</summary>
        public static int AddSlots(IEnumerable<Tuple<long, int, int>> found)
        {
            lock (sync)
            {
                EnsureLoaded();
                int n = 0;
                foreach (var s in found) if (slots.Add(Tuple.Create(s.Item1 & 0x7FFFFFFFFFFFFFFFL, s.Item2, s.Item3))) n++;
                if (n > 0)
                {
                    var sb = new StringBuilder("# effect hash\telement\tvisual - runner slots Cordycep leaves as its empty placeholder (Load adds them; Capture from game fills them)\r\n");
                    foreach (var s in slots.OrderBy(s => s.Item1).ThenBy(s => s.Item2).ThenBy(s => s.Item3))
                        sb.Append(s.Item1.ToString("x16")).Append('\t').Append(s.Item2).Append('\t').Append(s.Item3).Append("\r\n");
                    Directory.CreateDirectory(Dir);
                    File.WriteAllText(Path.Combine(Dir, SlotsFile), sb.ToString(), new UTF8Encoding(false));
                }
                return n;
            }
        }

        /// <summary>Adds captured links (a capture never removes or changes one already there); returns how many were new.</summary>
        public static int AddRunners(IEnumerable<KeyValuePair<Tuple<long, int, int>, long>> found, HashDictionary dict)
        {
            lock (sync)
            {
                EnsureLoaded();
                int n = 0;
                foreach (var kv in found)
                {
                    if (kv.Value == 0 || runners.ContainsKey(kv.Key)) continue;
                    runners[kv.Key] = kv.Value & 0x7FFFFFFFFFFFFFFFL;
                    n++;
                }
                if (n > 0)
                {
                    var sb = new StringBuilder("# effect hash\telement\tvisual\trunner effect hash\teffect\trunner effect - captured from the running game (Capture from game)\r\n");
                    foreach (var kv in runners.OrderBy(r => r.Key.Item1).ThenBy(r => r.Key.Item2).ThenBy(r => r.Key.Item3))
                        sb.Append(kv.Key.Item1.ToString("x16")).Append('\t').Append(kv.Key.Item2).Append('\t').Append(kv.Key.Item3).Append('\t')
                          .Append(kv.Value.ToString("x16")).Append('\t').Append(dict.Name(kv.Key.Item1)).Append('\t').Append(dict.Name(kv.Value)).Append("\r\n");
                    Directory.CreateDirectory(Dir);
                    File.WriteAllText(Path.Combine(Dir, RunnersFile), sb.ToString(), new UTF8Encoding(false));
                }
                return n;
            }
        }
    }
}
