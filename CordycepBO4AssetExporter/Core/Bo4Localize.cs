using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace CordycepBO4AssetExporter.Core
{
    // ---- localized strings (pool 16, LocalizeEntry 0x18: +0x00 text, +0x08 key hash). The text is stored encrypted the way
    // BO4 stores its strings; bo4decrypt.dll (native\bo4decrypt: Atian CoD Tools' T8 DecryptString compiled with MSVC) turns
    // it back into plain text.
    //
    // BO3 has no hashed keys: a reference is FILE_REFERENCE, FILE being the .str file's name. BO4 keys look like
    // "weapon/ar_standard_t8"; they go to t8_<prefix>.str (t8_weapon.str, REFERENCE AR_STANDARD_T8 -> T8_WEAPON_AR_STANDARD_T8),
    // keys the hash lists don't name to t8_hash.str (REFERENCE H<hash> -> T8_HASH_H<hash>). The t8_ names keep them apart from
    // any .str of the mod's own.
    public sealed partial class Bo4AssetExporter
    {
        [DllImport("bo4decrypt.dll", CallingConvention = CallingConvention.Cdecl)]
        static extern int Bo4DecryptString(byte[] buf);

        public const string LocalizeFolder = "share\\raw\\localizedstrings";

        Dictionary<long, long> localizeText; // key hash -> encrypted text pointer
        readonly Dictionary<long, long> localizeHeader = new Dictionary<long, long>(); // key hash -> its pool entry (for its zone)
        readonly HashSet<long> usedLocalize = new HashSet<long>();

        /// <summary>The loaded localize entries (pool 16) - weapon names / hints are looked up in them.</summary>
        public void SetLocalizeHeaders(IEnumerable<long> headers)
        {
            localizeText = new Dictionary<long, long>();
            localizeHeader.Clear();
            foreach (long h in headers)
            {
                try { var b = Read(h, 0x10); long key = b.Hash(8); if (key != 0 && !localizeText.ContainsKey(key)) { localizeText[key] = b.Ptr(0); localizeHeader[key] = h; } }
                catch (Exception) { }
            }
        }

        /// <summary>Localize keys the weapons exported since the last call referenced (for their .str entries).</summary>
        public List<long> TakeUsedLocalize() { var l = usedLocalize.ToList(); usedLocalize.Clear(); return l; }

        /// <summary>Decrypted text of a localize entry, or null.</summary>
        public string LocalizeText(long key)
        {
            long p;
            if (localizeText == null || !localizeText.TryGetValue(key & 0x7FFFFFFFFFFFFFFFL, out p) || p == 0) return null;
            byte[] raw = null;
            foreach (int n in new[] { 2048, 512, 128, 32 }) { try { raw = mem.Read(p, n); break; } catch (Exception) { } }
            if (raw == null) return null;
            var buf = new byte[raw.Length + 1];
            Array.Copy(raw, buf, raw.Length);
            int off;
            try { off = Bo4DecryptString(buf); } catch (Exception) { return null; } // bo4decrypt.dll missing
            if (off < 0) off = 0;
            int end = Array.IndexOf(buf, (byte)0, off);
            return Encoding.UTF8.GetString(buf, off, (end < 0 ? buf.Length : end) - off);
        }

        /// <summary>BO3 .str file (without extension) and REFERENCE for a BO4 localize key.</summary>
        void Bo3LocalizeParts(long key, out string file, out string reference)
        {
            string n = N(key & 0x7FFFFFFFFFFFFFFFL);
            int slash = n.IndexOf('/');
            if (n.StartsWith("hash_") || slash <= 0)
            {
                file = "t8_hash";
                reference = n.StartsWith("hash_") ? "H" + n.Substring(5).ToUpperInvariant() : Clean(n);
                return;
            }
            file = "t8_" + Clean(n.Substring(0, slash)).ToLowerInvariant();
            reference = Clean(n.Substring(slash + 1));
        }

        static string Clean(string s) { return Regex.Replace(s.ToUpperInvariant(), "[^A-Z0-9_]", "_"); }

        /// <summary>The BO3 localized string reference for a BO4 localize key ("" when the key is 0 or has no text), and
        /// notes it so its .str entry is written with the export.</summary>
        string Bo3LocalizeRef(long key)
        {
            key &= 0x7FFFFFFFFFFFFFFFL;
            if (key == 0 || LocalizeText(key) == null) return "";
            usedLocalize.Add(key);
            string file, reference;
            Bo3LocalizeParts(key, out file, out reference);
            return file.ToUpperInvariant() + "_" + reference;
        }

        /// <summary>Writes (merges) the .str files for these localize keys into folder: each t8_*.str keeps the entries it
        /// already had and gains / updates these. Returns the number of entries written.</summary>
        public int WriteLocalizeStrFiles(IEnumerable<long> keys, string folder)
        {
            var byFile = new Dictionary<string, SortedDictionary<string, string>>();
            int n = 0;
            foreach (long k in keys.Distinct())
            {
                string text = LocalizeText(k);
                if (text == null) continue;
                string file, reference;
                Bo3LocalizeParts(k, out file, out reference);
                SortedDictionary<string, string> d;
                if (!byFile.TryGetValue(file, out d)) byFile[file] = d = new SortedDictionary<string, string>(StringComparer.Ordinal);
                d[reference] = text;
                n++;
            }
            Directory.CreateDirectory(folder);
            foreach (var f in byFile)
            {
                string path = Path.Combine(folder, f.Key + ".str");
                var all = ReadStrFile(path); // only our own t8_ file
                foreach (var e in f.Value) all[e.Key] = e.Value;
                File.WriteAllText(path, StrFile(all), new UTF8Encoding(false));
            }
            return n;
        }

        // ---- the list's STR entries: one per BO3 .str file the loaded keys go to (t8_weapon, t8_zmweapon, ... t8_hash)
        List<KeyValuePair<string, List<long>>> localizeFiles = new List<KeyValuePair<string, List<long>>>();

        /// <summary>One list entry per .str file (Header = its index here), with how many strings it holds.</summary>
        public List<Bo4Asset> LocalizeAssets(Func<long, string> zoneOf = null)
        {
            var byFile = new SortedDictionary<string, List<long>>(StringComparer.OrdinalIgnoreCase);
            if (localizeText != null)
                foreach (long k in localizeText.Keys)
                {
                    string file, reference;
                    Bo3LocalizeParts(k, out file, out reference);
                    List<long> l;
                    if (!byFile.TryGetValue(file, out l)) byFile[file] = l = new List<long>();
                    l.Add(k);
                }
            localizeFiles = byFile.ToList();
            var list = new List<Bo4Asset>();
            for (int i = 0; i < localizeFiles.Count; i++)
            {
                string name = localizeFiles[i].Key;
                dict.Add(name);
                long hd;
                list.Add(new Bo4Asset { Type = Bo4AssetType.Localize, Header = i, NameHash = HashDictionary.Hash(name),
                    Info = localizeFiles[i].Value.Count.ToString("N0") + " strings -> " + LocalizeFolder + "\\" + name + ".str",
                    Zone = zoneOf == null ? "" : ZoneSummary(localizeFiles[i].Value.Select(k => localizeHeader.TryGetValue(k, out hd) ? zoneOf(hd) : "")) });
            }
            return list;
        }

        /// <summary>The localize keys of a STR list entry.</summary>
        public List<long> LocalizeFileKeys(Bo4Asset a) { return a.Header >= 0 && a.Header < localizeFiles.Count ? localizeFiles[(int)a.Header].Value : new List<long>(); }

        // preview / raw text: the whole file as this load has it (the export merges into the file on disk instead)
        string ExportLocalizeFile(long index)
        {
            if (index < 0 || index >= localizeFiles.Count) return "";
            var d = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (long k in localizeFiles[(int)index].Value)
            {
                string text = LocalizeText(k), file, reference;
                if (text == null) continue;
                Bo3LocalizeParts(k, out file, out reference);
                d[reference] = text;
            }
            return StrFile(d);
        }

        /// <summary>Every loaded localize entry, into t8_*.str files in folder. Returns the entry count.</summary>
        public int DumpAllLocalize(string folder)
        {
            return localizeText == null ? 0 : WriteLocalizeStrFiles(localizeText.Keys, folder);
        }

        static SortedDictionary<string, string> ReadStrFile(string path)
        {
            var d = new SortedDictionary<string, string>(StringComparer.Ordinal);
            if (!File.Exists(path)) return d;
            string reference = null;
            foreach (var line in File.ReadAllLines(path))
            {
                var r = Regex.Match(line, "^REFERENCE\\s+(\\S+)");
                if (r.Success) { reference = r.Groups[1].Value; continue; }
                var t = Regex.Match(line, "^LANG_ENGLISH\\s+\"(.*)\"\\s*$");
                if (t.Success && reference != null) { d[reference] = t.Groups[1].Value.Replace("\\\"", "\"").Replace("\\\\", "\\"); reference = null; }
            }
            return d;
        }

        static string StrFile(SortedDictionary<string, string> entries)
        {
            var sb = new StringBuilder();
            sb.Append("VERSION\t\t\t\"1\"\r\nCONFIG\t\t\t\"C:\\projects\\cod\\t7\\bin\\StringEd.cfg\"\r\nFILENOTES\t\t\"Black Ops 4 localized strings - Black Ops 4 Asset Exporter\"\r\n\r\n");
            foreach (var e in entries)
            {
                string v = e.Value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "").Replace("\n", "\\n");
                sb.Append("REFERENCE\t\t\t").Append(e.Key).Append("\r\nLANG_ENGLISH\t\t\t\"").Append(v).Append("\"\r\n\r\n");
            }
            sb.Append("ENDMARKER\r\n");
            return sb.ToString();
        }
    }
}
