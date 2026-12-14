using System;
using System.Collections.Generic;
using System.IO;

namespace CordycepBO4AssetExporter.Core
{
    /// <summary>
    /// Resolves Black Ops 4 64-bit hashes (FNV-1a 64, lower-cased, top bit masked) back to strings.
    /// </summary>
    public sealed class HashDictionary
    {
        const ulong Offset = 0xCBF29CE484222325UL;
        const ulong Prime = 0x100000001B3UL;
        const long Mask = 0x7FFFFFFFFFFFFFFFL;

        readonly Dictionary<long, string> map = new Dictionary<long, string>();
        readonly List<string> words = new List<string>();

        static readonly System.Text.RegularExpressions.Regex GdtEntryName =
            new System.Text.RegularExpressions.Regex("^\\s*\"([^\"]+)\"\\s*\\(\\s*\"[^\"]+\\.gdf\"\\s*\\)");

        public int Count { get { return map.Count; } }

        public HashDictionary()
        {
            // AST wildcard ("any value"): BO4 stores it hashed like every other cell (hash_2f63a74c8601927d)
            Add("*");
        }

        public static long Hash(string s) { return (long)(Continue(Offset, s) & Mask); }

        /// <summary>Adds the candidate if it is the string behind this (so far unknown) hash.</summary>
        public bool TryMatch(long hash, string candidate)
        {
            hash &= Mask;
            if (hash == 0 || string.IsNullOrEmpty(candidate) || map.ContainsKey(hash) || Hash(candidate) != hash) return false;
            Add(candidate);
            return true;
        }

        static ulong Continue(ulong h, string s)
        {
            foreach (char c in s)
            {
                h ^= (byte)char.ToLowerInvariant(c);
                h *= Prime;
            }
            return h;
        }

        public void Add(string s)
        {
            if (string.IsNullOrWhiteSpace(s) || s.TrimStart().StartsWith("//")) return; // "//" lines are comments in word lists
            s = s.Trim().ToLowerInvariant();
            long h = Hash(s);
            if (map.ContainsKey(h)) return;
            map[h] = s;
            words.Add(s);
        }

        /// <summary>
        /// Loads a word list: one string per line, or "hash,string" lines (hash in hex).
        /// Also reads Saluki (.cdb) and Greyhound (.wni) name databases.
        /// </summary>
        public int LoadFile(string path)
        {
            int before = map.Count;
            if (NameDatabase.IsNameDatabase(path))
            {
                foreach (var kv in NameDatabase.Read(path))
                {
                    Add(kv.Value);
                    // Greyhound's own hash for the name (in case it isn't the plain FNV-1a used above)
                    long h = kv.Key & Mask;
                    if (h != 0 && !map.ContainsKey(h)) map[h] = kv.Value.Trim().ToLowerInvariant();
                }
                return map.Count - before;
            }
            if (path.EndsWith(".gdt", StringComparison.OrdinalIgnoreCase))
            {
                // A BO3 GDT (e.g. one Greyhound wrote for a BO4 model): every entry name - materials, images, models...
                foreach (var line in File.ReadLines(path))
                {
                    var m = GdtEntryName.Match(line);
                    if (m.Success) Add(m.Groups[1].Value);
                }
                return map.Count - before;
            }
            foreach (var line in File.ReadLines(path))
            {
                int comma = line.IndexOf(',');
                long h;
                if (comma > 0 && long.TryParse(line.Substring(0, comma).Replace("0x", ""), System.Globalization.NumberStyles.HexNumber, null, out h))
                {
                    string s = line.Substring(comma + 1).Trim().ToLowerInvariant();
                    if (!map.ContainsKey(h & Mask)) { map[h & Mask] = s; words.Add(s); }
                }
                else Add(line);
            }
            return map.Count - before;
        }

        public bool TryGet(long hash, out string value) { return map.TryGetValue(hash & Mask, out value); }

        /// <summary>Returns the string for a hash, "" for 0, or hash_xxxx when unknown.</summary>
        public string Name(long hash)
        {
            hash &= Mask;
            if (hash == 0) return "";
            string s;
            return map.TryGetValue(hash, out s) ? s : "hash_" + hash.ToString("x");
        }

        /// <summary>
        /// BO4 hashes a material's name with its class folder in front ("mc/mtl_c_t8_zmb_eyes_mob"), but name lists and
        /// Greyhound GDTs usually have the bare name - so these are tried in front of every word for material hashes.
        /// </summary>
        public static readonly string[] MaterialPrefixes = { "mc/", "ei/", "vd/", "wc/", "el/", "splm/", "mcs/", "vdd/", "clt/", "ec/", "cltp/" };

        /// <summary>Tries each prefix (e.g. "mc/") in front of every known word without a folder, against the given hashes.</summary>
        public int ResolveWithPrefixes(ICollection<long> targets, params string[] prefixes)
        {
            var wanted = new HashSet<long>();
            foreach (var t in targets) if (!map.ContainsKey(t & Mask)) wanted.Add(t & Mask);
            if (wanted.Count == 0) return 0;

            var starts = new ulong[prefixes.Length];
            for (int i = 0; i < prefixes.Length; i++) starts[i] = Continue(Offset, prefixes[i]);

            int found = 0;
            foreach (var w in words.ToArray())
            {
                if (w.IndexOf('/') >= 0) continue;
                for (int i = 0; i < prefixes.Length; i++)
                {
                    long full = (long)(Continue(starts[i], w) & Mask);
                    if (wanted.Remove(full)) { string s = prefixes[i] + w; map[full] = s; words.Add(s); found++; }
                }
                if (wanted.Count == 0) break;
            }
            return found;
        }

        /// <summary>Image suffixes BO4 uses for a texture set (color, gloss, normal, occlusion, spec, mask, emissive...).</summary>
        public static readonly string[] ImageSuffixes = { "_c", "_g", "_n", "_o", "_s", "_m", "_e", "_a", "_r", "_h", "_d", "_t", "_sss", "_mask", "_nml", "_col" };

        /// <summary>
        /// Texture sets share a stem: once i_..._torso_c is known, i_..._torso_s etc. are tried against the unknown hashes.
        /// </summary>
        public int ResolveImageSiblings(ICollection<long> targets)
        {
            var wanted = new HashSet<long>();
            foreach (var t in targets) if (!map.ContainsKey(t & Mask)) wanted.Add(t & Mask);
            if (wanted.Count == 0) return 0;

            var stems = new HashSet<string>();
            foreach (var w in words.ToArray())
                foreach (var s in ImageSuffixes)
                    if (w.Length > s.Length && w.EndsWith(s, StringComparison.Ordinal)) stems.Add(w.Substring(0, w.Length - s.Length));

            int found = 0;
            foreach (var stem in stems)
            {
                ulong h = Continue(Offset, stem);
                foreach (var s in ImageSuffixes)
                {
                    long full = (long)(Continue(h, s) & Mask);
                    if (wanted.Remove(full)) { map[full] = stem + s; words.Add(stem + s); found++; }
                }
                if (wanted.Count == 0) break;
            }
            return found;
        }

        /// <summary>Hash -> string for a typed name plus its prefixed / suffixed forms (search matches these against unknown hashes).</summary>
        public static Dictionary<long, string> Candidates(string name, IEnumerable<string> prefixes, IEnumerable<string> suffixes)
        {
            var d = new Dictionary<long, string>();
            name = name.Trim().ToLowerInvariant();
            if (name.Length == 0) return d;
            d[Hash(name)] = name;
            if (name.IndexOf('/') < 0) foreach (var p in prefixes) d[Hash(p + name)] = p + name;
            foreach (var s in suffixes) d[Hash(name + s)] = name + s;
            return d;
        }

        /// <summary>Tries every known word with each suffix (e.g. ".ai_ast") against the given hashes.</summary>
        public int ResolveWithSuffixes(ICollection<long> targets, params string[] suffixes)
        {
            var wanted = new HashSet<long>();
            foreach (var t in targets) if (!map.ContainsKey(t & Mask)) wanted.Add(t & Mask);
            if (wanted.Count == 0) return 0;

            int found = 0;
            foreach (var w in words.ToArray())
            {
                ulong h = Continue(Offset, w);
                foreach (var suffix in suffixes)
                {
                    long full = (long)(Continue(h, suffix) & Mask);
                    if (wanted.Remove(full)) { map[full] = w + suffix; found++; }
                }
                if (wanted.Count == 0) break;
            }
            return found;
        }
    }
}
