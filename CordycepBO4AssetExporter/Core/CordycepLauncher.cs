using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace CordycepBO4AssetExporter.Core
{
    /// <summary>
    /// Starts Cordycep.CLI with the RunBO4.bat command (plus "load" for each fast file) and waits until it has loaded them.
    /// Progress comes from Cordycep's Log.txt, which it writes as it goes ("Loading: zm_escape (1/1)...", "Loaded: zm_escape").
    /// Its console window stays open, so if anything needs typing into it the user can.
    /// </summary>
    public static class CordycepLauncher
    {
        const string ProcessName = "Cordycep.CLI";
        // Give up if the log hasn't moved for this long (a big fast file takes well under a minute)
        static readonly TimeSpan IdleTimeout = TimeSpan.FromMinutes(10);
        // Log quiet this long while something's still not loaded: tell the user how to load it by hand
        static readonly TimeSpan HintAfter = TimeSpan.FromSeconds(20);

        // "[ 28-09-2026 23-24-24    ] Loaded: zm_escape" -> "Loaded: zm_escape"
        static readonly Regex LogLine = new Regex(@"^\[[^\]]*\]\s*(.*)$");
        static readonly Regex LoadedLine = new Regex(@"^Loaded:\s*(\S+)\s*$", RegexOptions.IgnoreCase);
        static readonly Regex LoadingLine = new Regex(@"^Loading:\s*(\S+)\s*(\(\d+/\d+\))?", RegexOptions.IgnoreCase);

        /// <summary>A Cordycep.CLI that's already running, or null.</summary>
        public static Process FindRunning()
        {
            return Process.GetProcessesByName(ProcessName).FirstOrDefault(IsAlive);
        }

        // HasExited throws "access denied" for a Cordycep running as admin - it's still running, so it counts
        static bool IsAlive(Process p)
        {
            try { return !p.HasExited; }
            catch (System.ComponentModel.Win32Exception) { return true; }
            catch (InvalidOperationException) { return false; }
        }

        /// <summary>
        /// Starts Cordycep and returns once every fast file in settings has loaded. Throws if it closes, reports a failure,
        /// goes quiet for too long, or the token is cancelled - and closes the Cordycep it started in all those cases.
        /// </summary>
        /// <param name="onStarted">Gets the process as soon as it starts, so the caller can close it if the exporter closes mid-load.</param>
        public static Process StartAndWait(CordycepSettings settings, Action<string> progress, CancellationToken cancel, Action<Process> onStarted = null)
        {
            string problem = settings.Problem();
            if (problem != null) throw new InvalidOperationException(problem);

            var loadList = settings.LoadList;
            var remaining = new HashSet<string>(loadList, StringComparer.OrdinalIgnoreCase);
            string handlerPath = Path.Combine(settings.CordycepDir, "Data", "CurrentHandler.csi");
            DateTime startedUtc = DateTime.UtcNow;
            // only read what this run writes: the last run's log is moved aside (Log.prev.txt), so a new log is read from its
            // start - Cordycep starts a fresh log each run, and one that's already as long as the old by the first look had
            // its "Loaded:" line skipped (a tiny fast file like mp_common_script, 2026-11-03)
            try
            {
                string prev = Path.Combine(Path.GetDirectoryName(settings.LogPath), "Log.prev.txt");
                if (File.Exists(settings.LogPath)) { if (File.Exists(prev)) File.Delete(prev); File.Move(settings.LogPath, prev); }
            }
            catch (Exception) { }
            long logOffset = FileLength(settings.LogPath); // 0 once moved; if it couldn't be, what's there is the last run's

            progress("Starting Cordycep…");
            var process = Process.Start(new ProcessStartInfo(settings.CordycepExe, settings.Arguments)
            {
                WorkingDirectory = settings.CordycepDir,
                UseShellExecute = false, // a console app started from a window app gets its own console window
                CreateNoWindow = false,
            });
            if (process == null) throw new InvalidOperationException("Cordycep didn't start.");
            if (onStarted != null) onStarted(process);

            try
            {
                var pending = new StringBuilder(); // a line Cordycep hasn't finished writing yet
                string lastLine = "";
                DateTime lastActivity = DateTime.UtcNow;
                bool hinted = false;
                var started = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // fast files it has begun loading

                while (true)
                {
                    cancel.ThrowIfCancellationRequested();

                    // New log text since last time
                    long length = FileLength(settings.LogPath);
                    if (length < logOffset) logOffset = 0; // Cordycep started a new log
                    string added = length > logOffset ? ReadFrom(settings.LogPath, logOffset, length) : null;
                    if (added != null) // null: couldn't read it this time - try again next pass
                    {
                        pending.Append(added);
                        logOffset = length;
                        lastActivity = DateTime.UtcNow;
                        hinted = false;

                        string text = pending.ToString();
                        int end = text.LastIndexOf('\n');
                        if (end >= 0)
                        {
                            pending.Clear();
                            pending.Append(text.Substring(end + 1));
                            foreach (string raw in text.Substring(0, end).Split('\n'))
                            {
                                var m = LogLine.Match(raw.TrimEnd('\r'));
                                string line = m.Success ? m.Groups[1].Value.Trim() : raw.Trim();
                                if (line.Length == 0 || line.StartsWith("─")) continue;
                                lastLine = line;

                                var loaded = LoadedLine.Match(line);
                                if (loaded.Success)
                                {
                                    remaining.Remove(loaded.Groups[1].Value);
                                    progress("Cordycep: " + line);
                                    continue;
                                }

                                var loading = LoadingLine.Match(line);
                                if (loading.Success)
                                {
                                    started.Add(loading.Groups[1].Value);
                                    progress("Cordycep: " + line);
                                    continue;
                                }

                                // A failure that matters: the handler / game folder, or one of the fast files we asked for -
                                // also one that doesn't name it, while a fast file of ours is loading ("An internal error has
                                // occured while loading the file: Invalid fast file content." for mp_urban_alt, 2026-11-03)
                                string lower = line.ToLowerInvariant();
                                if (lower.Contains("fail") || lower.Contains("error") || lower.Contains("unable") || lower.Contains("could not"))
                                {
                                    var loadingNow = started.Where(ff => remaining.Contains(ff)).ToList();
                                    if (lower.Contains("handler") || lower.Contains("game directory") || loadList.Any(ff => NamesFastFile(lower, ff)))
                                        throw new InvalidOperationException("Cordycep: " + line);
                                    if (loadingNow.Count > 0 && (lower.Contains("while loading") || lower.Contains("invalid fast file")))
                                        throw new InvalidOperationException("Cordycep couldn't load " + string.Join(", ", loadingNow) + ": " + line);
                                }
                                progress("Cordycep: " + line);
                            }
                        }
                    }

                    // Everything loaded, and the handler file is from this run (it's rewritten at init, before any loading)
                    if (remaining.Count == 0 && File.Exists(handlerPath) && File.GetLastWriteTimeUtc(handlerPath) >= startedUtc.AddSeconds(-2))
                        return process;

                    if (process.HasExited)
                        throw new InvalidOperationException("Cordycep closed before it finished loading" + (lastLine.Length > 0 ? " (last thing it said: " + lastLine + ")." : "."));

                    TimeSpan quiet = DateTime.UtcNow - lastActivity;
                    if (quiet > IdleTimeout)
                        throw new InvalidOperationException("Cordycep stopped doing anything before " + string.Join(", ", remaining) + " loaded (last thing it said: " + lastLine + ").");

                    // Quiet with fast files it never started on: it may not take "load" on the command line - say how to do it by hand.
                    // The log keeps being watched, so typing it in the Cordycep window carries on from here.
                    var notStarted = remaining.Where(ff => !started.Contains(ff)).ToList();
                    if (!hinted && quiet > HintAfter && notStarted.Count > 0)
                    {
                        progress("Cordycep hasn't started on " + string.Join(", ", notStarted) + ". If it's waiting for a command, type  load " + notStarted[0] + "  in its window - this will carry on once it's loaded.");
                        hinted = true;
                    }

                    Thread.Sleep(250);
                }
            }
            catch
            {
                Close(process);
                throw;
            }
        }

        // The line names this fast file itself - not its 1080_ / 4k_ / en_ versions, which some fast files don't have
        static bool NamesFastFile(string line, string fastFile)
        {
            return Regex.IsMatch(line, @"(?<![\w])" + Regex.Escape(fastFile.ToLowerInvariant()) + @"(?![\w])");
        }

        /// <summary>Closes a Cordycep this tool started.</summary>
        public static void Close(Process process)
        {
            try
            {
                if (process != null && !process.HasExited)
                {
                    process.Kill();
                    process.WaitForExit(5000);
                }
            }
            catch (Exception) { } // already gone, or not ours to close
        }

        static long FileLength(string path)
        {
            try { return File.Exists(path) ? new FileInfo(path).Length : 0; }
            catch (Exception) { return 0; }
        }

        // Cordycep has the log open while it writes, so share it
        static string ReadFrom(string path, long offset, long end)
        {
            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    fs.Seek(offset, SeekOrigin.Begin);
                    var buffer = new byte[end - offset];
                    int read = 0;
                    while (read < buffer.Length)
                    {
                        int n = fs.Read(buffer, read, buffer.Length - read);
                        if (n <= 0) break;
                        read += n;
                    }
                    return Encoding.UTF8.GetString(buffer, 0, read);
                }
            }
            catch (IOException) { return null; }
        }
    }
}
