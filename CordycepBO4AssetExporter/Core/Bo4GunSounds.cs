using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace CordycepBO4AssetExporter.Core
{
    // ------------------------------------------------------------------ gun sound aliases (2026-11-18, user)
    // Exporting a gun also writes the sound aliases it uses: one alias CSV for that gun (share\raw\sound\aliases\<gun folder>.csv)
    // and - Weapons tab > Settings - the same rows merged into a combined CSV (t8_weapons.csv) people can add once. The audio goes
    // to sound_assets like a sound bank's (Settings > Also export sound files).
    //
    // BO3 alias names: a BO4 alias with the same name as one of BO3's plays BO3's sound in game (22,196 BO4 aliases, 4,140 share a
    // BO3 name, 1,599 of them with other audio). The user's rule: EVERY clashing name is written as <name>_t8 with BO4's own
    // settings - here, and wherever the exporter writes an alias name (weapon sound keys, shared weapon sounds, entity sound
    // impacts, surface sound defs, effect element sounds, anim sound notetracks, sound bank CSVs), so they all agree. BO3's names:
    // dictionaries\bo3_sound_alias_names.txt (zombies + core zones of a HydraX dump of the game, 31,434 names).
    public sealed partial class Bo4AssetExporter
    {
        public const string CombinedAliasCsv = "t8_weapons.csv";
        static HashSet<string> bo3AliasNames;
        static readonly object bo3AliasLock = new object();

        static HashSet<string> Bo3AliasNames
        {
            get
            {
                lock (bo3AliasLock)
                {
                    if (bo3AliasNames != null) return bo3AliasNames;
                    var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dictionaries", "bo3_sound_alias_names.txt");
                    if (File.Exists(path))
                        foreach (var line in File.ReadLines(path))
                        {
                            string n = line.Trim();
                            if (n.Length > 0 && !n.StartsWith("#")) set.Add(n);
                        }
                    return bo3AliasNames = set;
                }
            }
        }

        // BO3's stock audio file paths (dictionaries\bo3_sound_files.txt, every FileSpec of the same HydraX dump, 41,869 paths).
        // A BO4 file at one of them would share a sound_assets path with BO3's own audio (people's BO3 rips sit there - the AR
        // Accurate / Cordite shots played 2018 BO3 files), so it's written as <name>_t8.wav instead (user, 2026-11-20).
        static HashSet<string> bo3SoundFiles;

        static HashSet<string> Bo3SoundFiles
        {
            get
            {
                lock (bo3AliasLock)
                {
                    if (bo3SoundFiles != null) return bo3SoundFiles;
                    var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dictionaries", "bo3_sound_files.txt");
                    if (File.Exists(path))
                        foreach (var line in File.ReadLines(path))
                        {
                            string n = line.Trim();
                            if (n.Length > 0 && !n.StartsWith("#")) set.Add(n.Replace('/', '\\'));
                        }
                    return bo3SoundFiles = set;
                }
            }
        }

        /// <summary>A BO4 audio file's sound_assets path for BO3: &lt;name&gt;_t8.wav when BO3 ships a file at that path.</summary>
        public static string Bo3SoundFileSpec(string fileSpec)
        {
            if (string.IsNullOrEmpty(fileSpec) || !Bo3SoundFiles.Contains(fileSpec.Replace('/', '\\'))) return fileSpec ?? "";
            return fileSpec.Substring(0, fileSpec.Length - 4) + "_t8.wav";
        }

        /// <summary>A BO4 sound alias name as it's written for BO3: &lt;name&gt;_t8 when BO3 has an alias of that name.</summary>
        public static string Bo3AliasName(string bo4Name)
        {
            if (string.IsNullOrEmpty(bo4Name) || bo4Name.EndsWith("_t8", StringComparison.OrdinalIgnoreCase)) return bo4Name ?? "";
            return Bo3AliasNames.Contains(bo4Name) ? bo4Name + "_t8" : bo4Name;
        }

        /// <summary>An alias row's own name and the aliases it names (Secondary, StopAlias...) renamed for BO3.</summary>
        static Dictionary<string, string> Bo3AliasRow(Dictionary<string, string> row)
        {
            var r = new Dictionary<string, string>(row);
            foreach (var col in new[] { "Name", "Secondary", "StopAlias", "SustainAlias", "ReleaseAlias" })
            {
                string v;
                if (r.TryGetValue(col, out v) && !string.IsNullOrEmpty(v)) r[col] = Bo3AliasName(v);
            }
            return r;
        }

        // every loaded sound bank, for looking a gun's aliases up (BO4 alias name -> its rows, from the first bank that has it)
        List<long> aliasBankHeaders = new List<long>();
        Dictionary<string, List<Dictionary<string, string>>> aliasIndex;
        readonly object aliasIndexLock = new object();

        public void SetSoundBankHeaders(IEnumerable<long> headers)
        {
            lock (aliasIndexLock) { aliasBankHeaders = headers.ToList(); aliasIndex = null; }
        }

        Dictionary<string, List<Dictionary<string, string>>> AliasIndex()
        {
            lock (aliasIndexLock)
            {
                if (aliasIndex != null) return aliasIndex;
                var index = new Dictionary<string, List<Dictionary<string, string>>>(StringComparer.OrdinalIgnoreCase);
                foreach (long bank in aliasBankHeaders)
                {
                    List<Dictionary<string, string>> rows;
                    try { rows = ReadSoundAliases(bank); } catch (Exception) { continue; }
                    foreach (var g in rows.GroupBy(r => r["Name"], StringComparer.OrdinalIgnoreCase))
                        if (!index.ContainsKey(g.Key)) index[g.Key] = g.ToList();
                }
                return aliasIndex = index;
            }
        }

        /// <summary>The sound alias names (BO4's own) a weapon uses: its sound keys, its shared weapon sounds, its view anims'
        /// sound notetracks. Unnamed (hash_) ones are kept - their rows still export.</summary>
        public HashSet<string> WeaponSoundAliasNames(long weapon)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Action<long> add = h => { if (h != 0) names.Add(N(h)); };
            var w = Read(weapon, WeaponSize);
            foreach (var s in WeaponSounds) add(w.Hash(s.Key));
            long shared = w.Ptr(0xc10);
            if (Plausible(shared))
                try { var b = Read(shared, SharedWeaponSoundsSize); for (int i = 0; i < SharedSoundKeys.Length; i++) add(b.Hash(0x68 + i * 0x10)); } catch (Exception) { }
            foreach (long anim in WeaponViewAnims(weapon))
                try { foreach (long h in AnimSoundHashes(anim)) add(h); } catch (Exception) { }
            return names;
        }

        /// <summary>
        /// The alias rows for these BO4 alias names (+ the secondary / stop aliases they chain to), renamed for BO3, and the audio
        /// files they play (file hash, FileSpec). Names no loaded bank has are listed in missing.
        /// </summary>
        public List<Dictionary<string, string>> GunAliasRows(IEnumerable<string> bo4Names, List<KeyValuePair<long, string>> files, List<string> missing)
        {
            var index = AliasIndex();
            var rows = new List<Dictionary<string, string>>();
            var done = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var todo = new Queue<string>(bo4Names.Where(n => !string.IsNullOrEmpty(n)).OrderBy(n => n, StringComparer.OrdinalIgnoreCase));
            var seenFiles = new HashSet<long>();
            while (todo.Count > 0)
            {
                string n = todo.Dequeue();
                if (!done.Add(n)) continue;
                List<Dictionary<string, string>> found;
                if (!index.TryGetValue(n, out found)) { if (missing != null) missing.Add(n); continue; }
                foreach (var row in found)
                {
                    rows.Add(Bo3AliasRow(row));
                    // start / sustain / release files (the looping fire of automatics uses all three)
                    foreach (var part in new[] { "", "Sustain", "Release" })
                    {
                        string fh, spec;
                        long file;
                        if (files != null && row.TryGetValue("__FileHash" + part, out fh) && long.TryParse(fh, out file) && file != 0 &&
                            row.TryGetValue("FileSpec" + part, out spec) && !string.IsNullOrEmpty(spec) && seenFiles.Add(file))
                            files.Add(new KeyValuePair<long, string>(file, spec));
                    }
                    foreach (var col in new[] { "Secondary", "StopAlias", "SustainAlias", "ReleaseAlias" })
                    {
                        string v;
                        if (row.TryGetValue(col, out v) && !string.IsNullOrEmpty(v) && !done.Contains(v)) todo.Enqueue(v);
                    }
                }
            }
            return rows;
        }

        /// <summary>A combined alias CSV with these rows merged in: rows of the same alias names are replaced, the rest kept
        /// (a re-exported gun replaces its own rows).</summary>
        public static string MergeAliasCsv(string existing, List<Dictionary<string, string>> rows)
        {
            var names = new HashSet<string>(rows.Select(r => r["Name"]), StringComparer.OrdinalIgnoreCase);
            var keep = new List<string>();
            if (!string.IsNullOrEmpty(existing))
                foreach (var line in existing.Replace("\r\n", "\n").Split('\n'))
                {
                    if (line.Length == 0 || line.StartsWith("Name,") || line.StartsWith("#")) continue;
                    int comma = line.IndexOf(',');
                    string name = comma < 0 ? line : line.Substring(0, comma).Trim('"');
                    if (!names.Contains(name)) keep.Add(line);
                }
            string fresh = AliasCsv(rows);
            var sb = new StringBuilder(fresh.Substring(0, fresh.IndexOf('\n') + 1)); // header
            foreach (var l in keep) sb.Append(l).Append('\n');
            sb.Append(fresh.Substring(fresh.IndexOf('\n') + 1));
            return sb.ToString();
        }
    }
}
