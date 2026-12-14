using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace CordycepBO4AssetExporter.Core
{
    // ---- AI accuracy graphs. BO4 weapon asset: names W+0x800 (AI vs AI) / W+0x810 (AI vs player) (debug accuracyGraphName[2];
    // hashes of the bare file name, "assault_rifle.accu"), knots W+0x938 / W+0x940 (vec2 arrays, originals at 0x950 / 0x958),
    // knot counts W+0x1384 / W+0x1388. BO4's AR AI-vs-AI graph is BO3's aivsai\assault_rifle.accu exactly.
    //
    // BO3 reads them from share\raw\accuracy\aivsai\<name> and aivsplayer\<name> (WEAPONACCUFILE, count, "x y" lines). A file
    // that's already there is never overwritten: the same knots -> the GDT points at it as it is; different knots (BO3 stock or
    // the mod's own) -> the BO4 graph goes to t8_<name> instead.
    public sealed partial class Bo4AssetExporter
    {
        public const string AccuracyFolder = "share\\raw\\accuracy";
        static readonly string[] AccuracySubfolders = { "aivsai", "aivsplayer" };

        string accuracyRoot;                                                       // <export folder>\share\raw\accuracy
        readonly Dictionary<string, float[]> usedAccuracy = new Dictionary<string, float[]>(StringComparer.OrdinalIgnoreCase); // "aivsai\x.accu" -> knots

        /// <summary>The export folder (the BO3 root): accuracy graphs already in its share\raw\accuracy are reused, not overwritten.</summary>
        public void SetOutputRoot(string root)
        {
            accuracyRoot = string.IsNullOrEmpty(root) ? null : Path.Combine(root, AccuracyFolder);
            outputRoot = string.IsNullOrEmpty(root) ? null : root;
        }

        string outputRoot; // the export folder (BO3 root)

        /// <summary>Knots (x0, y0, x1, y1, ...) of one of a weapon's two graphs, or null.</summary>
        float[] AccuracyKnots(Block w, int graph)
        {
            long p = w.Ptr(0x938 + 8 * graph);
            int n = w.Int(0x1384 + 4 * graph);
            if (!Plausible(p) || n < 1 || n > 64) return null;
            var b = Read(p, n * 8);
            var k = new float[n * 2];
            for (int j = 0; j < k.Length; j++) k[j] = b.Float(j * 4);
            return k;
        }

        /// <summary>The GDT value for one of a weapon's accuracy graphs ("" without one) - noted so its .accu is written.</summary>
        string Bo3AccuracyGraph(Block w, int graph)
        {
            long h = w.Hash(0x800 + 0x10 * graph) & 0x7FFFFFFFFFFFFFFFL;
            if (h == 0) return "";
            string name = N(h);
            if (!name.EndsWith(".accu", StringComparison.OrdinalIgnoreCase)) name += ".accu"; // hash_<hex>.accu when unnamed
            float[] knots;
            try { knots = AccuracyKnots(w, graph); } catch (Exception) { knots = null; }
            if (knots == null) return name; // the name alone (BO3's linker needs the file)
            name = AccuracyFileName(AccuracySubfolders[graph], name, knots);
            usedAccuracy[Path.Combine(AccuracySubfolders[graph], name)] = knots;
            return name;
        }

        // the BO4 name, or t8_<name> when a different graph already has that name in the export folder
        string AccuracyFileName(string sub, string name, float[] knots)
        {
            if (accuracyRoot == null) return name;
            float[] there = ReadAccuFile(Path.Combine(accuracyRoot, sub, name));
            return there == null || SameKnots(there, knots) ? name : "t8_" + name;
        }

        /// <summary>Accuracy graphs the weapons exported since the last call use ("aivsai\x.accu" -> knots).</summary>
        public Dictionary<string, float[]> TakeUsedAccuracy() { var d = new Dictionary<string, float[]>(usedAccuracy, StringComparer.OrdinalIgnoreCase); usedAccuracy.Clear(); return d; }

        /// <summary>Writes these graphs under folder (share\raw\accuracy). A file that exists with other knots is left alone
        /// unless it's one of ours (t8_). Returns the number of files written (identical ones are skipped).</summary>
        public int WriteAccuracyFiles(Dictionary<string, float[]> graphs, string folder)
        {
            int n = 0;
            foreach (var g in graphs)
            {
                string path = Path.Combine(folder, g.Key);
                float[] there = ReadAccuFile(path);
                if (there != null && (SameKnots(there, g.Value) || !Path.GetFileName(path).StartsWith("t8_", StringComparison.OrdinalIgnoreCase))) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, AccuFile(g.Value), new UTF8Encoding(false));
                n++;
            }
            return n;
        }

        // ---- the list's ACCU entries: every accuracy graph the loaded weapons use, named as their weapon GDTs name them
        List<KeyValuePair<string, float[]>> accuracyGraphs = new List<KeyValuePair<string, float[]>>();

        /// <summary>One list entry per accuracy graph ("aivsai/assault_rifle.accu"; Header = its index here).</summary>
        public List<Bo4Asset> AccuracyAssets(IEnumerable<long> weaponHeaders, Func<long, string> zoneOf = null)
        {
            var graphs = new Dictionary<string, float[]>(StringComparer.OrdinalIgnoreCase);
            var users = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var zones = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (long h in weaponHeaders)
            {
                Block w;
                try { w = Read(h, 0x1560); } catch (Exception) { continue; }
                for (int g = 0; g < 2; g++)
                {
                    long nh = w.Hash(0x800 + 0x10 * g) & 0x7FFFFFFFFFFFFFFFL;
                    float[] knots;
                    try { knots = nh == 0 ? null : AccuracyKnots(w, g); } catch (Exception) { knots = null; }
                    if (knots == null) continue;
                    string name = N(nh);
                    if (!name.EndsWith(".accu", StringComparison.OrdinalIgnoreCase)) name += ".accu";
                    string key = AccuracySubfolders[g] + "/" + AccuracyFileName(AccuracySubfolders[g], name, knots);
                    if (!graphs.ContainsKey(key)) graphs[key] = knots;
                    int n; users.TryGetValue(key, out n); users[key] = n + 1;
                    List<string> zl; if (!zones.TryGetValue(key, out zl)) zones[key] = zl = new List<string>(); if (zoneOf != null) zl.Add(zoneOf(h));
                }
            }
            accuracyGraphs = graphs.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase).ToList();
            var list = new List<Bo4Asset>();
            for (int i = 0; i < accuracyGraphs.Count; i++)
            {
                string key = accuracyGraphs[i].Key;
                dict.Add(key);
                list.Add(new Bo4Asset { Type = Bo4AssetType.Accuracy, Header = i, NameHash = HashDictionary.Hash(key),
                    Info = (accuracyGraphs[i].Value.Length / 2) + " knots, used by " + users[key] + " weapon graph" + (users[key] == 1 ? "" : "s"),
                    Zone = ZoneSummary(zones[key]) });
            }
            return list;
        }

        /// <summary>The zones a list entry built from many assets comes from: up to three names, then "+N more".</summary>
        static string ZoneSummary(IEnumerable<string> zones)
        {
            var z = zones.Where(s => !string.IsNullOrEmpty(s)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s => s, StringComparer.OrdinalIgnoreCase).ToList();
            return z.Count <= 3 ? string.Join(", ", z) : string.Join(", ", z.Take(3)) + " +" + (z.Count - 3) + " more";
        }

        string ExportAccuracyGraph(long index) { return index >= 0 && index < accuracyGraphs.Count ? AccuFile(accuracyGraphs[(int)index].Value) : ""; }

        /// <summary>Writes one ACCU list entry under folder (share\raw\accuracy), never over a different existing file.</summary>
        public int WriteAccuracyAsset(Bo4Asset a, string folder)
        {
            if (a.Header < 0 || a.Header >= accuracyGraphs.Count) return 0;
            var g = accuracyGraphs[(int)a.Header];
            return WriteAccuracyFiles(new Dictionary<string, float[]> { { g.Key.Replace('/', Path.DirectorySeparatorChar), g.Value } }, folder);
        }

        /// <summary>Every loaded weapon's accuracy graphs into folder (share\raw\accuracy\aivsai / aivsplayer), with the
        /// same naming as the weapon export. Returns the number of files written.</summary>
        public int DumpAllAccuracy(IEnumerable<long> weaponHeaders, string folder)
        {
            string keep = accuracyRoot;
            accuracyRoot = folder;
            try
            {
                var all = new Dictionary<string, float[]>(StringComparer.OrdinalIgnoreCase);
                foreach (long h in weaponHeaders)
                {
                    Block w;
                    try { w = Read(h, 0x1560); } catch (Exception) { continue; }
                    for (int g = 0; g < 2; g++)
                    {
                        long nh = w.Hash(0x800 + 0x10 * g) & 0x7FFFFFFFFFFFFFFFL;
                        float[] knots;
                        try { knots = nh == 0 ? null : AccuracyKnots(w, g); } catch (Exception) { knots = null; }
                        if (knots == null) continue;
                        string name = N(nh);
                        if (!name.EndsWith(".accu", StringComparison.OrdinalIgnoreCase)) name += ".accu";
                        string key = Path.Combine(AccuracySubfolders[g], AccuracyFileName(AccuracySubfolders[g], name, knots));
                        if (!all.ContainsKey(key)) all[key] = knots;
                    }
                }
                return WriteAccuracyFiles(all, folder);
            }
            finally { accuracyRoot = keep; }
        }

        static float[] ReadAccuFile(string path)
        {
            if (!File.Exists(path)) return null;
            var l = new List<float>();
            foreach (var line in File.ReadAllLines(path).Skip(1))
            {
                var p = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                float x, y;
                if (p.Length == 2 && float.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x) && float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y)) { l.Add(x); l.Add(y); }
            }
            return l.ToArray();
        }

        // the files hold 4 decimals
        static bool SameKnots(float[] a, float[] b) { return a.Length == b.Length && a.Zip(b, (p, q) => Math.Abs(p - q) < 0.00006f).All(t => t); }

        static string AccuFile(float[] k)
        {
            var sb = new StringBuilder("WEAPONACCUFILE\r\n\r\n");
            sb.Append(k.Length / 2).Append("\r\n");
            for (int j = 0; j + 1 < k.Length; j += 2)
                sb.Append(k[j].ToString("0.0000", CultureInfo.InvariantCulture)).Append(' ').Append(k[j + 1].ToString("0.0000", CultureInfo.InvariantCulture)).Append("\r\n");
            return sb.Append("\r\n").ToString();
        }
    }
}
