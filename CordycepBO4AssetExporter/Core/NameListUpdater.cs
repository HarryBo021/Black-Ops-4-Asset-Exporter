using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace CordycepBO4AssetExporter.Core
{
    /// <summary>
    /// Keeps the dictionaries up to date from the two sources Saluki uses:
    /// - dictionaries\hss_&lt;game&gt;_&lt;type&gt;.txt from the hash-slinging-slasher name lists
    ///   (github.com/KingslayerKyle/hash-slinging-slasher, all_names\blkops04 + blkopscw). Merged by hash: names already in the
    ///   file win and nothing is ever removed, so names found other ways (bo4_found_names.txt, older list entries) are kept.
    /// - dictionaries\saluki_fnv1a_*.cdb, Saluki's own name packs (github.com/echo000/cod-name-db, the hash_pkg.zip of its
    ///   latest release) - model, image, material, anim, sound, bone and weapon names the HSS lists don't have. A pack is
    ///   replaced by its newer version; any name the newer one dropped goes to saluki_retired_names.txt, so none is lost.
    /// </summary>
    public static class NameListUpdater
    {
        public const string Repo = "KingslayerKyle/hash-slinging-slasher";
        static readonly string[] Games = { "blkops04", "blkopscw" };
        static readonly string[] Types = { "image", "material", "sound_alias", "sound_asset", "xanim", "xmodel" };

        public const string PackRepo = "echo000/cod-name-db";
        const string PackAsset = "hash_pkg.zip", PackPrefix = "saluki_", RetiredFile = "saluki_retired_names.txt";

        public sealed class Result
        {
            public string Commit = "";          // the all_names commit the lists came from ("" if they couldn't be updated)
            public string PackVersion = "";     // the cod-name-db release the packs came from ("" if they couldn't be updated)
            public bool UpToDate;               // nothing changed since the last update (same commit and same release)
            public int Added;                   // new hashes across every list and pack
            public List<string> NewLines = new List<string>(); // the added "hash,name" lines (to load without a restart)
            public List<string> NewPacks = new List<string>(); // pack files written (to load without a restart)
            public List<string> Errors = new List<string>();
        }

        static WebClient Client()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; // GitHub needs TLS 1.2 (.NET 4.8 may default lower)
            var wc = new WebClient { Encoding = Encoding.UTF8 };
            wc.Headers.Add("User-Agent", "BlackOps4AssetExporter");
            return wc;
        }

        /// <summary>The newest commit that touched all_names (its SHA), from the GitHub API.</summary>
        public static string LatestCommit()
        {
            using (var wc = Client())
            {
                string json = wc.DownloadString("https://api.github.com/repos/" + Repo + "/commits?path=all_names&per_page=1");
                var m = Regex.Match(json, "\"sha\"\\s*:\\s*\"([0-9a-f]{40})\"");
                if (!m.Success) throw new InvalidOperationException("GitHub didn't return a commit for all_names");
                return m.Groups[1].Value;
            }
        }

        /// <summary>Updates both sources into dictDir. A source whose commit / release is the one given (lastCommit,
        /// lastPackVersion) isn't downloaded; both unchanged = UpToDate. One source failing doesn't stop the other.</summary>
        public static Result Update(string dictDir, string lastCommit, string lastPackVersion, Action<string> progress)
        {
            var r = new Result();
            Directory.CreateDirectory(dictDir);
            bool listsSame = false, packsSame = false;
            try { listsSame = UpdateLists(dictDir, lastCommit, progress, r); }
            catch (Exception ex) { r.Commit = ""; r.Errors.Add("name lists: " + ex.Message); }
            try { packsSame = UpdatePacks(dictDir, lastPackVersion, progress, r); }
            catch (Exception ex) { r.PackVersion = ""; r.Errors.Add("Saluki name packs: " + ex.Message); }
            r.UpToDate = listsSame && packsSame;
            return r;
        }

        // the HSS lists at the latest all_names commit, merged by hash; true when the commit hasn't changed
        static bool UpdateLists(string dictDir, string lastCommit, Action<string> progress, Result r)
        {
            string commit = LatestCommit();
            if (!string.IsNullOrEmpty(lastCommit) && lastCommit == commit) { r.Commit = commit; return true; }
            int errors = r.Errors.Count;
            using (var wc = Client())
                foreach (var game in Games)
                    foreach (var type in Types)
                    {
                        string file = "hss_" + game + "_" + type + ".txt";
                        if (progress != null) progress("Updating name lists: " + file + "…");
                        string text;
                        try { text = wc.DownloadString("https://raw.githubusercontent.com/" + Repo + "/" + commit + "/all_names/" + game + "/" + type + ".txt"); }
                        catch (WebException ex)
                        {
                            var resp = ex.Response as HttpWebResponse;
                            if (resp != null && resp.StatusCode == HttpStatusCode.NotFound) continue; // the repo has no such list
                            r.Errors.Add(file + ": " + ex.Message);
                            continue;
                        }
                        try { r.Added += Merge(Path.Combine(dictDir, file), text, r.NewLines); }
                        catch (Exception ex) { r.Errors.Add(file + ": " + ex.Message); }
                    }
            r.Commit = r.Errors.Count == errors ? commit : ""; // a list that failed is fetched again next time
            return false;
        }

        /// <summary>The latest cod-name-db release: its tag and the hash_pkg.zip download.</summary>
        public static KeyValuePair<string, string> LatestPackRelease()
        {
            using (var wc = Client())
            {
                string json = wc.DownloadString("https://api.github.com/repos/" + PackRepo + "/releases/latest");
                var tag = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"");
                var url = Regex.Match(json, "\"browser_download_url\"\\s*:\\s*\"([^\"]*/" + Regex.Escape(PackAsset) + ")\"");
                if (!tag.Success || !url.Success) throw new InvalidOperationException("the latest " + PackRepo + " release has no " + PackAsset);
                return new KeyValuePair<string, string>(tag.Groups[1].Value, url.Groups[1].Value);
            }
        }

        // Saluki's fnv1a_*.cdb packs from the latest cod-name-db release -> saluki_fnv1a_*.cdb; true when the release hasn't changed
        static bool UpdatePacks(string dictDir, string lastVersion, Action<string> progress, Result r)
        {
            var rel = LatestPackRelease();
            if (!string.IsNullOrEmpty(lastVersion) && lastVersion == rel.Key) { r.PackVersion = rel.Key; return true; }
            if (progress != null) progress("Downloading Saluki's name packs " + rel.Key + " (~70 MB)…");
            string zip = Path.Combine(Path.GetTempPath(), AppInfo.TempPrefix + Guid.NewGuid().ToString("N") + ".zip");
            try
            {
                using (var wc = Client()) wc.DownloadFile(rel.Value, zip);
                var retired = new List<string>();
                using (var archive = ZipFile.OpenRead(zip))
                    foreach (var entry in archive.Entries)
                    {
                        string name = Path.GetFileName(entry.FullName);
                        if (!name.StartsWith("fnv1a_", StringComparison.OrdinalIgnoreCase) || !name.EndsWith(".cdb", StringComparison.OrdinalIgnoreCase)) continue;
                        if (progress != null) progress("Updating name packs: " + name + "…");
                        string target = Path.Combine(dictDir, PackPrefix + name), tmp = target + ".new";
                        entry.ExtractToFile(tmp, true);
                        var fresh = PackNames(tmp);
                        var old = File.Exists(target) ? PackNames(target) : new Dictionary<long, string>();
                        foreach (var kv in old) if (!fresh.ContainsKey(kv.Key)) retired.Add(kv.Key.ToString("x") + "," + kv.Value);
                        r.Added += fresh.Keys.Count(k => !old.ContainsKey(k));
                        if (File.Exists(target)) File.Delete(target);
                        File.Move(tmp, target);
                        r.NewPacks.Add(target);
                    }
                if (retired.Count > 0) Merge(Path.Combine(dictDir, RetiredFile), string.Join("\n", retired), r.NewLines);
            }
            finally { try { File.Delete(zip); } catch (Exception) { } }
            r.PackVersion = rel.Key;
            return false;
        }

        // a pack's names by hash (the pack's own hash, or the name's FNV-1a when it has none)
        static Dictionary<long, string> PackNames(string path)
        {
            var d = new Dictionary<long, string>();
            foreach (var kv in NameDatabase.Read(path))
            {
                long h = kv.Key & 0x7FFFFFFFFFFFFFFFL;
                if (h == 0) h = HashDictionary.Hash(kv.Value.Trim().ToLowerInvariant());
                if (!d.ContainsKey(h)) d[h] = kv.Value.Trim();
            }
            return d;
        }

        // hash,name lines whose hash the file doesn't have yet are appended (comment / blank lines of the download skipped)
        static int Merge(string path, string download, List<string> added)
        {
            var have = new HashSet<ulong>();
            if (File.Exists(path))
                foreach (var l in File.ReadLines(path)) { ulong h; if (TryHash(l, out h)) have.Add(h); }
            var add = new List<string>();
            foreach (var raw in download.Split('\n'))
            {
                string l = raw.Trim();
                ulong h;
                if (l.Length == 0 || l.StartsWith("//") || l.StartsWith("#") || !TryHash(l, out h) || !have.Add(h)) continue;
                add.Add(l);
            }
            if (add.Count == 0) return 0;
            bool needsNewline = File.Exists(path) && new FileInfo(path).Length > 0 && !EndsWithNewline(path);
            File.AppendAllText(path, (needsNewline ? "\r\n" : "") + string.Join("\r\n", add) + "\r\n", new UTF8Encoding(false));
            added.AddRange(add);
            return add.Count;
        }

        static bool TryHash(string line, out ulong hash)
        {
            hash = 0;
            int c = line.IndexOf(',');
            return c > 0 && ulong.TryParse(line.Substring(0, c).Trim().Replace("0x", ""), System.Globalization.NumberStyles.HexNumber, null, out hash);
        }

        static bool EndsWithNewline(string path)
        {
            using (var fs = File.OpenRead(path))
            {
                fs.Seek(-1, SeekOrigin.End);
                return fs.ReadByte() == '\n';
            }
        }
    }
}
