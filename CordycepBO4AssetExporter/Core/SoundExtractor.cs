using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace CordycepBO4AssetExporter.Core
{
    /// <summary>
    /// Writes the audio a sound bank's aliases play as WAVs, by running tools\bo4images.dll --sounds (the .NET 8 helper that
    /// also does textures). It reads BO4's sound banks (zone\snd\...\*.sab*) straight out of the game's CASC storage - each
    /// entry is a whole FLAC file - and decodes them to PCM WAV at their own rate / channels / bit depth.
    /// </summary>
    public static class SoundExtractor
    {
        static string ToolsDir { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools"); } }

        /// <summary>Cached list of every sound bank entry - built by the helper on first use (and again after a game update).</summary>
        static string IndexPath
        {
            get { return Path.Combine(AppInfo.RoamingDir, "bo4_sab.index"); }
        }

        /// <summary>Exports (file hash, FileSpec) jobs under soundAssetsDir. A WAV that's already there is kept (counted in
        /// existing). Returns how many were written; failures (with reasons) go to errors.</summary>
        public static int Run(string gameDir, IEnumerable<KeyValuePair<long, string>> jobs, string soundAssetsDir, List<string> errors, Action<string> progress, out int existing)
        {
            existing = 0;
            var all = jobs.GroupBy(j => j.Value, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
            var list = new List<KeyValuePair<long, string>>();
            foreach (var j in all) { if (File.Exists(Path.Combine(soundAssetsDir, j.Value))) existing++; else list.Add(j); }
            if (list.Count == 0) return 0;

            string tool = Path.Combine(ToolsDir, "bo4images.dll");
            if (!File.Exists(tool)) { errors.Add("sounds: tools\\bo4images.dll is missing"); return 0; }

            // Rebuild the index after a game update (the build info changes)
            string buildInfo = Path.Combine(gameDir, ".build.info");
            if (File.Exists(IndexPath) && File.Exists(buildInfo) && File.GetLastWriteTimeUtc(buildInfo) > File.GetLastWriteTimeUtc(IndexPath))
                File.Delete(IndexPath);
            if (!File.Exists(IndexPath)) progress("Indexing Black Ops 4's sound banks (first time only)…");

            string requests = Path.Combine(Path.GetTempPath(), "bo4sounds_" + Process.GetCurrentProcess().Id + ".txt");
            File.WriteAllLines(requests, list.Select(j => j.Key.ToString("X16") + "\t" + Path.Combine(soundAssetsDir, j.Value)), Encoding.UTF8);
            int ok = 0;
            try
            {
                var psi = new ProcessStartInfo("dotnet", "\"" + tool + "\" --sounds \"" + gameDir.TrimEnd('\\') + "\" \"" + IndexPath + "\" \"" + requests + "\"")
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
                    errors.Add("sounds: the .NET 8 runtime (dotnet) is needed to export sound files - install it from Microsoft");
                    return 0;
                }
                using (p)
                {
                    var stderr = new StringBuilder();
                    p.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (stderr) stderr.AppendLine(e.Data); };
                    p.BeginErrorReadLine();
                    string line;
                    while ((line = p.StandardOutput.ReadLine()) != null)
                    {
                        if (line.StartsWith("ok ")) { ok++; progress(string.Format("Sound files: {0}/{1}", ok, list.Count)); }
                        else if (line.StartsWith("fail "))
                        {
                            // "fail <path>.wav: reason" - keep the path relative to sound_assets
                            string rest = line.Substring(5);
                            int cut = rest.IndexOf(".wav: ", StringComparison.OrdinalIgnoreCase);
                            string file = cut > 0 ? rest.Substring(0, cut + 4) : rest;
                            if (file.StartsWith(soundAssetsDir, StringComparison.OrdinalIgnoreCase)) file = file.Substring(soundAssetsDir.Length).TrimStart('\\');
                            errors.Add(file + (cut > 0 ? rest.Substring(cut + 4) : ""));
                        }
                        else if (line.StartsWith("indexed ")) progress("Exporting sound files…");
                    }
                    p.WaitForExit();
                    string err; lock (stderr) err = stderr.ToString();
                    if (p.ExitCode != 0 && err.Length > 0) errors.Add("sounds: " + err.Split('\n')[0].Trim());
                }
            }
            finally { try { File.Delete(requests); } catch (IOException) { } }
            return ok;
        }
    }
}
