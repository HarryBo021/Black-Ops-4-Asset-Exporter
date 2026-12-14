using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace CordycepBO4AssetExporter.Core
{
    /// <summary>
    /// Writes material textures as PNGs by running tools\bo4images.dll (a .NET 8 helper - the CASC reader it uses needs
    /// .NET 5+, this app is .NET Framework). The helper reads BO4's xpaks straight out of the game's CASC storage,
    /// decompresses them (oo2core_6_win64.dll from the BO4 folder) and decodes BC1-5 / BC7.
    /// </summary>
    public static class ImageExtractor
    {
        static string ToolsDir { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools"); } }

        /// <summary>Cached list of every xpak entry - built by the helper on first use (and again after a game update).</summary>
        static string IndexPath
        {
            get { return Path.Combine(AppInfo.RoamingDir, "bo4_xpak.index"); }
        }

        /// <summary>Exports the jobs to outDir. Returns how many were written; failures (with reasons) go to errors.</summary>
        /// <param name="peaks">Gets file name -> white point for HDR (BC6H) textures, which the helper scales to that point.</param>
        /// <summary>Every fast file installed in Black Ops 4 (read from its CASC storage by tools\bo4images.dll --list-ff), or null and why.</summary>
        public static List<string> ListFastFiles(string gameDir, out string error)
        {
            error = null;
            string tool = Path.Combine(ToolsDir, "bo4images.dll");
            if (!File.Exists(tool)) { error = "tools\\bo4images.dll is missing"; return null; }
            var psi = new ProcessStartInfo("dotnet", "\"" + tool + "\" --list-ff \"" + gameDir.TrimEnd('\\') + "\"")
            {
                WorkingDirectory = ToolsDir,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            try
            {
                using (var p = Process.Start(psi))
                {
                    var stderr = p.StandardError.ReadToEndAsync();
                    var names = new List<string>();
                    string line;
                    while ((line = p.StandardOutput.ReadLine()) != null) if (line.Trim().Length > 0) names.Add(line.Trim());
                    p.WaitForExit();
                    if (names.Count == 0) { error = "no fast files found" + (stderr.Result.Trim().Length > 0 ? ": " + stderr.Result.Trim().Split('\n')[0] : ""); return null; }
                    return names;
                }
            }
            catch (System.ComponentModel.Win32Exception) { error = "the .NET 8 runtime (dotnet) is needed to list them - install it from Microsoft"; return null; }
            catch (Exception ex) { error = ex.Message; return null; }
        }

        /// <summary>Streamed xpak entries (model LOD data...) decompressed as they are, by key -> decompressed size. Returns
        /// key -> bytes for the ones that were read; failures (with reasons) go to errors.</summary>
        public static Dictionary<ulong, byte[]> ReadXpakEntries(string gameDir, IDictionary<ulong, int> entries, List<string> errors, Action<string> progress)
        {
            var result = new Dictionary<ulong, byte[]>();
            if (entries.Count == 0) return result;
            string tool = Path.Combine(ToolsDir, "bo4images.dll");
            if (!File.Exists(tool)) { errors.Add("streamed data: tools\\bo4images.dll is missing"); return result; }
            string oodle = Path.Combine(ToolsDir, "oo2core_6_win64.dll");
            if (!File.Exists(oodle))
            {
                string src = Path.Combine(gameDir, "oo2core_6_win64.dll");
                if (!File.Exists(src)) { errors.Add("streamed data: oo2core_6_win64.dll wasn't found in the Black Ops 4 folder"); return result; }
                File.Copy(src, oodle);
            }
            string buildInfo = Path.Combine(gameDir, ".build.info");
            if (File.Exists(IndexPath) && File.Exists(buildInfo) && File.GetLastWriteTimeUtc(buildInfo) > File.GetLastWriteTimeUtc(IndexPath))
                File.Delete(IndexPath);
            if (!File.Exists(IndexPath)) progress("Indexing Black Ops 4's xpaks (first time only)…");

            string scratch = Path.Combine(Path.GetTempPath(), "bo4raw_" + Process.GetCurrentProcess().Id + "_" + Guid.NewGuid().ToString("N"));
            string requests = scratch + ".txt";
            Directory.CreateDirectory(scratch);
            File.WriteAllLines(requests, entries.Select(kv => string.Join("\t", kv.Key.ToString("X16"), kv.Value, Path.Combine(scratch, kv.Key.ToString("X16") + ".bin"))), Encoding.UTF8);
            try
            {
                var psi = new ProcessStartInfo("dotnet", "\"" + tool + "\" --raw \"" + gameDir.TrimEnd('\\') + "\" \"" + IndexPath + "\" \"" + requests + "\"")
                {
                    WorkingDirectory = ToolsDir,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                };
                Process p;
                try { p = Process.Start(psi); }
                catch (System.ComponentModel.Win32Exception) { errors.Add("streamed data: the .NET 8 runtime (dotnet) is needed to read it - install it from Microsoft"); return result; }
                using (p)
                {
                    var stderr = new StringBuilder();
                    p.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (stderr) stderr.AppendLine(e.Data); };
                    p.BeginErrorReadLine();
                    string line; int done = 0;
                    while ((line = p.StandardOutput.ReadLine()) != null)
                    {
                        if (line.StartsWith("ok ")) progress(string.Format("Streamed data: {0}/{1}", ++done, entries.Count));
                        else if (line.StartsWith("fail ")) errors.Add(line.Substring(5).Replace(scratch + Path.DirectorySeparatorChar, ""));
                    }
                    p.WaitForExit();
                    string err; lock (stderr) err = stderr.ToString();
                    if (p.ExitCode != 0 && err.Length > 0) errors.Add("streamed data: " + err.Split('\n')[0].Trim());
                }
                foreach (var kv in entries)
                {
                    string f = Path.Combine(scratch, kv.Key.ToString("X16") + ".bin");
                    if (File.Exists(f)) result[kv.Key] = File.ReadAllBytes(f);
                }
            }
            finally
            {
                try { File.Delete(requests); } catch (IOException) { }
                try { Directory.Delete(scratch, true); } catch (IOException) { }
            }
            return result;
        }

        public static int Run(string gameDir, IEnumerable<Bo4AssetExporter.ImageJob> jobs, string outDir, List<string> errors, Action<string> progress,
                              IDictionary<string, double> peaks = null, Func<bool> cancelled = null)
        {
            var all = jobs.GroupBy(j => j.FileName, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
            if (all.Count == 0) return 0;
            Func<bool> stop = () => cancelled != null && cancelled();
            if (stop()) return 0;

            // images resident in memory (most UI / 2D) are decoded here - only streamed ones need the .NET 8 helper
            int ok = 0;
            Directory.CreateDirectory(outDir);
            foreach (var j in all.Where(x => x.Resident != null))
            {
                if (stop()) return ok;
                try
                {
                    var rgba = TextureDecoder.Decode(j.Resident, j.Format, j.Width, j.Height);
                    if (rgba == null) { errors.Add(j.FileName + ": DXGI format " + j.Format + " isn't supported yet"); continue; }
                    if (j.Normal && j.Format != 83 && j.Format != 84) TextureDecoder.RebuildZ(rgba);
                    TextureDecoder.SavePng(Path.Combine(outDir, j.FileName), rgba, j.Width, j.Height);
                    ok++;
                }
                catch (Exception ex) { errors.Add(j.FileName + ": " + ex.Message); }
            }
            var list = all.Where(x => x.Resident == null).ToList();
            if (list.Count == 0 || stop()) return ok;

            string tool = Path.Combine(ToolsDir, "bo4images.dll");
            if (!File.Exists(tool)) { errors.Add("textures: tools\\bo4images.dll is missing"); return ok; }

            // Oodle comes from the user's own BO4 install
            string oodle = Path.Combine(ToolsDir, "oo2core_6_win64.dll");
            if (!File.Exists(oodle))
            {
                string src = Path.Combine(gameDir, "oo2core_6_win64.dll");
                if (!File.Exists(src)) { errors.Add("textures: oo2core_6_win64.dll wasn't found in the Black Ops 4 folder"); return ok; }
                File.Copy(src, oodle);
            }

            // Rebuild the index after a game update (the build info changes)
            string buildInfo = Path.Combine(gameDir, ".build.info");
            if (File.Exists(IndexPath) && File.Exists(buildInfo) && File.GetLastWriteTimeUtc(buildInfo) > File.GetLastWriteTimeUtc(IndexPath))
                File.Delete(IndexPath);
            if (!File.Exists(IndexPath)) progress("Indexing Black Ops 4's xpaks (first time only)…");

            string requests = Path.Combine(Path.GetTempPath(), "bo4images_" + Process.GetCurrentProcess().Id + ".txt");
            File.WriteAllLines(requests, list.Select(j => string.Join("\t", j.Key.ToString("X16"), j.RawSize, j.Format, j.Width, j.Height, Path.Combine(outDir, j.FileName), j.Normal ? "normal" : "")), Encoding.UTF8);

            try
            {
                var psi = new ProcessStartInfo("dotnet", "\"" + tool + "\" \"" + gameDir.TrimEnd('\\') + "\" \"" + IndexPath + "\" \"" + requests + "\"")
                {
                    WorkingDirectory = ToolsDir,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                };
                Process p;
                try { p = Process.Start(psi); }
                catch (System.ComponentModel.Win32Exception)
                {
                    errors.Add("textures: the .NET 8 runtime (dotnet) is needed to export textures - install it from Microsoft");
                    return 0;
                }
                using (p)
                {
                    var stderr = new StringBuilder();
                    p.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (stderr) stderr.AppendLine(e.Data); };
                    p.BeginErrorReadLine();
                    string line;
                    // cancelled: the helper is stopped, and a PNG it was part-way through is deleted (the caller writes image
                    // entries for the PNGs that exist)
                    var started = DateTime.UtcNow.AddSeconds(-2);
                    var done = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    while ((line = p.StandardOutput.ReadLine()) != null)
                    {
                        if (stop())
                        {
                            try { if (!p.HasExited) p.Kill(); p.WaitForExit(5000); } catch (Exception) { }
                            foreach (var j in list)
                            {
                                string path = Path.Combine(outDir, j.FileName);
                                try { if (!done.Contains(path) && File.Exists(path) && File.GetLastWriteTimeUtc(path) >= started) File.Delete(path); } catch (Exception) { }
                            }
                            errors.Add("textures: cancelled - " + (list.Count - done.Count) + " not exported");
                            return ok;
                        }
                        if (line.StartsWith("ok "))
                        {
                            ok++; progress(string.Format("Textures: {0}/{1}", ok, all.Count)); // ok includes the resident ones decoded above
                            // "ok <path>\tpeak <white point>" for HDR textures
                            var parts = line.Substring(3).Split('\t');
                            done.Add(parts[0]);
                            double peak;
                            if (peaks != null && parts.Length >= 2 && parts[1].StartsWith("peak ") &&
                                double.TryParse(parts[1].Substring(5), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out peak))
                                peaks[Path.GetFileName(parts[0])] = peak;
                        }
                        else if (line.StartsWith("fail "))
                        {
                            // "fail <path>.png: reason" (Path.GetFileName would cut at the ':' and lose the name)
                            string rest = line.Substring(5);
                            int cut = rest.IndexOf(".png: ", StringComparison.OrdinalIgnoreCase);
                            errors.Add(cut > 0 ? Path.GetFileName(rest.Substring(0, cut + 4)) + rest.Substring(cut + 4) : rest);
                        }
                        else if (line.StartsWith("indexed ")) progress("Exporting textures…");
                    }
                    p.WaitForExit();
                    string err; lock (stderr) err = stderr.ToString();
                    if (p.ExitCode != 0 && err.Length > 0) errors.Add("textures: " + err.Split('\n')[0].Trim());
                }
            }
            finally { try { File.Delete(requests); } catch (IOException) { } }
            return ok;
        }
    }
}
