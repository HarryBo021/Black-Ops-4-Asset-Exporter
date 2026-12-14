using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace CordycepBO4AssetExporter.Core
{
    /// <summary>
    /// BO4's assets without Cordycep or the game running: tools\wolffzones.exe turns each fast file into a zone image on disk
    /// (once - they're kept until the game updates), and they're read here as if they'd been loaded.
    ///
    /// A zone holds its own assets and placeholders for ones another zone has (name hash with the top bit set, nothing else).
    /// Over all the loaded zones each asset (pool + name hash) gets one winner: a real copy beats a placeholder, and among real
    /// copies the later zone wins. Every pointer to an asset (the .links file) is then set to its winner, so a pointer can be
    /// followed, or compared with the pools' headers, exactly as in Cordycep's memory.
    /// </summary>
    public sealed class WolffSource : IAssetSource
    {
        // The name hash isn't first in these (from the reader tables and Cordycep's own asset records); the rest have it at 0
        static readonly Dictionary<int, int> NameOffsets = new Dictionary<int, int> { { 3, 0x70 }, { 9, 0x20 }, { 10, 8 }, { 16, 8 }, { 22, 0x40 }, { 35, 0x18 }, { 77, 8 }, { 87, 0x1b0 }, { 116, 8 }, { 119, 0x10 }, { 121, 8 }, { 128, 8 }, { 132, 8 }, { 156, 8 } };
        public static int NameOffset(int pool) { int o; return NameOffsets.TryGetValue(pool, out o) ? o : 0; }
        // No name hash anywhere in the asset (Cordycep's records give these a hash the asset doesn't hold)
        static readonly HashSet<int> Unnamed = new HashSet<int> { 127 };

        readonly ZoneMemory memory = new ZoneMemory();
        readonly Dictionary<int, List<KeyValuePair<long, string>>> pools = new Dictionary<int, List<KeyValuePair<long, string>>>();

        public ProcessMemory Memory { get { return memory; } }
        public long Strings { get { return 0; } }
        public string Description { get; private set; }

        public List<long> GetAssetHeaders(int poolIndex)
        {
            return GetAssetsWithZones(poolIndex).Select(kv => kv.Key).ToList();
        }

        public List<KeyValuePair<long, string>> GetAssetsWithZones(int poolIndex)
        {
            List<KeyValuePair<long, string>> list;
            return pools.TryGetValue(poolIndex, out list) ? list : new List<KeyValuePair<long, string>>();
        }

        public void Dispose() { memory.Dispose(); }

        public static string CacheDir
        {
            get { return Path.Combine(AppInfo.LocalDir, "zones"); }
        }

        static string ToolsDir { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools"); } }

        /// <summary>Why it can't run with these settings, or null if it can.</summary>
        public static string Problem(CordycepSettings s)
        {
            if (string.IsNullOrWhiteSpace(s.GameDir) || !Directory.Exists(s.GameDir))
                return "The Black Ops 4 folder wasn't found. Set it in Settings ▾ > Set Black Ops 4 path.";
            if (!File.Exists(Path.Combine(ToolsDir, "wolffzones.exe")))
                return "tools\\wolffzones.exe is missing from the exporter's folder.";
            if (!File.Exists(Path.Combine(ToolsDir, "wolff_profiles", "bo4", "profile.json")))
                return "tools\\wolff_profiles\\bo4 is missing from the exporter's folder.";
            return null;
        }

        // Every fast file a name loads, in the order Cordycep loads them: itself, its 1080 / 4k texture versions, its language version
        static List<string> ZoneNames(CordycepSettings s)
        {
            var names = new List<string>();
            var ffs = (s.LoadsAllCommonFiles ? s.HandlerCommonFiles() : new List<string>()).Concat(s.LoadList);
            foreach (string ff in ffs)
            {
                names.Add(ff);
                names.Add("1080_" + ff);
                names.Add("4k_" + ff);
                if (!string.IsNullOrWhiteSpace(s.LocalePrefix)) names.Add(s.LocalePrefix.Trim() + ff);
            }
            return names.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>Converts whatever isn't on disk yet, then loads every zone the settings name. Cancelling stops the converter.</summary>
        public static WolffSource Load(CordycepSettings settings, Action<string> progress, CancellationToken token)
        {
            string dir = CacheDir;
            Directory.CreateDirectory(dir);
            DropIfStale(dir, settings);
            var names = ZoneNames(settings);
            var indexes = ZoneIndexes(dir, names);
            string missingPath = Path.Combine(dir, "missing.txt");
            var missing = new HashSet<string>(File.Exists(missingPath) ? File.ReadAllLines(missingPath) : new string[0], StringComparer.OrdinalIgnoreCase);

            // a zone image holds absolute pointers for the base it was converted with: one whose recorded base isn't its fast
            // file's base now is converted again (2026-11-10: zm_white's image had mp_urban_alt's base - index 36 - in 747k of its
            // pointers while indexes.tsv gave it 212; its Mk2-V effects / materials couldn't be read). An image from before the
            // base was recorded gets its current one.
            foreach (var n in names)
            {
                if (!File.Exists(ZonePath(dir, n))) continue;
                string want = ZoneMemory.BaseOf(indexes[n]).ToString("X"), basePath = BasePath(dir, n);
                string had = File.Exists(basePath) ? File.ReadAllText(basePath).Trim() : null;
                if (had == null) File.WriteAllText(basePath, want);
                else if (had != want) DeleteZone(dir, n);
            }

            var todo = names.Where(n => !missing.Contains(n) && !File.Exists(ZonePath(dir, n))).ToList();
            var failed = todo.Count > 0 ? Convert(settings, dir, todo, indexes, missing, missingPath, progress, token) : new List<string>();
            token.ThrowIfCancellationRequested();
            foreach (var n in todo) if (File.Exists(ZonePath(dir, n))) File.WriteAllText(BasePath(dir, n), ZoneMemory.BaseOf(indexes[n]).ToString("X"));

            var ready = names.Where(n => File.Exists(ZonePath(dir, n))).ToList();
            if (ready.Count == 0)
                throw new InvalidOperationException("None of the fast files could be read" + (failed.Count > 0 ? ": " + string.Join("; ", failed.Take(4)) : " - none of them are in the game's storage."));

            var source = new WolffSource();
            source.Problems.AddRange(failed);
            try
            {
                progress("Reading the zones…");
                source.LoadZones(dir, ready, indexes);
            }
            catch (Exception) { source.Dispose(); throw; }
            return source;
        }

        /// <summary>The fast files this load couldn't convert, with why. They're tried again on the next Load.</summary>
        public List<string> Problems { get; } = new List<string>();

        static string ZonePath(string dir, string name) { return Path.Combine(dir, name + ".zone"); }
        static string BasePath(string dir, string name) { return Path.Combine(dir, name + ".base"); } // the base its image was made for

        static void DeleteZone(string dir, string name)
        {
            foreach (var ext in new[] { ".zone", ".assets", ".links", ".base" })
            {
                string p = Path.Combine(dir, name + ext);
                if (File.Exists(p)) File.Delete(p);
            }
        }

        // A game update or a new converter makes every zone on disk old. All or nothing: a zone image another exporter window
        // has open can't be deleted, and keeping it while indexes.tsv starts over would give it another fast file's addresses
        static void DropIfStale(string dir, CordycepSettings s)
        {
            string stampPath = Path.Combine(dir, "stamp.txt");
            var build = new FileInfo(Path.Combine(s.GameDir, ".build.info"));
            var tool = new FileInfo(Path.Combine(ToolsDir, "wolffzones.exe"));
            string stamp = (build.Exists ? build.LastWriteTimeUtc.Ticks + "/" + build.Length : "") + " " + tool.Length + "/" + tool.LastWriteTimeUtc.Ticks + " " + s.GameDir.TrimEnd('\\');
            if (File.Exists(stampPath) && File.ReadAllText(stampPath) == stamp) return;
            var locked = new List<string>();
            foreach (var f in Directory.GetFiles(dir))
            {
                string n = Path.GetFileName(f);
                if (n.Equals("indexes.tsv", StringComparison.OrdinalIgnoreCase) || n.Equals("stamp.txt", StringComparison.OrdinalIgnoreCase)) continue;
                try { File.Delete(f); } catch (IOException) { locked.Add(n); } catch (UnauthorizedAccessException) { locked.Add(n); }
            }
            if (locked.Count > 0)
                throw new InvalidOperationException("The game or the converter changed, so the converted fast files have to be made again, but " +
                    locked.Count + " of them are open (another exporter window?): " + string.Join(", ", locked.Take(4)) + ". Close it and load again.");
            File.Delete(Path.Combine(dir, "indexes.tsv"));
            File.WriteAllText(stampPath, stamp);
        }

        // A fast file keeps its address range for good - its pointers are written into its zone file
        static Dictionary<string, int> ZoneIndexes(string dir, List<string> names)
        {
            string path = Path.Combine(dir, "indexes.tsv");
            var indexes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (File.Exists(path))
                foreach (var l in File.ReadAllLines(path)) { var c = l.Split('\t'); if (c.Length == 2) indexes[c[0]] = int.Parse(c[1]); }
            int next = indexes.Count == 0 ? 0 : indexes.Values.Max() + 1;
            foreach (var n in names) if (!indexes.ContainsKey(n)) indexes[n] = next++;
            File.WriteAllLines(path, indexes.Select(kv => kv.Key + "\t" + kv.Value));
            return indexes;
        }

        // One fast file failing doesn't stop the rest: gives back the ones that failed, with why. Only something that stops all of
        // them (no game storage, no reader tables) throws. Runs in batches, a Windows command line only holds so many names.
        const int BatchSize = 200;

        static List<string> Convert(CordycepSettings s, string dir, List<string> todo, Dictionary<string, int> indexes, HashSet<string> missing, string missingPath, Action<string> progress, CancellationToken token)
        {
            var left = new List<string>(todo);
            var failed = new List<string>();
            int done = 0;
            while (left.Count > 0)
            {
                var batch = left.Take(BatchSize).ToList();
                var args = new StringBuilder();
                args.AppendFormat("\"{0}\" \"{1}\" \"{2}\"", s.GameDir.TrimEnd('\\'), Path.Combine(ToolsDir, "wolff_profiles"), dir);
                foreach (var n in batch) args.AppendFormat(" {0}={1:X}", n, ZoneMemory.BaseOf(indexes[n]));
                var psi = new ProcessStartInfo(Path.Combine(ToolsDir, "wolffzones.exe"), args.ToString())
                {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = dir,
                };
                var stopping = new List<string>();
                bool noStorage = false;
                using (var p = Process.Start(psi))
                using (token.Register(() => { try { p.Kill(); } catch (Exception) { } }))
                {
                    p.ErrorDataReceived += (o, e) => { if (!string.IsNullOrEmpty(e.Data)) lock (stopping) stopping.Add(e.Data); };
                    p.BeginErrorReadLine();
                    progress("Converting fast files with Wolff (" + left.Count + " to look at)…");
                    string line;
                    while ((line = p.StandardOutput.ReadLine()) != null)
                    {
                        var c = line.Split(new[] { ' ' }, 4);
                        if (c.Length >= 2 && c[0] == "casc" && c[1] == "0") noStorage = true; // its "missing" lines below would be wrong: not remembered
                        else if (c.Length >= 3 && c[0] == "zone")
                        {
                            done++;
                            left.Remove(c[1]);
                            if (c[2] == "missing") { if (!noStorage) { missing.Add(c[1]); File.AppendAllText(missingPath, c[1] + "\r\n"); } }
                            else if (c[2] == "failed") failed.Add(c[1] + ": " + (c.Length > 3 ? c[3] : ""));
                            progress("Converting fast files with Wolff: " + c[1] + " " + c[2] + " (" + done + "/" + todo.Count + ")");
                        }
                        else if (c.Length >= 2 && c[0] == "error") lock (stopping) stopping.Add(line.Substring(6));
                    }
                    p.WaitForExit();
                    token.ThrowIfCancellationRequested();
                    if (noStorage) throw new InvalidOperationException("Wolff found no fast files in Black Ops 4's storage (" + s.GameDir + "). Is Battle.net updating it?");
                    if (left.Count > 0 && left.First() == batch[0] && stopping.Count > 0)
                        throw new InvalidOperationException("Wolff couldn't start: " + string.Join("; ", stopping.Take(4)));
                    // it stopped part way (ran out of memory...): that's the next one's fault, carry on after it
                    if (p.ExitCode != 0 && left.Intersect(batch).Any())
                    {
                        string stuck = left.Intersect(batch).First();
                        left.Remove(stuck);
                        done++;
                        failed.Add(stuck + ": the converter stopped on it (exit code " + p.ExitCode + ")");
                    }
                }
            }
            return failed;
        }

        struct Instance { public int Pool; public long Pos, Hash; public bool Temp; }

        void LoadZones(string dir, List<string> names, Dictionary<string, int> indexes)
        {
            // every zone's assets, then one winner per pool + name hash
            var mapped = new List<KeyValuePair<ZoneMemory.Zone, List<Instance>>>();
            var winners = new Dictionary<long, long>[256];
            for (int i = 0; i < winners.Length; i++) winners[i] = new Dictionary<long, long>();
            var zoneOf = new Dictionary<long, string>();
            foreach (var name in names)
            {
                var z = memory.Map(name, ZonePath(dir, name), indexes[name]);
                var list = ReadInstances(z, Path.Combine(dir, name + ".assets"));
                mapped.Add(new KeyValuePair<ZoneMemory.Zone, List<Instance>>(z, list));
                foreach (var a in list)
                {
                    if (a.Pool >= winners.Length || a.Hash == 0) continue;
                    var w = winners[a.Pool];
                    if (a.Temp && w.ContainsKey(a.Hash)) continue; // a placeholder never replaces what's there
                    w[a.Hash] = z.Base + a.Pos;
                    zoneOf[z.Base + a.Pos] = name;
                }
            }
            for (int pool = 0; pool < winners.Length; pool++)
                if (winners[pool].Count > 0)
                    pools[pool] = winners[pool].Values.Select(h => new KeyValuePair<long, string>(h, zoneOf[h])).ToList(); // first seen first, as a pool's list

            // every pointer to an asset -> that asset's winner
            foreach (var kv in mapped)
            {
                var z = kv.Key;
                string links = Path.Combine(dir, z.Name + ".links");
                if (!File.Exists(links) || z.Size == 0) continue;
                var targets = new Dictionary<long, long>(kv.Value.Count);
                foreach (var a in kv.Value)
                {
                    long win;
                    if (a.Pool < winners.Length && a.Hash != 0 && winners[a.Pool].TryGetValue(a.Hash, out win)) targets[a.Pos] = win;
                }
                byte[] bytes = File.ReadAllBytes(links);
                long data = z.Data.ToInt64();
                for (int i = 0; i + 16 <= bytes.Length; i += 16)
                {
                    long field = BitConverter.ToInt64(bytes, i), target = BitConverter.ToInt64(bytes, i + 8), win;
                    if (field < 0 || field + 8 > z.Size || !targets.TryGetValue(target, out win)) continue;
                    var at = new IntPtr(data + field);
                    if (Marshal.ReadInt64(at) != win) Marshal.WriteInt64(at, win);
                }
            }
            Description = "zones (Wolff): " + names.Count + " fast files" + (Problems.Count > 0 ? ", " + Problems.Count + " failed" : "");
        }

        static List<Instance> ReadInstances(ZoneMemory.Zone z, string path)
        {
            var list = new List<Instance>();
            if (!File.Exists(path) || z.Size == 0) return list;
            long data = z.Data.ToInt64();
            foreach (var line in File.ReadLines(path))
            {
                var c = line.Split('\t');
                int pool = int.Parse(c[0]);
                long pos = long.Parse(c[1]);
                int no = NameOffset(pool);
                if (pos < 0 || pos + no + 8 > z.Size) continue;
                long raw = Marshal.ReadInt64(new IntPtr(data + pos + no));
                if (Unnamed.Contains(pool)) list.Add(new Instance { Pool = pool, Pos = pos, Hash = z.Base + pos }); // each one is its own asset
                else list.Add(new Instance { Pool = pool, Pos = pos, Hash = raw & 0x7FFFFFFFFFFFFFFFL, Temp = raw < 0 });
            }
            return list;
        }
    }
}
