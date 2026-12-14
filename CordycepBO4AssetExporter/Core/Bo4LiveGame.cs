using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;

namespace CordycepBO4AssetExporter.Core
{
    /// <summary>
    /// The running Black Ops 4 (BlackOps4.exe), read only - like Greyhound / HydraX: the process is opened for reading and
    /// its memory copied out; nothing is written, injected or hooked. Used to fill what Cordycep can't link: its BO4 loader
    /// points every effect's runner elements at one empty placeholder, while the game's own effects point at the real
    /// spawned effects (the Cordite's muzzle flashes -> fx8_muz_sm_gas_1p + fx8_muz_md_smk_1p; checked 2026-11-02).
    ///
    /// Finding assets: the exe's writable data holds sorted runs of {name hash, 0, header} lookup entries (~23,700 in a
    /// zombies match; the effects named in the game's tables among them) - read in about a second, no offsets needed, so a
    /// game update doesn't break it. An entry counts only when its header starts with that name hash.
    /// </summary>
    public sealed class Bo4LiveGame : IDisposable
    {
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int access, bool inherit, int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll")] static extern int VirtualQueryEx(IntPtr process, IntPtr address, out MemoryInfo info, int length);

        [StructLayout(LayoutKind.Sequential)]
        struct MemoryInfo { public IntPtr Base, AllocBase; public uint AllocProtect, Pad0; public IntPtr Size; public uint State, Protect, Type, Pad1; }

        const uint MemCommit = 0x1000, MemImage = 0x1000000, MemPrivate = 0x20000, PageWritable = 0x44; // PAGE_READWRITE | PAGE_WRITECOPY

        public ProcessMemory Memory { get; private set; }
        readonly Dictionary<long, List<long>> lookup = new Dictionary<long, List<long>>();
        // the lookup runs in the order they sit in the exe - each one a single asset type (models, weapons, anims, effects...)
        readonly List<List<KeyValuePair<long, long>>> runs = new List<List<KeyValuePair<long, long>>>();
        Process process;

        /// <summary>The running game, or null when BlackOps4.exe isn't running.</summary>
        public static Bo4LiveGame Attach()
        {
            var p = Process.GetProcessesByName("BlackOps4").FirstOrDefault();
            if (p == null) return null;
            var g = new Bo4LiveGame { Memory = new ProcessMemory(p.Id), process = p };
            g.ReadLookup(p.Id);
            return g;
        }

        /// <summary>How many assets the game's lookup entries name.</summary>
        public int Count { get { return lookup.Count; } }

        /// <summary>False once the game has closed.</summary>
        public bool Running { get { try { return process != null && !process.HasExited; } catch (Exception) { return false; } } }

        /// <summary>A guess at the map the game has loaded, from its effects' maps/&lt;map&gt;/ folders ("game" when none) - only
        /// a guess: Voyage's effects have no maps/zm_zodt8/ folder, so it came out as zm_escape (3 leftover effects, 2026-11-03).</summary>
        public string MapName(HashDictionary dict)
        {
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (string n in lookup.Keys.Select(h => dict.Name(h)))
            {
                if (!n.StartsWith("maps/")) continue;
                int s = n.IndexOf('/', 5);
                if (s <= 5) continue;
                string m = n.Substring(5, s - 5); int c; counts.TryGetValue(m, out c); counts[m] = c + 1;
            }
            return counts.Count == 0 ? "game" : counts.OrderByDescending(kv => kv.Value).First().Key;
        }

        /// <summary>Writes the lookup table: path (run, index, name hash, name, whether the game's header starts with that
        /// hash) and path minus .tsv + .summary.txt (each run's size and sample names). Returns the summary.</summary>
        public string WriteLookup(string path, HashDictionary dict, string map)
        {
            var rows = new System.Text.StringBuilder("run\tindex\thash\tname\theader_matches\r\n");
            var summary = new System.Text.StringBuilder();
            int named = 0;
            for (int r = 0; r < runs.Count; r++)
            {
                int runNamed = 0; var samples = new List<string>();
                for (int j = 0; j < runs[r].Count; j++)
                {
                    long hash = runs[r][j].Key, p = runs[r][j].Value;
                    string n = dict.Name(hash);
                    if (!n.StartsWith("hash_")) { runNamed++; if (samples.Count < 6) samples.Add(n); }
                    bool match; try { match = (Memory.ReadInt64(p) & 0x7FFFFFFFFFFFFFFFL) == hash; } catch (Exception) { match = false; }
                    rows.Append(r).Append('\t').Append(j).Append('\t').Append(hash.ToString("x16")).Append('\t').Append(n).Append('\t').Append(match ? "1" : "0").Append("\r\n");
                }
                named += runNamed;
                summary.AppendFormat("run {0}: {1} entries, {2} named - {3}\r\n", r, runs[r].Count, runNamed, string.Join(", ", samples));
            }
            string head = string.Format("{0}, {1} - {2} entries in {3} runs, {4} named\r\n", map, DateTime.Now.ToString("yyyy-MM-dd HH:mm"), runs.Sum(r => r.Count), runs.Count, named);
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            var utf8 = new System.Text.UTF8Encoding(false);
            System.IO.File.WriteAllText(path, rows.ToString(), utf8);
            System.IO.File.WriteAllText(System.IO.Path.ChangeExtension(path, ".summary.txt"), head + summary, utf8);
            return head + summary;
        }

        static bool HeapPointer(long p) { return p > 0x10000 && p < 0x7FF000000000 && (p & 7) == 0; }

        void ReadLookup(int pid)
        {
            IntPtr h = OpenProcess(0x0410, false, pid); // PROCESS_QUERY_INFORMATION | PROCESS_VM_READ
            if (h == IntPtr.Zero) return;
            try
            {
                long addr = 0; MemoryInfo m;
                while (VirtualQueryEx(h, new IntPtr(addr), out m, Marshal.SizeOf(typeof(MemoryInfo))) != 0)
                {
                    long b = m.Base.ToInt64(), s = m.Size.ToInt64();
                    if (m.State == MemCommit && m.Type == MemImage && (m.Protect & PageWritable) != 0 && s < 0x40000000)
                    {
                        byte[] d = null;
                        try { d = Memory.Read(b, (int)s); } catch (Exception) { }
                        if (d != null) ScanLookup(d);
                    }
                    addr = b + s;
                    if (addr <= 0 || addr >= 0x7FFFFFFFFFFF) break;
                }
            }
            finally { CloseHandle(h); }
        }

        // runs of 8+ ascending {hash, 0, heap pointer} entries
        void ScanLookup(byte[] d)
        {
            for (int i = 0; i + 0x18 <= d.Length; i += 8)
            {
                int k = 0; long prev = 0;
                while (i + (k + 1) * 0x18 <= d.Length)
                {
                    int o = i + k * 0x18;
                    long hash = BitConverter.ToInt64(d, o), zero = BitConverter.ToInt64(d, o + 8), p = BitConverter.ToInt64(d, o + 16);
                    if (hash == 0 || zero != 0 || !HeapPointer(p) || (k > 0 && (ulong)hash <= (ulong)prev)) break;
                    prev = hash; k++;
                }
                if (k < 8) continue;
                var run = new List<KeyValuePair<long, long>>(k);
                for (int j = 0; j < k; j++)
                {
                    int o = i + j * 0x18;
                    long hash = BitConverter.ToInt64(d, o) & 0x7FFFFFFFFFFFFFFFL, header = BitConverter.ToInt64(d, o + 16);
                    List<long> l;
                    if (!lookup.TryGetValue(hash, out l)) lookup[hash] = l = new List<long>();
                    l.Add(header);
                    run.Add(new KeyValuePair<long, long>(hash, header));
                }
                runs.Add(run);
                i += k * 0x18 - 8;
            }
        }

        /// <summary>
        /// Every address in the game's readable memory holding one of these name hashes (an asset header starts with its
        /// name hash - other copies and references turn up too; the caller checks them). Reads all committed memory once,
        /// ~11 GB in a zombies match, about 2 minutes.
        /// </summary>
        public Dictionary<long, List<long>> ScanForHashes(HashSet<long> hashes, Func<bool> cancelled, Action<string> progress)
        {
            var found = new Dictionary<long, List<long>>();
            if (hashes.Count == 0 || process == null) return found;
            IntPtr h = OpenProcess(0x0410, false, process.Id);
            if (h == IntPtr.Zero) return found;
            try
            {
                var regions = new List<KeyValuePair<long, long>>();
                long addr = 0; MemoryInfo m;
                while (VirtualQueryEx(h, new IntPtr(addr), out m, Marshal.SizeOf(typeof(MemoryInfo))) != 0)
                {
                    long b = m.Base.ToInt64(), s = m.Size.ToInt64();
                    // committed private memory (the game's heaps, where its assets live), not a guard / no-access page,
                    // readable - never mapped files or the exe: reading those pulls game data files into RAM, which on a
                    // 16 GB PC helped crash the game (Blackout, IX - 2026-11-03)
                    if (m.State == MemCommit && m.Type == MemPrivate && (m.Protect & 0x100) == 0 && (m.Protect & 0x66) != 0) regions.Add(new KeyValuePair<long, long>(b, s));
                    addr = b + s;
                    if (addr <= 0 || addr >= 0x7FFFFFFFFFFF) break;
                }
                long total = regions.Sum(r => r.Value), done = 0;
                foreach (var r in regions)
                    for (long o = 0; o < r.Value; o += 0x1000000)
                    {
                        if (cancelled != null && cancelled()) return found;
                        int len = (int)Math.Min(0x1000000, r.Value - o);
                        done += len;
                        byte[] d;
                        try { d = Memory.Read(r.Key + o, len); } catch (Exception) { continue; }
                        for (int i = 0; i + 8 <= len; i += 8)
                        {
                            long v = BitConverter.ToInt64(d, i) & 0x7FFFFFFFFFFFFFFFL;
                            if (!hashes.Contains(v)) continue;
                            List<long> l;
                            if (!found.TryGetValue(v, out l)) found[v] = l = new List<long>();
                            l.Add(r.Key + o + i);
                        }
                        if (progress != null) progress(string.Format("Searching the game's memory for the effects: {0}/{1} MB", done / 1048576, total / 1048576));
                    }
            }
            finally { CloseHandle(h); }
            return found;
        }

        /// <summary>The game's header of the asset with this name hash (it starts with the hash), or 0.</summary>
        public long Find(long hash)
        {
            List<long> l;
            if (!lookup.TryGetValue(hash & 0x7FFFFFFFFFFFFFFFL, out l)) return 0;
            foreach (long p in l)
                try { if ((Memory.ReadInt64(p) & 0x7FFFFFFFFFFFFFFFL) == (hash & 0x7FFFFFFFFFFFFFFFL)) return p; } catch (Exception) { }
            return 0;
        }

        public void Dispose()
        {
            if (Memory != null) Memory.Dispose();
            Memory = null;
        }
    }
}
