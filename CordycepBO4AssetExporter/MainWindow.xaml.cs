using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using CordycepBO4AssetExporter.Core;

namespace CordycepBO4AssetExporter
{
    public partial class MainWindow : Window
    {
        // BSMs are usually named "<ai>_locomotion.ai_bsm" (e.g. zm_brutus_locomotion), so try those patterns too
        static readonly string[] AssetSuffixes = { ".ai_ast", ".ai_am", ".ai_asm", ".ai_bt", ".ai_bsm", "_locomotion.ai_bsm", "_idle.ai_bsm", "_move.ai_bsm" };

        readonly HashDictionary dict = new HashDictionary();
        readonly FileTypeFilter fileTypes = new FileTypeFilter();
        FileTypesWindow fileTypesWindow;
        List<Bo4Asset> assets = new List<Bo4Asset>();
        IAssetSource cordycep;   // where assets are read from: a running Cordycep, or zone images (Settings > Load assets with Wolff)
        Bo4AssetExporter exporter;
        readonly CordycepSettings cordycepSettings = CordycepSettings.Load();
        Process startedCordycep;          // a Cordycep this tool started (closed with the window if CloseOnExit)
        CancellationTokenSource launchCancel; // set while waiting for a started Cordycep to load - Load becomes Cancel

        public MainWindow()
        {
            InitializeComponent();
            OutputBox.Text = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "exported_files", "Black Ops 4");
            Loaded += async (s, e) =>
            {
                AskForMissingPaths(); // first run, or a saved path that's gone
                await LoadDefaultDictionary();
                if (cordycepSettings.UpdateNamesOnStart) await UpdateNameLists(false);
            };
            Closed += (s, e) =>
            {
                if (cordycep != null) cordycep.Dispose();
                // Mid-load it's always closed (it's half loaded); once loaded, only if the setting says so
                if (startedCordycep != null && (launchCancel != null || cordycepSettings.CloseOnExit))
                    CordycepLauncher.Close(startedCordycep);
            };
            fileTypes.Load(); // tick boxes from last time
            fileTypes.Changed += () => { UpdateFileTypesButton(); ApplyFilter(); };
            UpdateFileTypesButton();
            RigGrid.ItemsSource = rig;
            WeaponTypeBox.ItemsSource = WeaponTabTypes.Select(w => w.Key).ToList();
            WeaponTypeBox.SelectedIndex = 0;
            Bo4AssetExporter.RealEffectBrightness = cordycepSettings.RealEffectBrightness;
            Bo4AssetExporter.CustomGdtNames.UnionWith(cordycepSettings.CustomGdts);
            Bo4AssetExporter.ModelGdtNames.UnionWith(cordycepSettings.ModelGdts);
            GdtBox.Text = cordycepSettings.CustomGdt;
            PreviewModelBox.Text = cordycepSettings.AnimPreviewModel;
            UpdateSourceUi();
        }

        // What only Cordycep / the running game need is hidden while the assets come from Wolff
        void UpdateSourceUi()
        {
            bool wolff = cordycepSettings.UseWolff;
            var cordycepOnly = wolff ? Visibility.Collapsed : Visibility.Visible;
            CaptureGameButton.Visibility = cordycepOnly;
            SetCordycepPathItem.Visibility = cordycepOnly;
            CollectRunnerSlotsItem.Visibility = cordycepOnly;
            LoadSettingsItem.Header = wolff ? "Fast files to load…" : "Cordycep settings…";
            LoadSettingsItem.ToolTip = wolff ? "Which fast files Load reads, and the locale prefix" : "Fast files to load, locale prefix, closing Cordycep on exit, and the command it runs";
            LoadButton.ToolTip = wolff ? "Reads the assets straight from Black Ops 4's fast files. A fast file is converted the first time it's used (Settings ▾ > Fast files to load); neither Cordycep nor the game has to run."
                : "Reads the assets from Cordycep. If it isn't running, starts it (paths in Settings) and waits for it to load.";
            CordycepSettingsButton.ToolTip = wolff ? "Where Black Ops 4 is, and which fast files to load" : "Where Cordycep and Black Ops 4 are, and which fast files to load";
        }

        // The GDT box -> "name.gdt" (null when empty: each type's own GDT)
        static string CustomGdtFile(string text)
        {
            string n = Path.GetFileName((text ?? "").Trim());
            if (n.EndsWith(".gdt", StringComparison.OrdinalIgnoreCase)) n = n.Substring(0, n.Length - 4);
            n = Bo4Asset.SafeFileName(n.Trim());
            return n.Length == 0 ? null : n + ".gdt";
        }

        void RememberCustomGdt(string gdt)
        {
            if (!Bo4AssetExporter.CustomGdtNames.Add(gdt)) return;
            cordycepSettings.CustomGdts.Add(gdt);
            cordycepSettings.Save();
        }

        void GdtBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            string gdt = CustomGdtFile(GdtBox.Text);
            GdtHint.Visibility = GdtBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            GdtBox.ToolTip = gdt == null ? "Empty: each type goes into its own GDT in source_data (t8_materials.gdt, t8_xmodels.gdt...). A weapon export puts what the gun owns into the gun's own GDT, named as its folder (wpn_t8_smg_capacity.gdt)."
                : "Everything exported goes into source_data\\" + gdt + " - models, anims, materials, weapons... An asset already in it is replaced. Weapon folders keep the gun's name (black_ops_4\\wpn_t8_smg_capacity).";
            if (!IsLoaded || cordycepSettings.CustomGdt == GdtBox.Text) return;
            cordycepSettings.CustomGdt = GdtBox.Text;
            cordycepSettings.Save();
        }

        void UpdateFileTypesButton()
        {
            FileTypesButton.Content = string.Format("File types ({0}/{1})…", fileTypes.Count, fileTypes.Total);
        }

        // One window at a time; changes in it apply to the list straight away
        void FileTypes_Click(object sender, RoutedEventArgs e)
        {
            if (fileTypesWindow != null) { fileTypesWindow.Activate(); return; }
            fileTypesWindow = new FileTypesWindow(fileTypes, BundleCounts, k => cordycepSettings.Includes.Contains(k), SetInclude) { Owner = this };
            fileTypesWindow.Closed += (s, a) => fileTypesWindow = null;
            fileTypesWindow.Show();
        }

        // How many script bundles of each bundle type are loaded (for the File types window's bundle boxes)
        IDictionary<string, int> BundleCounts()
        {
            return assets.Where(a => a.Type == Bo4AssetType.ScriptBundle)
                .GroupBy(a => FileTypeFilter.BundleKey(a.BundleType), StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
        }

        void Status(string text)
        {
            StatusText.Text = text;
            if (progressWindow != null) progressWindow.Update(text);
        }

        // the export progress pop-up (open while an export runs; it shows the status messages)
        ProgressWindow progressWindow;
        // set by the pop-up's Cancel: an export stops starting new work (what's finished keeps its GDT entries)
        volatile bool exportCancelled;
        bool ExportCancelled() { return exportCancelled; }

        // ...and the same as a token, for waits that take one (Cordycep loading)
        System.Threading.CancellationTokenSource exportCts = new System.Threading.CancellationTokenSource();

        void ShowProgress(string header)
        {
            exportCancelled = false;
            exportCts = new System.Threading.CancellationTokenSource();
            var cts = exportCts;
            progressWindow = new ProgressWindow(this, header);
            progressWindow.CancelRequested += () => { exportCancelled = true; cts.Cancel(); };
            progressWindow.Show();
        }

        void HideProgress()
        {
            if (progressWindow == null) return;
            var w = progressWindow;
            progressWindow = null;
            w.Finish();
        }

        async Task LoadDefaultDictionary()
        {
            // strings.txt plus every word list in dictionaries\ (e.g. the hash-slinging-slasher name lists)
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            var files = new List<string>();
            string strings = Path.Combine(baseDir, "strings.txt");
            if (File.Exists(strings)) files.Add(strings);
            string dictDir = Path.Combine(baseDir, "dictionaries");
            // word lists, plus Saluki (.cdb) / Greyhound (.wni) name databases
            if (Directory.Exists(dictDir))
                files.AddRange(Directory.GetFiles(dictDir).Where(f => f.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".cdb", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".wni", StringComparison.OrdinalIgnoreCase)).OrderBy(f => f));
            if (files.Count == 0) { UpdateDictText(); Status("No dictionary found next to the exe; names will show as hashes."); return; }

            Status("Loading dictionary…");
            SetBusy(true);
            await Task.Run(() => { foreach (var f in files) dict.LoadFile(f); });
            SetBusy(false);
            UpdateDictText();
            Status(cordycepSettings.UseWolff ? "Ready. Click \"Load Black Ops 4\" - it reads the fast files directly, no Cordycep or game needed."
                : "Ready. Click \"Load Black Ops 4\" - it uses Cordycep if it's already running, or starts it.");
        }

        void UpdateDictText() { DictText.Text = dict.Count.ToString("N0") + " known strings"; }

        // ---- name lists: dictionaries\hss_*.txt kept up to date from hash-slinging-slasher (what Saluki reads), merged by hash
        bool updatingNames;

        async Task UpdateNameLists(bool manual)
        {
            if (updatingNames) return;
            updatingNames = true;
            UpdateNamesItem.IsEnabled = false;
            string dictDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dictionaries");
            // a manual update downloads the HSS lists even when the commit hasn't changed (a list file may have been deleted or
            // replaced); Saluki's name packs (~70 MB) only when cod-name-db has a newer release
            string last = manual ? "" : cordycepSettings.NamesCommit, lastPacks = cordycepSettings.NamePacksVersion;
            Action<string> progress = msg => Dispatcher.BeginInvoke(new Action(() => Status(msg)));
            if (manual) Status("Checking the name lists…");
            try
            {
                var r = await Task.Run(() => NameListUpdater.Update(dictDir, last, lastPacks, manual ? progress : null));
                if (r.Commit.Length > 0) cordycepSettings.NamesCommit = r.Commit;
                if (r.PackVersion.Length > 0) cordycepSettings.NamePacksVersion = r.PackVersion;
                cordycepSettings.Save();
                // the new names straight into the loaded dictionary (no restart) - only while nothing else is reading it (a load /
                // export runs on another thread); otherwise they're on disk for the next start. Assets already listed keep
                // their names until Black Ops 4 is loaded again
                bool live = (r.NewLines.Count > 0 || r.NewPacks.Count > 0) && LoadButton.IsEnabled;
                if (live)
                {
                    string tmp = Path.Combine(Path.GetTempPath(), AppInfo.TempPrefix + "names_" + Guid.NewGuid().ToString("N") + ".txt");
                    File.WriteAllLines(tmp, r.NewLines);
                    try { dict.LoadFile(tmp); } finally { try { File.Delete(tmp); } catch (Exception) { } }
                    foreach (var pack in r.NewPacks) dict.LoadFile(pack);
                    UpdateDictText();
                }
                string msg = r.UpToDate ? "Name lists are up to date."
                    : r.Added > 0 ? string.Format("Name lists updated: {0:N0} new names{1}.", r.Added, !live ? " - used from the next start" : assets.Count > 0 ? " - load Black Ops 4 again to see them in the list" : "")
                    : "Name lists checked - no new names.";
                if (r.Errors.Count > 0) msg += " Some lists couldn't be downloaded: " + string.Join("; ", r.Errors.Take(3));
                // a quiet start-up check only speaks up when it changed something
                if (manual || r.Added > 0 || r.Errors.Count > 0) Status(msg);
            }
            catch (Exception ex)
            {
                if (manual) Status("Couldn't update the name lists: " + ex.Message);
            }
            finally
            {
                updatingNames = false;
                UpdateNamesItem.IsEnabled = true;
            }
        }

        async void UpdateNames_Click(object sender, RoutedEventArgs e) { await UpdateNameLists(true); }

        void UpdateNamesOnStart_Click(object sender, RoutedEventArgs e)
        {
            cordycepSettings.UpdateNamesOnStart = UpdateNamesOnStartItem.IsChecked;
            cordycepSettings.Save();
            Status(cordycepSettings.UpdateNamesOnStart ? "The name lists will be checked for updates when the exporter starts." : "The name lists won't be checked at start (Settings ▾ > Update name lists now).");
        }

        void SetBusy(bool busy)
        {
            LoadButton.IsEnabled = !busy;
            DictButton.IsEnabled = !busy;
            CordycepSettingsButton.IsEnabled = !busy;
            this.busy = busy;
            UpdateExportButtons();
            Cursor = busy ? System.Windows.Input.Cursors.Wait : null;
        }

        bool busy;

        // The bottom bar exports the tab that's showing
        bool AnimsShown { get { return MainTabs.SelectedItem == AnimsTab; } }
        bool ModelsShown { get { return MainTabs.SelectedItem == ModelsTab; } }
        bool WeaponsShown { get { return MainTabs.SelectedItem == WeaponsTab; } }
        DataGrid ShownGrid { get { return AnimsShown ? AnimGrid : ModelsShown ? ModelGrid : WeaponsShown ? WeaponGrid : AssetGrid; } }

        void UpdateExportButtons()
        {
            ExportAllButton.IsEnabled = !busy && assets.Count > 0;
            ExportSelectedButton.IsEnabled = !busy && ShownGrid.SelectedItems.Count > 0;
        }

        void MainTabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (e.Source != MainTabs) return; // the grids' and dropdowns' selection events bubble up through the tabs
            UpdateExportButtons();
        }

        void CordycepSettings_Click(object sender, RoutedEventArgs e) { ShowCordycepSettings(); }

        bool ShowCordycepSettings()
        {
            return new CordycepSettingsWindow(cordycepSettings) { Owner = this }.ShowDialog() == true;
        }

        // Settings ▾ - opens its menu under the button, with the current paths as tooltips
        void SettingsMenu_Click(object sender, RoutedEventArgs e)
        {
            SetCordycepPathItem.ToolTip = PathTip(cordycepSettings.CordycepExe, File.Exists(cordycepSettings.CordycepExe));
            SetGamePathItem.ToolTip = PathTip(cordycepSettings.GameDir, Directory.Exists(cordycepSettings.GameDir));
            string bo3 = ModToolsDir();
            SetModToolsPathItem.ToolTip = (bo3 != null ? "Now: " + bo3 : "Not set")
                + " - its own / community GDTs are read so an export doesn't write a second copy of what's already ported there";
            UseWolffItem.IsChecked = cordycepSettings.UseWolff;
            ExportRawItem.IsChecked = cordycepSettings.ExportRaw;
            ExportShadersItem.IsChecked = cordycepSettings.ExportShaders;
            ExportSoundsItem.IsChecked = cordycepSettings.ExportSounds;
            ExportBo3MatchesItem.IsChecked = cordycepSettings.ExportBo3Matches;
            RealBrightnessItem.IsChecked = cordycepSettings.RealEffectBrightness;
            CheckModToolsItem.IsChecked = cordycepSettings.CheckModTools;
            UpdateNamesOnStartItem.IsChecked = cordycepSettings.UpdateNamesOnStart;
            SettingsMenu.PlacementTarget = CordycepSettingsButton;
            SettingsMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            SettingsMenu.IsOpen = true;
        }

        static string PathTip(string path, bool exists)
        {
            if (string.IsNullOrWhiteSpace(path)) return "Not set";
            return "Now: " + path + (exists ? "" : "  (not found)");
        }

        void UseWolff_Click(object sender, RoutedEventArgs e)
        {
            cordycepSettings.UseWolff = UseWolffItem.IsChecked;
            cordycepSettings.Save();
            UpdateSourceUi();
            Status(cordycepSettings.UseWolff ? "Load will read the fast files with Wolff - no Cordycep or game needed." : "Load will use Cordycep.");
        }

        void ExportRaw_Click(object sender, RoutedEventArgs e)
        {
            cordycepSettings.ExportRaw = ExportRawItem.IsChecked;
            cordycepSettings.Save();
            Status(cordycepSettings.ExportRaw ? "Exports will also write the raw BO4 data to raw\\ in the export folder." : "Raw BO4 data won't be exported.");
        }

        void ExportSounds_Click(object sender, RoutedEventArgs e)
        {
            cordycepSettings.ExportSounds = ExportSoundsItem.IsChecked;
            cordycepSettings.Save();
            Status(cordycepSettings.ExportSounds ? "Exporting a sound bank will also write its audio as WAVs to sound_assets\\ in the export folder." : "Sound banks will export their alias CSV only.");
        }

        // Settings ▾ > Collect effects' runner slots: Cordycep started on ONE fast file at a time (core_ / mp_ / zm_, never wz_),
        // each load's placeholder runner slots added to dictionaries\bo4_fx_runner_slots.tsv, Cordycep closed, next - so the
        // list Capture from game fills covers everything without a big load (low RAM). Done files are remembered (resumes).
        async void CollectRunnerSlots_Click(object sender, RoutedEventArgs e)
        {
            if (busy) return;
            if (CordycepLauncher.FindRunning() != null) { Status("Close Cordycep first - this starts its own, one fast file at a time."); return; }
            string ffList = Path.Combine(AppInfo.RoamingDir, "fastfiles.txt");
            if (!File.Exists(ffList)) { Status("No fast file list yet - open Settings ▾ > fast files once so the exporter lists the game's fast files."); return; }
            var all = File.ReadAllLines(ffList).Select(l => l.Trim()).Where(l => System.Text.RegularExpressions.Regex.IsMatch(l, "^(core|mp|zm)_\\w+$")).ToList();
            string donePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dictionaries", "bo4_fx_runner_slots_ffs.tsv");
            // done (or failed for good: "<ff>\tfailed: <why>" - Cordycep says its content is invalid) - first column
            var done = new HashSet<string>((File.Exists(donePath) ? File.ReadAllLines(donePath) : new string[0]).Select(l => l.Split('\t')[0].Trim()), StringComparer.OrdinalIgnoreCase);
            var todo = all.Where(f => !done.Contains(f)).ToList();
            if (todo.Count == 0) { Status("Every core_ / mp_ / zm_ fast file has been collected (" + Bo4FxRunners.SlotCount + " runner slots) - delete dictionaries\\bo4_fx_runner_slots_ffs.tsv to collect again."); return; }
            var s = cordycepSettings; var d = dict;
            SetBusy(true);
            ShowProgress("Collecting effects' runner slots, one fast file at a time (" + todo.Count + " to go)");
            Action<string> progress = msg => Dispatcher.BeginInvoke(new Action(() => Status(msg)));
            var errors = new List<string>(); int added = 0, n = 0;
            var token = exportCts.Token; // Cancel stops the wait for Cordycep too (it's closed)
            try
            {
                await Task.Run(() =>
                {
                    foreach (var ff in todo)
                    {
                        if (exportCancelled) break;
                        n++;
                        var one = new CordycepSettings { CordycepExe = s.CordycepExe, GameDir = s.GameDir, LocalePrefix = s.LocalePrefix, FastFiles = ff, CommonFiles = "" };
                        System.Diagnostics.Process p = null;
                        try
                        {
                            p = CordycepLauncher.StartAndWait(one, m => progress(ff + " (" + n + "/" + todo.Count + "): " + m), token, started => p = started);
                            using (var cy = Cordycep.Attach(p))
                            {
                                var x = new Bo4AssetExporter(cy.Memory, d, cy.Strings);
                                added += Bo4FxRunners.AddSlots(x.PlaceholderRunnerSlots(cy.GetAssetHeaders(33)));
                            }
                            File.AppendAllText(donePath, ff + "\r\n");
                            progress(string.Format("{0} done ({1}/{2}) - {3} new runner slots so far", ff, n, todo.Count, added));
                        }
                        catch (OperationCanceledException) { break; }
                        catch (Exception ex)
                        {
                            errors.Add(ff + ": " + ex.Message);
                            // Cordycep can't read this one at all: not tried again on the next run
                            if (ex.Message.IndexOf("invalid fast file", StringComparison.OrdinalIgnoreCase) >= 0)
                                try { File.AppendAllText(donePath, ff + "\tfailed: " + ex.Message.Replace('\t', ' ').Replace("\r", "").Replace("\n", " ") + "\r\n"); } catch (Exception) { }
                        }
                        finally { CordycepLauncher.Close(p); }
                    }
                });
            }
            finally { HideProgress(); }
            SetBusy(false);
            Status(string.Format("{0}Runner slots collected from {1} fast files: {2} new, {3} in all ({4} still to capture from the game){5}",
                exportCancelled ? "Cancelled (resumes where it stopped). " : "", n, added, Bo4FxRunners.SlotCount, Bo4FxRunners.Missing().Count,
                errors.Count > 0 ? " · " + errors.Count + " failed: " + string.Join("; ", errors.Take(3)) : ""));
        }

        // Capture from game: the running Black Ops 4, read only. Its asset lookup table is saved to live_game\<map>_lookup.tsv,
        // and the runner links Cordycep can't give (dictionaries\bo4_fx_runner_slots.tsv, listed on Load) are read from the
        // game's own effects into dictionaries\bo4_fx_runners.tsv - once per map, then exports never need the game
        async void CaptureGame_Click(object sender, RoutedEventArgs e)
        {
            if (busy) return;
            if (Bo4FxRunners.SlotCount == 0)
            {
                Status("Load Black Ops 4 first (Cordycep) - the exporter needs to know which effects' runners Cordycep leaves empty before it can capture them from the game.");
                return;
            }
            var d = dict;
            string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "live_game");
            SetBusy(true);
            ShowProgress("Capturing effects' runners from Black Ops 4");
            Action<string> progress = msg => Dispatcher.BeginInvoke(new Action(() => Status(msg)));
            string result = null;
            try
            {
                result = await Task.Run(() =>
                {
                    progress("Reading the running Black Ops 4's asset lookup table…");
                    var g = Bo4LiveGame.Attach();
                    if (g == null) return null;
                    try
                    {
                        string map = g.MapName(d);
                        // the map name is a guess, so each capture's dump gets its own file (never overwrites another map's)
                        g.WriteLookup(Path.Combine(dir, Bo4Asset.SafeFileName(map) + "_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + "_lookup.tsv"), d, map);
                        var gx = new Bo4AssetExporter(g.Memory, d, 0);
                        var missing = Bo4FxRunners.Missing();
                        var byFx = missing.GroupBy(s => s.Item1).ToDictionary(k => k.Key, k => k.ToList());
                        var links = new List<KeyValuePair<Tuple<long, int, int>, long>>();
                        // an effect's runner names at the wanted slots from one of the game's copies of it (the most filled wins)
                        Func<long, List<long>, int> take = (fx, candidates) =>
                        {
                            List<KeyValuePair<Tuple<long, int, int>, long>> best = null;
                            foreach (long c in candidates)
                            {
                                var per = gx.RunnerNamesOf(c);
                                if (per == null) continue;
                                var got = byFx[fx].Where(s => s.Item2 < per.Count && s.Item3 < per[s.Item2].Count && per[s.Item2][s.Item3] != 0)
                                    .Select(s => new KeyValuePair<Tuple<long, int, int>, long>(s, per[s.Item2][s.Item3])).ToList();
                                if (best == null || got.Count > best.Count) best = got;
                            }
                            if (best != null) links.AddRange(best);
                            return best == null ? 0 : best.Count;
                        };
                        var notFound = new HashSet<long>();
                        foreach (var fx in byFx.Keys)
                        {
                            long h = g.Find(fx);
                            if (h == 0 || take(fx, new List<long> { h }) == 0) notFound.Add(fx);
                        }
                        // the rest: the game's whole memory, once
                        if (notFound.Count > 0 && !exportCancelled)
                        {
                            var hits = g.ScanForHashes(notFound, ExportCancelled, progress);
                            foreach (var kv in hits) take(kv.Key, kv.Value);
                        }
                        int added = Bo4FxRunners.AddRunners(links, d);
                        int filledFx = links.Select(l => l.Key.Item1).Distinct().Count();
                        return string.Format("{0}{1}: {2} runner links captured from {3} effects ({4} new) - {5} of {6} placeholder runners now known ({7} still missing: their effects aren't loaded in this map)",
                            exportCancelled ? "Cancelled - kept what was found. " : "", map, links.Count, filledFx, added, Bo4FxRunners.CapturedCount, Bo4FxRunners.SlotCount, Bo4FxRunners.Missing().Count);
                    }
                    finally { g.Dispose(); }
                });
            }
            catch (Exception ex) { result = "Couldn't read Black Ops 4: " + ex.Message; }
            finally { HideProgress(); }
            SetBusy(false);
            if (exporter != null) exporter.ResetFxEmptyCache();
            Status(result ?? "Black Ops 4 isn't running - start it, go into a match on the map you want, then press Capture from game.");
        }

        void CheckModTools_Click(object sender, RoutedEventArgs e)
        {
            cordycepSettings.CheckModTools = CheckModToolsItem.IsChecked;
            cordycepSettings.Save();
            string dir = ModToolsDir();
            Status(cordycepSettings.CheckModTools
                ? (dir != null ? "Exports will skip what the GDTs in " + dir + " already have (referenced instead)." : "Exports would skip what your BO3 GDTs already have, but the Black Ops III folder wasn't found - set it in Settings ▾.")
                : "The BO3 folder's GDTs won't be looked at - exports write everything they pull in.");
        }

        void RealBrightness_Click(object sender, RoutedEventArgs e)
        {
            cordycepSettings.RealEffectBrightness = Bo4AssetExporter.RealEffectBrightness = RealBrightnessItem.IsChecked;
            cordycepSettings.Save();
            Status(cordycepSettings.RealEffectBrightness ? "Effect materials will keep BO4's real brightness - the map needs t8_bloom.dll and t8_tonemap.dll (bo3_usermap_files)." : "Effect materials will be adjusted for BO3's own bloom - no DLL needed.");
        }

        void ExportBo3Matches_Click(object sender, RoutedEventArgs e)
        {
            cordycepSettings.ExportBo3Matches = ExportBo3MatchesItem.IsChecked;
            cordycepSettings.Save();
            Status(cordycepSettings.ExportBo3Matches ? "Assets identical to BO3's will be written too, under BO3's name (not ones whose BO3 entry is already in a GDT in the export folder)." : "Assets identical to BO3's won't be written - BO3's are used.");
        }

        // Models tab > Settings: any mix of .xmodel_bin (+ GDT entry), .semodel and .cast, and all LODs or the best one
        bool GetModelOption(string key)
        {
            switch (key)
            {
                case "bin": return cordycepSettings.ModelBin;
                case "semodel": return cordycepSettings.ModelSEModel;
                case "cast": return cordycepSettings.ModelCast;
                default: return cordycepSettings.ModelAllLods;
            }
        }

        void SetModelOption(string key, bool on)
        {
            switch (key)
            {
                case "bin": cordycepSettings.ModelBin = on; break;
                case "semodel": cordycepSettings.ModelSEModel = on; break;
                case "cast": cordycepSettings.ModelCast = on; break;
                default: cordycepSettings.ModelAllLods = on; break;
            }
            cordycepSettings.Save();
            if (exporter != null) ApplyModelFormats(exporter);
            var formats = new List<string>();
            if (cordycepSettings.ModelBin) formats.Add(".xmodel_bin + GDT entry");
            if (cordycepSettings.ModelSEModel) formats.Add(".semodel");
            if (cordycepSettings.ModelCast) formats.Add(".cast");
            Status(formats.Count > 0 ? "Models will export " + (cordycepSettings.ModelAllLods ? "every LOD" : "their best LOD") + " as " + string.Join(", ", formats) + "." : "No model format is ticked - models won't write anything.");
            ShowPreview();
        }

        // ---- the Models / Weapons / Animations tabs' Settings… windows (only settings - the tabs list everything)
        TypeSettingsWindow modelSettingsWindow, weaponSettingsWindow, animSettingsWindow;

        void ModelSettings_Click(object sender, RoutedEventArgs e)
        {
            if (modelSettingsWindow != null) { modelSettingsWindow.Activate(); return; }
            modelSettingsWindow = new TypeSettingsWindow("Model settings",
                "Models (xmodel) export in the formats ticked here, into model_export\\black_ops_4\\<model>. Streamed LODs are read from Black Ops 4's xpaks (needs the Black Ops 4 folder and the .NET 8 runtime).",
                panel =>
                {
                    TypeSettingsWindow.Header(panel, "Formats");
                    TypeSettingsWindow.Box(panel, "xmodel_bin", "BO3's .xmodel_bin, plus the model's xmodel GDT entry pointing at it (LODs, physics preset, bullet collision, submodels) - ready to link. Cosmetic bones are marked cosmetic.",
                        GetModelOption("bin"), v => SetModelOption("bin", v));
                    TypeSettingsWindow.Box(panel, "SEModel", "A .semodel next to the .xmodel_bin (centimetres), for SE Tools in Maya. SEModel can't mark cosmetic bones: they're the skeleton's last bones.",
                        GetModelOption("semodel"), v => SetModelOption("semodel", v));
                    TypeSettingsWindow.Box(panel, "CAST", "A .cast next to the .xmodel_bin (centimetres, like Saluki's), for the Cast plugin in Maya. Cast can't mark cosmetic bones: they're the skeleton's last bones - mark them with CoDMayaTools' Mark Cosmetic.",
                        GetModelOption("cast"), v => SetModelOption("cast", v));
                    TypeSettingsWindow.Header(panel, "Detail");
                    TypeSettingsWindow.Box(panel, "All LODs", "Every LOD the model has (<model>_LOD1.xmodel_bin... in the GDT's LOD slots, a _LOD<n> .semodel / .cast each), not just the best one. LOD distances stay 0 - BO3 picks LODs by screen size itself, as BO4 does.",
                        GetModelOption("lods"), v => SetModelOption("lods", v));
                    // the "also export what it uses" rules for models (their materials, collmaps, physics presets, submodels)
                    var rules = Bo4AssetExporter.IncludeRules.Where(r => r.Group == "Models").ToList();
                    if (rules.Count == 0) return;
                    TypeSettingsWindow.Header(panel, "Also export what it uses");
                    foreach (var r in rules) { var rule = r; TypeSettingsWindow.Box(panel, r.Label, r.Tip, cordycepSettings.Includes.Contains(r.Key), v => SetInclude(rule.Key, v)); }
                    TypeSettingsWindow.Note(panel, "Only what's loaded is added - and each added asset follows its own type's settings.");
                }) { Owner = this };
            modelSettingsWindow.Closed += (s, a) => modelSettingsWindow = null;
            modelSettingsWindow.Show();
        }

        void WeaponSettings_Click(object sender, RoutedEventArgs e)
        {
            if (weaponSettingsWindow != null) { weaponSettingsWindow.Activate(); return; }
            weaponSettingsWindow = new TypeSettingsWindow("Weapon settings",
                "Weapons and what only weapons use (attachments, attachment uniques, camo tables, tracers, impact tables, tag FX, shared sounds, lasers, flame tables, accuracy graphs, bullet penetration) - each into its own t8_<type>.gdt in source_data, or the GDT named at the top.",
                panel =>
                {
                    TypeSettingsWindow.Header(panel, "Weapon export");
                    TypeSettingsWindow.Box(panel, "Derive weapon variants from their base", "A weapon variant (upgraded, dual optic...) exported together with its base weapon is written as a derived GDT entry - only the keys that differ, the rest inherited in APE.",
                        cordycepSettings.DeriveWeapons, SetDeriveWeapons);
                    // the camo key: T8 (BO4's camo table) or T7 (its _t7 twin, BO3's stock camos), one or the other, or neither
                    TypeSettingsWindow.Header(panel, "Camo table a weapon names (its camo key)");
                    string mode = cordycepSettings.WeaponCamoTable;
                    CheckBox t8 = null, t7 = null;
                    Action changed = () => SetWeaponCamoTable(t8.IsChecked == true ? "bo4" : t7.IsChecked == true ? "bo3" : "none");
                    t8 = TypeSettingsWindow.Box(panel, "Use T8 camo tables (BO4's camos)", "camo = the BO4 table's name, e.g. camo_t8_ar_standard - BO4's own camos with BO4's camo numbers (Blood of the Dead PaP = 155-159).",
                        mode == "bo4", v => { if (v) t7.IsChecked = false; changed(); });
                    t7 = TypeSettingsWindow.Box(panel, "Use T7 camo tables (BO3's stock camos)", "camo = the table's _t7 twin, e.g. camo_t8_ar_standard_t7 - BO3's stock camos and camo numbers on the BO4 weapon's materials.",
                        mode == "bo3", v => { if (v) t8.IsChecked = false; changed(); });
                    TypeSettingsWindow.Note(panel, "Neither ticked = weapons leave camo empty.");

                    // the weapon's models and anims, into black_ops_4\<weapon> (model_export / xanim_export)
                    TypeSettingsWindow.Header(panel, "Also export with a weapon");
                    TypeSettingsWindow.Box(panel, "Its models", "Every model the weapon's own model tables point at (view / world models, mags, loot variants, projectile) and every attachment model its attachment uniques use - into model_export\\black_ops_4\\<weapon> (Models tab settings: formats, LODs).",
                        cordycepSettings.WeaponModels, v => { cordycepSettings.WeaponModels = v; cordycepSettings.Save(); });
                    TypeSettingsWindow.Box(panel, "Its animations", "Every viewmodel anim in the weapon's anim table, on the conversion rig below + the gun, its mag and the attachments the anims need (placed as BO4 places them), each with its own joints - into xanim_export\\black_ops_4\\<weapon>, with <weapon>_animated_model in model_export\\black_ops_4\\<weapon> (Animations tab settings: formats).",
                        cordycepSettings.WeaponAnims, v => { cordycepSettings.WeaponAnims = v; cordycepSettings.Save(); });
                    TypeSettingsWindow.Box(panel, "Its sounds", "Every sound alias the gun uses (its sound keys, shared weapon sounds and its anims' sound notetracks, + the aliases they chain to) as its own alias CSV - share\\raw\\sound\\aliases\\<gun>.csv, add it to your map's .szc - with their WAVs in sound_assets (Settings > Also export sound files). Alias names BO3 also uses are written as <name>_t8, everywhere, so BO3's sound isn't played instead.",
                        cordycepSettings.WeaponSounds, v => { cordycepSettings.WeaponSounds = v; cordycepSettings.Save(); });
                    TypeSettingsWindow.Box(panel, "Also merge them into " + Bo4AssetExporter.CombinedAliasCsv, "The gun's alias rows also go into one combined CSV, share\\raw\\sound\\aliases\\" + Bo4AssetExporter.CombinedAliasCsv + " (every gun you export, re-exports replace their rows) - add that one file to your .szc instead of one per gun.",
                        cordycepSettings.CombinedSoundAliases, v => { cordycepSettings.CombinedSoundAliases = v; cordycepSettings.Save(); });
                    TypeSettingsWindow.Header(panel, "Conversion rig for its animations");
                    string folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "conversion_rigs");
                    var rigs = new List<string> { "None" };
                    if (Directory.Exists(folder))
                        rigs.AddRange(Directory.GetFiles(folder).Where(f => f.EndsWith(".mb", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".ma", StringComparison.OrdinalIgnoreCase)).Select(Path.GetFileName).OrderBy(f => f));
                    var rigBox = new ComboBox { ItemsSource = rigs, SelectedItem = rigs.Contains(cordycepSettings.WeaponConversionRig) ? cordycepSettings.WeaponConversionRig : "None", MaxWidth = 320, HorizontalAlignment = HorizontalAlignment.Left,
                        ToolTip = "The rig the viewmodel anims are converted through (the conversion_rigs folder next to the exporter - e.g. Blak's T8-T7 rig). Its own source skeleton is the arms; None: the anims aren't exported (they need arms)." };
                    rigBox.SelectionChanged += (s, a) => { cordycepSettings.WeaponConversionRig = (string)rigBox.SelectedItem == "None" ? "" : (string)rigBox.SelectedItem; cordycepSettings.Save(); };
                    panel.Children.Add(rigBox);

                    // the "also export what it uses" rules for weapons (effects, icons, camo tables, support types and what they use)
                    // + the effects the impact tables' surface FX tables play (wood / concrete / dirt... impacts) - File types >
                    // Surface FX tables' own toggle, the same switch, shown here too as weapons pull those tables in
                    var rules = Bo4AssetExporter.IncludeRules.Where(r => r.Group == "Weapons" || r.Key == "surfacefx.effects").ToList();
                    if (rules.Count == 0) return;
                    TypeSettingsWindow.Header(panel, "Also export what it uses");
                    foreach (var r in rules) { var rule = r; TypeSettingsWindow.Box(panel, r.Label, r.Tip, cordycepSettings.Includes.Contains(r.Key), v => SetInclude(rule.Key, v)); }

                    // what the effects it exports (flashes, impacts, tag FX...) use - File types > Raw files' own toggles, the same switches
                    var fxRules = Bo4AssetExporter.IncludeRules.Where(r => r.Key.StartsWith("fx.")).ToList();
                    if (fxRules.Count > 0)
                    {
                        TypeSettingsWindow.Header(panel, "Its effects: also export what they use");
                        foreach (var r in fxRules) { var rule = r; TypeSettingsWindow.Box(panel, r.Label, r.Tip, cordycepSettings.Includes.Contains(r.Key), v => SetInclude(rule.Key, v)); }
                    }

                    // what the models it exports use (the Models tab's and Materials' own toggles - the same switches)
                    var modelRules = Bo4AssetExporter.IncludeRules.Where(r => r.Group == "Models" || r.Key == "material.images").ToList();
                    if (modelRules.Count > 0)
                    {
                        TypeSettingsWindow.Header(panel, "Its models: also export what they use");
                        foreach (var r in modelRules)
                        {
                            var rule = r;
                            string label = r.Key == "material.images" ? "Their materials' textures (images)" : r.Label;
                            TypeSettingsWindow.Box(panel, label, r.Tip, cordycepSettings.Includes.Contains(r.Key), v => SetInclude(rule.Key, v));
                        }
                    }
                    TypeSettingsWindow.Note(panel, "Only what's loaded is added - and each added asset follows its own type's settings. The effect / model / texture toggles are the same ones as File types > Raw files', the Models tab's and File types > Materials'.");
                }) { Owner = this };
            weaponSettingsWindow.Closed += (s, a) => weaponSettingsWindow = null;
            weaponSettingsWindow.Show();
        }

        void AnimSettings_Click(object sender, RoutedEventArgs e)
        {
            if (animSettingsWindow != null) { animSettingsWindow.Activate(); return; }
            animSettingsWindow = new TypeSettingsWindow("Animation settings",
                "Animations (xanim) export in the formats ticked here, against the animated model set up on the Animations tab.",
                panel =>
                {
                    TypeSettingsWindow.Header(panel, "Formats");
                    TypeSettingsWindow.Box(panel, "xanim_bin", "BO3's .xanim_bin, plus the anim's xanim GDT entry pointing at it and at the animated model - ready to link.",
                        cordycepSettings.AnimBin, v => { cordycepSettings.AnimBin = v; cordycepSettings.Save(); });
                    TypeSettingsWindow.Box(panel, "SEAnim", "A .seanim (centimetres), for SE Tools in Maya.",
                        cordycepSettings.AnimSEAnim, v => { cordycepSettings.AnimSEAnim = v; cordycepSettings.Save(); });
                    TypeSettingsWindow.Box(panel, "CAST", "A .cast (centimetres, like Saluki's), for the Cast plugin in Maya.",
                        cordycepSettings.AnimCast, v => { cordycepSettings.AnimCast = v; cordycepSettings.Save(); });
                    TypeSettingsWindow.Note(panel, "The .xanim_bin is baked per frame on the animated model (world space, as CoDMayaTools writes them); .seanim / .cast keep BO4's own keys (local, centimetres). Joints: the ones selected in the joint tree, or all.");
                }) { Owner = this };
            animSettingsWindow.Closed += (s, a) => animSettingsWindow = null;
            animSettingsWindow.Show();
        }

        void ApplyModelFormats(Bo4AssetExporter x)
        {
            x.ModelBin = cordycepSettings.ModelBin;
            x.ModelCast = cordycepSettings.ModelCast;
            x.ModelSEModel = cordycepSettings.ModelSEModel;
            x.ModelAllLods = cordycepSettings.ModelAllLods;
        }

        void ExportShaders_Click(object sender, RoutedEventArgs e)
        {
            cordycepSettings.ExportShaders = ExportShadersItem.IsChecked;
            cordycepSettings.Save();
            Status(cordycepSettings.ExportShaders ? "Exporting a material will also write its BO4 shaders to bo4_shaders\\ in the export folder." : "Material shaders won't be exported.");
        }

        // Weapons tab > Settings > Derive weapon variants from their base
        void SetDeriveWeapons(bool value)
        {
            cordycepSettings.DeriveWeapons = value;
            cordycepSettings.Save();
            Status(cordycepSettings.DeriveWeapons ? "Weapon variants exported with their base weapon will be derived entries." : "Weapon variants will be written as full entries.");
        }

        void SetInclude(string key, bool on)
        {
            if (on) cordycepSettings.Includes.Add(key); else cordycepSettings.Includes.Remove(key);
            cordycepSettings.Save();
        }

        // Weapons tab > Settings > camo table: which table a weapon's camo key names (the tables are exported from their own list)
        void SetWeaponCamoTable(string mode)
        {
            cordycepSettings.WeaponCamoTable = mode;
            cordycepSettings.Save();
            if (exporter != null) exporter.WeaponCamoMode = mode;
            Status(mode == "bo4" ? "Weapons will name their BO4 camo table (export it from the Weapons tab's camo tables)."
                : mode == "bo3" ? "Weapons will name their _t7 camo table - BO3's stock camos (export it from the Weapons tab's camo tables)."
                : "Weapons will leave camo empty.");
        }

        void SetCordycepPath_Click(object sender, RoutedEventArgs e) { PickCordycepPath(); }

        void SetGamePath_Click(object sender, RoutedEventArgs e) { PickGamePath(); }

        /// <summary>Asks where Cordycep.CLI.exe is and saves it. False if cancelled.</summary>
        bool PickCordycepPath()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Where is Cordycep.CLI.exe?",
                Filter = "Cordycep.CLI.exe|Cordycep.CLI.exe|Programs (*.exe)|*.exe",
                FileName = "Cordycep.CLI.exe",
            };
            try { if (cordycepSettings.CordycepExeValid) dlg.InitialDirectory = Path.GetDirectoryName(cordycepSettings.CordycepExe); } catch (Exception) { }
            if (dlg.ShowDialog(this) != true) return false;

            cordycepSettings.CordycepExe = dlg.FileName;
            cordycepSettings.Save();
            Status("Cordycep path set: " + dlg.FileName);
            return true;
        }

        /// <summary>Asks where the Black Ops 4 install folder is and saves it. False if cancelled.</summary>
        void SetModToolsPath_Click(object sender, RoutedEventArgs e)
        {
            using (var dlg = new System.Windows.Forms.FolderBrowserDialog { Description = "Black Ops III folder (the one with source_data and model_export)" })
            {
                string now = ModToolsDir();
                if (now != null) dlg.SelectedPath = now;
                if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                if (!Directory.Exists(Path.Combine(dlg.SelectedPath, "source_data")))
                {
                    MessageBox.Show(this, "That folder has no source_data folder, so it isn't the Black Ops III mod tools folder.", "Black Ops III path", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                cordycepSettings.ModToolsDir = dlg.SelectedPath;
                cordycepSettings.Save();
                Status("Black Ops III path set: " + dlg.SelectedPath + " - exports skip what its GDTs already have");
            }
        }

        // The Black Ops III folder the user set (never looked up from Steam), else null
        string ModToolsDir()
        {
            string d = cordycepSettings.ModToolsDir;
            return !string.IsNullOrEmpty(d) && Directory.Exists(Path.Combine(d, "source_data")) ? d : null;
        }

        bool PickGamePath()
        {
            using (var dlg = new System.Windows.Forms.FolderBrowserDialog { Description = "Black Ops 4 install folder (the one with BlackOps4.exe)" })
            {
                if (cordycepSettings.GameDirValid) dlg.SelectedPath = cordycepSettings.GameDir;

                while (true)
                {
                    if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return false;

                    // Cordycep's init wants the install folder itself - check it looks like one
                    string dir = dlg.SelectedPath;
                    bool looksRight = File.Exists(Path.Combine(dir, "BlackOps4.exe")) || File.Exists(Path.Combine(dir, ".build.info"));
                    if (!looksRight)
                    {
                        var answer = MessageBox.Show(this, "That folder doesn't have BlackOps4.exe or .build.info in it, so it may not be the Black Ops 4 install folder.\n\nUse it anyway? (No picks again.)",
                            "Black Ops 4 path", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning);
                        if (answer == MessageBoxResult.Cancel) return false;
                        if (answer == MessageBoxResult.No) continue;
                    }

                    cordycepSettings.GameDir = dir;
                    cordycepSettings.Save();
                    Status("Black Ops 4 path set: " + dir);
                    return true;
                }
            }
        }

        /// <summary>
        /// First run (no saved settings yet), or a saved path that's gone: asks for whatever's missing. Each path is saved as
        /// soon as it's picked, so next time nothing is asked. Skipping is fine - Settings ▾ sets them later.
        /// </summary>
        void AskForMissingPaths()
        {
            bool needCordycep = !cordycepSettings.CordycepExeValid && !cordycepSettings.UseWolff;
            bool needGame = !cordycepSettings.GameDirValid;
            if (!needCordycep && !needGame) return;

            string intro = CordycepSettings.HasSavedFile
                ? "A saved path can't be found any more:\n\n"
                : "Welcome! Before loading anything, the exporter needs to know where these are on your PC:\n\n";
            if (needCordycep) intro += "  •  Cordycep.CLI.exe\n";
            if (needGame) intro += "  •  your Black Ops 4 install folder\n";
            intro += "\nThey're remembered for next time, and can be changed any time in Settings ▾.";

            if (MessageBox.Show(this, intro, "Set up paths", MessageBoxButton.OKCancel, MessageBoxImage.Information) != MessageBoxResult.OK)
            {
                Status(cordycepSettings.UseWolff ? "Path not set - use Settings ▾ to set where Black Ops 4 is." : "Paths not set - use Settings ▾ to set where Cordycep and Black Ops 4 are.");
                return;
            }

            if (needCordycep) PickCordycepPath();
            if (needGame) PickGamePath();

            if ((!cordycepSettings.CordycepExeValid && !cordycepSettings.UseWolff) || !cordycepSettings.GameDirValid)
                Status("Some paths still aren't set - use Settings ▾ to set them.");
        }

        async void Load_Click(object sender, RoutedEventArgs e)
        {
            // While a started Cordycep is loading, this button is Cancel
            if (launchCancel != null) { launchCancel.Cancel(); return; }

            SetBusy(true);
            try
            {
                if (cordycep != null) { cordycep.Dispose(); cordycep = null; }

                // With Wolff: zone images, converted first if they aren't on disk yet. Otherwise a Cordycep that's already running,
                // or start one and wait for it to load
                Process process = cordycepSettings.UseWolff ? null : CordycepLauncher.FindRunning();
                if (cordycepSettings.UseWolff)
                {
                    string problem = WolffSource.Problem(cordycepSettings);
                    if (problem != null) { Status(problem); return; }
                    launchCancel = new CancellationTokenSource();
                    LoadButton.Content = "Cancel";
                    LoadButton.IsEnabled = true;
                    var settings = cordycepSettings;
                    var token = launchCancel.Token;
                    Action<string> progress = msg => Dispatcher.BeginInvoke(new Action(() => Status(msg)));
                    cordycep = await Task.Run(() => WolffSource.Load(settings, progress, token));
                    launchCancel.Dispose();
                    launchCancel = null;
                    LoadButton.Content = "Load Black Ops 4";
                    LoadButton.IsEnabled = false; // still busy reading the pools
                    Status("Reading assets…");
                }
                else if (process != null)
                    Status("Cordycep is already running - attaching to it instead of starting another…");
                else
                {
                    if (cordycepSettings.Problem() != null && !ShowCordycepSettings()) { Status(cordycepSettings.Problem()); return; }
                    string problem = cordycepSettings.Problem();
                    if (problem != null) { Status(problem); return; }

                    launchCancel = new CancellationTokenSource();
                    LoadButton.Content = "Cancel";
                    LoadButton.IsEnabled = true;
                    var settings = cordycepSettings;
                    var token = launchCancel.Token;
                    Action<string> progress = msg => Dispatcher.BeginInvoke(new Action(() => Status(msg)));
                    process = await Task.Run(() => CordycepLauncher.StartAndWait(settings, progress, token, p => startedCordycep = p));
                    launchCancel.Dispose();
                    launchCancel = null;
                    LoadButton.Content = "Load Black Ops 4";
                    LoadButton.IsEnabled = false; // still busy reading the pools
                    var loadedNames = settings.LoadList;
                    if (settings.LoadsAllCommonFiles) loadedNames.Insert(0, "the common files");
                    Status("Cordycep has loaded " + (loadedNames.Count > 0 ? string.Join(", ", loadedNames) : "nothing") + ". Reading assets…");
                }

                if (!cordycepSettings.UseWolff)
                {
                    var attached = Cordycep.Attach(process);
                    cordycep = attached;
                    if (attached.GameId != "BLKOPS04")
                        throw new InvalidOperationException("Cordycep has \"" + attached.GameId.Trim('\0') + "\" loaded; this tool only supports Black Ops 4 (BLKOPS04).");
                }

                exporter = new Bo4AssetExporter(cordycep.Memory, dict, cordycep.Strings);
                exporter.WeaponCamoMode = cordycepSettings.WeaponCamoTable;                ApplyModelFormats(exporter);
                exporter.SetOutputRoot(OutputBox.Text.Trim()); // accuracy previews name graphs against <root>\share\raw\accuracy
                var c = cordycep; var x = exporter;
                var loaded = await Task.Run(() =>
                {
                    var list = new List<Bo4Asset>();
                    x.SetWeaponAssetHeaders(c.GetAssetHeaders(4), c.GetAssetHeaders(3), c.GetAssetHeaders(20), c.GetAssetHeaders(28)); // weapons check their model / anim pointers against these; camo tables find their gun / attachments
                    x.SetRumbleHeaders(c.GetAssetHeaders(65)); // anim notetracks name their rumbles - a weapon export brings those too
                    x.SetSoundBankHeaders(c.GetAssetHeaders((int)Bo4AssetType.Sound)); // a gun's sound aliases are looked up in every loaded bank
                    x.SetRawFileHeaders(c.GetAssetHeaders((int)Bo4AssetType.RawFile)); // the player anim scripts name weapon anim types from playeranimtypes.txt
                    // effects: captured runner names are looked up here; the runner slots this load leaves as Cordycep's placeholder
                    // are noted for Capture from game (dictionaries\bo4_fx_runner_slots.tsv)
                    var fxHeaders = c.GetAssetHeaders(33);
                    x.SetFxHeaders(fxHeaders);
                    if (!(c is WolffSource)) try { Bo4FxRunners.AddSlots(x.PlaceholderRunnerSlots(fxHeaders)); } catch (Exception) { }
                    // every asset with the fast file (zone) Cordycep loaded it from - the list's Zone column
                    var zoneOf = new Dictionary<long, string>();
                    Func<int, List<long>> headersOf = pool =>
                    {
                        var hz = c.GetAssetsWithZones(pool);
                        foreach (var kv in hz) zoneOf[kv.Key] = kv.Value;
                        return hz.Select(kv => kv.Key).ToList();
                    };
                    Func<long, string> zone = h => { string z; return zoneOf.TryGetValue(h, out z) ? z : ""; };
                    x.SetLocalizeHeaders(headersOf(16)); // localized strings (weapon names / hints, the STR list)
                    foreach (Bo4AssetType type in Enum.GetValues(typeof(Bo4AssetType)))
                    {
                        if ((int)type >= 1000) continue; // listed from other assets (fog, STR, ACCU), not a pool
                        foreach (long header in headersOf((int)type))
                        {
                            var a = x.Describe(type, header);
                            a.Zone = zone(header);
                            list.Add(a);
                        }
                    }
                    // fog lives in the lighting asset - one fog entry per map lighting asset that has any
                    foreach (long header in headersOf((int)Bo4AssetType.Lighting))
                        if (x.LitFogVolumeCount(header) > 0) { var a = x.Describe(Bo4AssetType.Fog, header); a.Zone = zone(header); list.Add(a); }
                    // collision maps live in the xmodel - one entry per model that has collision brushes / shapes
                    foreach (long header in headersOf(4))
                        if (x.HasCollmap(header)) { var a = x.Describe(Bo4AssetType.Collmap, header); a.Zone = zone(header); list.Add(a); }
                    // localized strings, one entry per BO3 .str file; the accuracy graphs the loaded weapons use - their zone
                    // column lists the zones their strings / weapons come from
                    list.AddRange(x.LocalizeAssets(zone));
                    list.AddRange(x.AccuracyAssets(list.Where(a => a.Type == Bo4AssetType.Weapon).Select(a => a.Header).ToList(), zone));
                    // share\raw files inside other assets: rumble graphs, bitfields, sound globals, sound banks' ducks / reverbs / ambients
                    list.AddRange(x.InnerFileAssets(headersOf, zone));
                    imageHashes = c.GetAssetHeaders(9).Select(h => x.ImageNameHash(h)).ToList();
                    ResolveNames(list);
                    x.PrimeAnimAliases(list); // so ASTs get alias names even when exported without their AM
                    x.ClassifyAssets(list);   // material / image sub types (File types sub categories), which material uses each image
                    return list.OrderBy(a => a.Type).ThenBy(a => a.Name.StartsWith("hash_")).ThenBy(a => a.Name).ToList();
                });

                assets = loaded;
                GameText.Text = "Black Ops 4 · " + cordycep.Description;
                // every bundle type in this load gets its own File types box (APE's script bundle categories)
                fileTypes.AddBundleTypes(BundleCounts().Keys);
                UpdateFileTypesButton();
                if (fileTypesWindow != null) fileTypesWindow.RefreshBundleTypes();
                ApplyFilter();
                Status(string.Format("Loaded {0} assets ({1} AST, {2} AM, {3} ASM, {4} BT, {5} BSM, {6} settings bundles, {7} footstep tables, {8} surface sound defs, {9} surface FX tables, {10} physics presets, {11} fonts, {12} sound banks, {13} materials).", assets.Count,
                    assets.Count(a => a.Type == Bo4AssetType.AnimSelectorTableSet), assets.Count(a => a.Type == Bo4AssetType.AnimMappingTable),
                    assets.Count(a => a.Type == Bo4AssetType.AnimStateMachine), assets.Count(a => a.Type == Bo4AssetType.BehaviorTree),
                    assets.Count(a => a.Type == Bo4AssetType.BehaviorStateMachine), assets.Count(a => a.Type == Bo4AssetType.ScriptBundle),
                    assets.Count(a => a.Type == Bo4AssetType.FootstepTable), assets.Count(a => a.Type == Bo4AssetType.SurfaceSoundDef),
                    assets.Count(a => a.Type == Bo4AssetType.SurfaceFxTable), assets.Count(a => a.Type == Bo4AssetType.PhysPreset), assets.Count(a => a.Type == Bo4AssetType.Ttf),
                    assets.Count(a => a.Type == Bo4AssetType.Sound), assets.Count(a => a.Type == Bo4AssetType.Material)));
                var wolffSource = cordycep as WolffSource;
                if (wolffSource != null && wolffSource.Problems.Count > 0)
                {
                    string failedText = (wolffSource.Problems.Count == 1 ? "1 fast file couldn't be read and isn't" : wolffSource.Problems.Count + " fast files couldn't be read and aren't") + " in the list:\n\n" + string.Join("\n", wolffSource.Problems.Take(10)) + (wolffSource.Problems.Count > 10 ? "\n…" : "");
                    MessageBox.Show(this, failedText, "Loaded, with some fast files missing", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (OperationCanceledException)
            {
                Status(cordycepSettings.UseWolff ? "Cancelled." : "Cancelled - the Cordycep it started has been closed.");
            }
            catch (Exception ex)
            {
                Status(ex.Message);
                MessageBox.Show(this, ex.Message, "Load failed", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally
            {
                if (launchCancel != null) { launchCancel.Dispose(); launchCancel = null; }
                LoadButton.Content = "Load Black Ops 4";
                SetBusy(false);
                UpdateDictText();
            }
        }

        async void Dict_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Word lists / name databases / GDTs (*.txt;*.csv;*.cdb;*.wni;*.gdt)|*.txt;*.csv;*.cdb;*.wni;*.gdt|All files|*.*", Multiselect = true };
            if (dlg.ShowDialog(this) != true) return;
            SetBusy(true);
            int added = await Task.Run(() => dlg.FileNames.Sum(f => dict.LoadFile(f)));
            if (assets.Count > 0)
            {
                var all = assets;
                await Task.Run(() => ResolveNames(all));
                if (exporter != null) { var x = exporter; var list = assets; await Task.Run(() => x.PrimeAnimAliases(list)); }
                ApplyFilter();
            }
            SetBusy(false);
            UpdateDictText();
            Status("Added " + added.ToString("N0") + " strings.");
            ShowPreview();
        }

        // Dictionary names with the AI suffixes, and material names with BO4's class folders (mc/, ei/...) in front
        void ResolveNames(List<Bo4Asset> list)
        {
            dict.ResolveWithSuffixes(list.Select(a => a.NameHash).ToList(), AssetSuffixes);
            dict.ResolveWithPrefixes(list.Where(a => a.Type == Bo4AssetType.Material).Select(a => a.NameHash).ToList(), HashDictionary.MaterialPrefixes);
            if (imageHashes != null) dict.ResolveImageSiblings(imageHashes);
            foreach (var a in list) a.Name = dict.Name(a.NameHash);
        }

        List<long> imageHashes; // every loaded image's name hash - texture names for material exports

        void Filter_Changed(object sender, RoutedEventArgs e) { if (IsLoaded) ApplyFilter(); }

        // A full name typed in the search box finds its asset even when no dictionary has it: the name (and its mc/... and
        // .ai_* forms) is hashed and matched against the assets that are still hash_xxxx, and any match is remembered
        // a search box's terms: "capacity, shotgun_pump" -> capacity / shotgun_pump (an asset matching any of them is listed)
        static string[] SearchTerms(string q)
        {
            return q.Split(',').Select(t => t.Trim()).Where(t => t.Length > 0).ToArray();
        }

        void ResolveSearchName(string q)
        {
            var terms = SearchTerms(q);
            if (terms.Length > 1) { foreach (var t in terms) ResolveSearchName(t); return; }
            if (q.Length < 3 || q.IndexOf(' ') >= 0 || q.StartsWith("hash_") || q.IndexOf(',') >= 0) return;
            var candidates = HashDictionary.Candidates(q, HashDictionary.MaterialPrefixes, AssetSuffixes);
            foreach (var a in assets)
            {
                string name;
                if (a.Name.StartsWith("hash_") && candidates.TryGetValue(a.NameHash, out name))
                {
                    dict.Add(name);
                    a.Name = name;
                }
            }
        }

        IEnumerable<Bo4Asset> Visible()
        {
            string q = SearchBox.Text.Trim();
            ResolveSearchName(q);
            return assets.Where(a => a.Type != Bo4AssetType.XAnim && a.Type != Bo4AssetType.XModel && !WeaponTypes.Contains(a.Type) && TypeShown(a) && Matches(a, q));
        }

        // The Weapons tab's types: weapons and what only weapons use (effects, rumbles, xcams, localized strings, images...
        // are used by more than weapons, so they stay on the Assets tab). Its Show box picks one, or all.
        static readonly KeyValuePair<string, Bo4AssetType[]>[] WeaponTabTypes =
        {
            new KeyValuePair<string, Bo4AssetType[]>("All", null),
            new KeyValuePair<string, Bo4AssetType[]>("Weapons", new[] { Bo4AssetType.Weapon }),
            new KeyValuePair<string, Bo4AssetType[]>("Attachments", new[] { Bo4AssetType.Attachment }),
            new KeyValuePair<string, Bo4AssetType[]>("Attachment uniques", new[] { Bo4AssetType.AttachmentUnique }),
            new KeyValuePair<string, Bo4AssetType[]>("Camo tables", new[] { Bo4AssetType.WeaponCamo }),
            new KeyValuePair<string, Bo4AssetType[]>("Tracers", new[] { Bo4AssetType.Tracer }),
            new KeyValuePair<string, Bo4AssetType[]>("Impact FX tables", new[] { Bo4AssetType.ImpactFxTable }),
            new KeyValuePair<string, Bo4AssetType[]>("Impact sound tables", new[] { Bo4AssetType.ImpactSoundsTable }),
            new KeyValuePair<string, Bo4AssetType[]>("Entity sound impacts", new[] { Bo4AssetType.EntitySoundImpacts }),
            new KeyValuePair<string, Bo4AssetType[]>("Entity FX impacts", new[] { Bo4AssetType.EntityFxImpacts }),
            new KeyValuePair<string, Bo4AssetType[]>("Tag FX", new[] { Bo4AssetType.TagFx }),
            new KeyValuePair<string, Bo4AssetType[]>("Shared weapon sounds", new[] { Bo4AssetType.SharedWeaponSounds }),
            new KeyValuePair<string, Bo4AssetType[]>("Lasers", new[] { Bo4AssetType.Laser }),
            new KeyValuePair<string, Bo4AssetType[]>("Flame tables", new[] { Bo4AssetType.FlameTable }),
            new KeyValuePair<string, Bo4AssetType[]>("Accuracy graphs", new[] { Bo4AssetType.Accuracy }),
            new KeyValuePair<string, Bo4AssetType[]>("Bullet penetration", new[] { Bo4AssetType.BulletPenetration }),
        };

        static readonly HashSet<Bo4AssetType> WeaponTypes = new HashSet<Bo4AssetType>(WeaponTabTypes.Where(w => w.Value != null).SelectMany(w => w.Value));

        // The Weapons tab's list
        IEnumerable<Bo4Asset> VisibleWeapons()
        {
            string q = WeaponSearchBox.Text.Trim();
            ResolveSearchName(q);
            var shown = WeaponTypeBox.SelectedIndex > 0 ? WeaponTabTypes[WeaponTypeBox.SelectedIndex].Value : null;
            return assets.Where(a => (shown == null ? WeaponTypes.Contains(a.Type) : shown.Contains(a.Type)) && Matches(a, q));
        }

        void WeaponTypeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            e.Handled = true;
            if (IsLoaded) ApplyFilter();
        }

        // The Models tab's list
        IEnumerable<Bo4Asset> VisibleModels()
        {
            string q = ModelSearchBox.Text.Trim();
            ResolveSearchName(q);
            return assets.Where(a => a.Type == Bo4AssetType.XModel && Matches(a, q));
        }

        // The Animations tab's list
        IEnumerable<Bo4Asset> VisibleAnims()
        {
            string q = AnimSearchBox.Text.Trim();
            ResolveSearchName(q);
            return assets.Where(a => a.Type == Bo4AssetType.XAnim && Matches(a, q));
        }

        static bool Matches(Bo4Asset a, string q)
        {
            var terms = SearchTerms(q);
            // game data also by the path it goes to, so "gamedata" finds the ones no hash list names and the player anim scripts
            return terms.Length == 0 || terms.Any(t => a.Name.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0 || a.HashText.Contains(t.ToLowerInvariant())
                || (a.IsGameData && a.GameDataPath.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0));
        }

        // The File types tick box that covers this asset
        bool TypeShown(Bo4Asset a)
        {
            if (a.Type == Bo4AssetType.FootstepTable) return fileTypes.FootTable;
            if (a.Type == Bo4AssetType.SurfaceSoundDef) return fileTypes.FootSoundDef;
            if (a.Type == Bo4AssetType.SurfaceFxTable) return fileTypes.FootFx;
            switch (a.Type)
            {
                case Bo4AssetType.AnimSelectorTableSet: return fileTypes.Ast;
                case Bo4AssetType.AnimMappingTable: return fileTypes.Am;
                case Bo4AssetType.AnimStateMachine: return fileTypes.Asm;
                case Bo4AssetType.BehaviorTree: return fileTypes.Bt;
                case Bo4AssetType.BehaviorStateMachine: return fileTypes.Bsm;
                case Bo4AssetType.PhysPreset: return fileTypes.PhysPreset;
                case Bo4AssetType.Sound: return fileTypes.Sound;
                case Bo4AssetType.Ttf: return fileTypes.Ttf;
                case Bo4AssetType.RawFile: return fileTypes.RawFile;
                case Bo4AssetType.StringTable: return fileTypes.StringTable;
                case Bo4AssetType.StructuredTable: return fileTypes.StructuredTable;
                case Bo4AssetType.Ddl: return fileTypes.Ddl;
                case Bo4AssetType.PlayerAnimation: return fileTypes.PlayerAnim;
                case Bo4AssetType.RumbleGraph: return fileTypes.RumbleGraph;
                case Bo4AssetType.AnimTree: return fileTypes.AnimTree;
                case Bo4AssetType.Bitfields: return fileTypes.Bitfields;
                case Bo4AssetType.SoundGlobals: case Bo4AssetType.SoundBankData: return fileTypes.SoundGlobals;
                case Bo4AssetType.Material: return fileTypes.MaterialShown(a.SubKind);
                case Bo4AssetType.Fx: return fileTypes.Fx;
                case Bo4AssetType.ScriptBundle: return fileTypes.BundleShown(a.BundleType); // one box per bundle type
                case Bo4AssetType.Destructible: return fileTypes.Destructibles;
                case Bo4AssetType.Beam: return fileTypes.Beam;
                case Bo4AssetType.LensFlare: return fileTypes.LensFlare;
                case Bo4AssetType.Lighting: return fileTypes.Ssi;
                case Bo4AssetType.Fog: return fileTypes.Fog;
                case Bo4AssetType.Image: return fileTypes.ImageShown(a.SubKind);
                case Bo4AssetType.LocDmgTable: return fileTypes.LocDmg;
                case Bo4AssetType.AimTable: return fileTypes.AimTable;
                case Bo4AssetType.Shellshock: return fileTypes.Shellshock;
                case Bo4AssetType.ZBarrier: return fileTypes.ZBarrier;
                case Bo4AssetType.PlayerSoundsTable: return fileTypes.PlayerSounds;
                case Bo4AssetType.PlayerFxTable: return fileTypes.PlayerFx;
                case Bo4AssetType.XModelAlias: return fileTypes.ModelAlias;
                case Bo4AssetType.Character: return fileTypes.Character;
                case Bo4AssetType.AiType: return fileTypes.AiType;
                case Bo4AssetType.Vehicle: return fileTypes.Vehicles;
                case Bo4AssetType.VehicleFxDef: return fileTypes.VehicleFx;
                case Bo4AssetType.VehicleSoundDef: return fileTypes.VehicleSound;
                case Bo4AssetType.Rumble: return fileTypes.Rumble;
                case Bo4AssetType.XCam: return fileTypes.XCam;
                case Bo4AssetType.Localize: return fileTypes.Localize;
                case Bo4AssetType.Collmap: return fileTypes.Collmap;
                default: return true;
            }
        }

        void ApplyFilter()
        {
            AssetGrid.ItemsSource = Visible().ToList();
            AnimGrid.ItemsSource = VisibleAnims().ToList();
            ModelGrid.ItemsSource = VisibleModels().ToList();
            ModelsTab.Header = "Models (" + ((System.Collections.ICollection)ModelGrid.ItemsSource).Count.ToString("N0") + ")";
            WeaponGrid.ItemsSource = VisibleWeapons().ToList();
            WeaponsTab.Header = "Weapons (" + ((System.Collections.ICollection)WeaponGrid.ItemsSource).Count.ToString("N0") + ")";
            modelNames = null; // names may have resolved since (dictionaries, search box)
            AnimsTab.Header = "Animations (" + ((System.Collections.ICollection)AnimGrid.ItemsSource).Count.ToString("N0") + ")";
            UpdateExportButtons();
        }

        void AssetGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            e.Handled = true;
            UpdateExportButtons();
            ShowPreview();
        }

        void ModelGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            e.Handled = true;
            UpdateExportButtons();
            ShowPreview(ModelGrid, ModelPreviewTitle, ModelPreviewBox, "Select a model to preview");
        }

        void WeaponGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            e.Handled = true;
            UpdateExportButtons();
            ShowPreview(WeaponGrid, WeaponPreviewTitle, WeaponPreviewBox, "Select a weapon asset to preview");
            ShowBorrows();
        }

        // ---- Weapons tab > Borrows: the guns the selected weapon takes anims / models / materials from (Bo4WeaponBorrows),
        // worked out in the background (the first one reads every loaded weapon's parts)
        int borrowRequest;

        async void ShowBorrows()
        {
            int req = ++borrowRequest;
            var w = WeaponGrid.SelectedItems.Count == 1 ? WeaponGrid.SelectedItem as Bo4Asset : null;
            BorrowTree.ItemsSource = null;
            if (w == null || w.Type != Bo4AssetType.Weapon || exporter == null) { BorrowTitle.Text = "Borrows - select a weapon"; return; }
            BorrowTitle.Text = "Borrows - working out what " + w.Name + " takes from other guns…";
            var x = exporter;
            List<Bo4AssetExporter.WeaponBorrow> list;
            // a gun counts as ported when its GDT is in the export folder (shared assets named for an unported gun are that gun's)
            string sdDir = Path.Combine(OutputBox.Text.Trim(), "source_data");
            Func<string, bool> gunPorted = g => File.Exists(Path.Combine(sdDir, g));
            try { list = await Task.Run(() => x.WeaponBorrows(w.Header, true, gunPorted)); }
            catch (Exception ex) { if (req == borrowRequest) BorrowTitle.Text = "Borrows - couldn't work it out: " + ex.Message; return; }
            if (req != borrowRequest) return;
            var kindOrder = new[] { "Animation", "Model", "Material", "Image" };
            Func<IEnumerable<Bo4AssetExporter.WeaponBorrow>, IEnumerable<Bo4AssetExporter.WeaponBorrow>> sorted = bs => bs.OrderBy(b => Array.IndexOf(kindOrder, b.Kind)).ThenBy(b => b.Name, StringComparer.OrdinalIgnoreCase);
            // one node per gun it takes assets made for that gun from (anims by their joints; models / materials / textures named for
            // a gun that isn't ported yet) - left out of the export - then everything shared
            var guns = list.Where(b => b.Borrowed).GroupBy(b => b.Owner).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
                .Select(g => new BorrowNode
                {
                    Text = g.Key + "   (" + g.Count() + " made for it)", Borrowed = true, IsExpanded = true,
                    Tip = "Made for " + g.Key + ": left out of the export, they stay missing assets",
                    Children = sorted(g).Select(b => new BorrowNode { Text = b.Kind + "   " + b.Name, Borrowed = true, Tip = "Left out of the export (a missing asset): " + b.Detail }).ToList(),
                }).ToList();
            var shared = list.Where(b => !b.Borrowed).ToList();
            if (shared.Count > 0)
                guns.Add(new BorrowNode
                {
                    Text = "Shared with other guns   (" + shared.Count + ")", Shared = true,
                    Tip = "Other guns use these too: exported once to the plain per-type GDT (t8_<type>.gdt, never the GDT box) unless a GDT already has them - one named for a ported gun goes into that gun's GDT and folder",
                    Children = sorted(shared).Select(b => new BorrowNode { Text = b.Kind + "   " + b.Name + "   - " + b.Owner, Shared = true, Tip = "Shared - exported once to the per-type GDT: " + b.Detail + " (used by " + b.Owner + ")" }).ToList(),
                });            BorrowTree.ItemsSource = guns;
            int nb = list.Count(b => b.Borrowed);
            BorrowTitle.Text = list.Count == 0 ? "Borrows - " + w.Name + " takes nothing from other guns"
                : string.Format("Borrows - {0} made for {1} other gun{2} (left out), {3} shared", nb, guns.Count(g => g.Borrowed), guns.Count(g => g.Borrowed) == 1 ? "" : "s", list.Count - nb);
        }

        void AnimGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            e.Handled = true;
            UpdateExportButtons();
            UpdateRigCoverage();
        }

        void ShowPreview()
        {
            ShowPreview(AssetGrid, PreviewTitle, PreviewBox, "Select an asset to preview");
            ShowPreview(ModelGrid, ModelPreviewTitle, ModelPreviewBox, "Select a model to preview");
            ShowPreview(WeaponGrid, WeaponPreviewTitle, WeaponPreviewBox, "Select a weapon asset to preview");
        }

        void ShowPreview(DataGrid grid, TextBlock title, TextBox box, string none)
        {
            var asset = grid.SelectedItem as Bo4Asset;
            if (asset == null || exporter == null) { title.Text = none; box.Text = ""; return; }
            title.Text = asset.FileName + "   ·   header 0x" + asset.Header.ToString("X");
            try { box.Text = exporter.Export(asset); }
            catch (Exception ex) { box.Text = "Failed to read asset: " + ex.Message; }
        }

        void AssetGrid_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (ShownGrid.SelectedItem != null) ExportSelected_Click(sender, e);
        }

        void ExportSelected_Click(object sender, RoutedEventArgs e)
        {
            if (AnimsShown) ExportAnims(AnimGrid.SelectedItems.Cast<Bo4Asset>().ToList());
            else Export(ShownGrid.SelectedItems.Cast<Bo4Asset>().ToList());
        }

        void ExportAll_Click(object sender, RoutedEventArgs e)
        {
            if (AnimsShown) ExportAnims(VisibleAnims().ToList());
            else if (ModelsShown) Export(VisibleModels().ToList());
            else if (WeaponsShown) Export(VisibleWeapons().ToList());
            else Export(Visible().ToList());
        }

        // ---- Animations tab: the animated model setup (RigPart rows) - the models the anims play on, merged / parented into
        // one skeleton that's exported as the xanim GDT's "model"
        readonly System.Collections.ObjectModel.ObservableCollection<RigPart> rig = new System.Collections.ObjectModel.ObservableCollection<RigPart>();

        // Animations: each anim against the animated model set up beside them - .xanim_bin (+ xanim GDT entry) / .seanim / .cast
        // in xanim_export\black_ops_4\<animated model>, and the animated model itself (the skeleton .xmodel_bin the entries'
        // "model" key names - no GDT entry: it's only for APE to convert the anims against)
        async void ExportAnims(List<Bo4Asset> list)
        {
            if (exporter == null || list.Count == 0) return;
            if (rigBones.Count == 0) { Status("Add the models first (add the models the animations play on, beside the list)."); return; }
            if (!cordycepSettings.AnimBin && !cordycepSettings.AnimSEAnim && !cordycepSettings.AnimCast) { Status("No animation format is ticked (Animations > Settings…)."); return; }
            string root = OutputBox.Text.Trim();
            string customGdt = CustomGdtFile(GdtBox.Text);
            if (customGdt != null && Bo4AssetExporter.IsBo3StockGdtFile(Path.Combine("source_data", customGdt)))
            {
                Status(customGdt + " is one of BO3's own GDTs - choose another name (the exporter never writes into BO3's GDTs).");
                return;
            }
            if (customGdt != null) RememberCustomGdt(customGdt);
            string name = AnimatedModelName();
            var bones = rigBones; var joints = SelectedJoints(); var conv = Conversion(); var modelBones = exportBones; bool auto = AutoJoints;
            string preview, previewAttach; PreviewModels(out preview, out previewAttach);
            var formats = AnimFormats();
            var x = exporter;
            SetBusy(true);
            ShowProgress("Exporting " + list.Count + " animation" + (list.Count == 1 ? "" : "s"));
            Action<string> progress = msg => Dispatcher.BeginInvoke(new Action(() => Status(msg)));
            Tuple<int, List<string>, string> result;
            try
            {
                result = await Task.Run(() =>
                {
                    var errors = new List<string>();
                    var set = WriteAnimSet(x, root, name, bones, conv, modelBones, list, auto, joints, formats, preview, previewAttach, errors, progress, null, ExportCancelled);
                    string summary = MergeAnimGdts(root, customGdt, set.Gdts, errors);
                    return Tuple.Create(set.Ok, errors, summary);
                });
            }
            finally { HideProgress(); }
            SetBusy(false);
            Status((exportCancelled ? "Cancelled - kept what was finished: " : "") + string.Format("Exported {0}/{1} animations ({2} joints{3}" + (conv != null ? ", through " + conv.Name : "") + ") to xanim_export\\black_ops_4\\{4}, {4}_animated_model.xmodel_bin to model_export\\black_ops_4\\{4}{5}.{6}",
                result.Item1, list.Count, auto ? "" : (joints == null ? modelBones.Count : joints.Count).ToString(), auto ? "picked per animation" : joints == null ? "" : " selected", name, result.Item3,
                result.Item2.Count > 0 ? " Problems: " + string.Join("; ", result.Item2.Take(3)) : ""));
        }

        // A weapon's anim rig, as Add weapon… sets one up: the conversion rig's own source skeleton (the arms), the gun on the
        // weapon's viewmodelTag, its view mag merged in, and the first attachment covering each joint the anims drive that
        // nothing else has - placed as the attachment uniques place them
        static List<Bo4AssetExporter.RigInput> WeaponAnimRig(Bo4AssetExporter x, long weapon, ConversionRig conv, IList<Bo4Asset> anims)
        {
            var inputs = new List<Bo4AssetExporter.RigInput> { new Bo4AssetExporter.RigInput { Model = "conversion rig", Bones = conv.SourceBones, Mode = RigPart.Root } };
            var parts = x.WeaponParts(weapon);
            if (parts.Count == 0) return inputs;
            var needed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var a in anims) try { needed.UnionWith(x.AnimBoneNames(a.Header)); } catch (Exception) { }
            var have = new HashSet<string>(conv.SourceBones.Select(b => b.Name), StringComparer.OrdinalIgnoreCase);
            foreach (var p in parts)
            {
                if (!p.IsGun && !p.Merge && !p.Joints.Any(j => needed.Contains(j) && !have.Contains(j))) continue;
                List<Bo4AssetExporter.ModelBone> bones;
                try { bones = x.ReadModelBones(p.Header); } catch (Exception) { continue; }
                have.UnionWith(p.Joints);
                inputs.Add(new Bo4AssetExporter.RigInput
                {
                    Model = p.Model, Bones = bones, Mode = p.Merge ? RigPart.Merge : RigPart.ParentTo,
                    Parent = p.IsGun ? "conversion rig" : p.ParentModel, Joint = p.Joint, Offset = p.Offset, Rotation = p.Rotation,
                });
            }
            // the dual-wield partner's gun (W+0x740) on its own viewmodelTag: one set of anims moves both hands' guns. The
            // Spectral Shield's anims are all the key's (zhield_spectral_dw); without the door (zhield_spectral_lh's
            // tag_weapon_le) in the animated model BO3 dropped its motion and the door hung still while the left arm moved
            // (2026-11-08). A left-hand gun with no viewmodelTag goes on tag_weapon_left
            long partner = x.DualWieldPartner(weapon);
            if (partner != 0)
                try
                {
                    var pg = x.WeaponParts(partner).FirstOrDefault(q => q.IsGun);
                    if (pg != null && !inputs.Any(q => q.Model == pg.Model) && !pg.Joints.All(have.Contains))
                    {
                        string joint = pg.Source.Contains("no viewmodelTag") && x.IsLeftHandWeapon(partner) ? "tag_weapon_left" : pg.Joint;
                        var bones = x.ReadModelBones(pg.Header);
                        have.UnionWith(pg.Joints);
                        inputs.Add(new Bo4AssetExporter.RigInput { Model = pg.Model, Bones = bones, Mode = RigPart.ParentTo, Parent = "conversion rig", Joint = joint, Offset = pg.Offset, Rotation = pg.Rotation });
                    }
                }
                catch (Exception) { }
            return inputs;
        }
        sealed class AnimFormatSet { public bool Bin, SEAnim, Cast; }
        AnimFormatSet AnimFormats() { return new AnimFormatSet { Bin = cordycepSettings.AnimBin, SEAnim = cordycepSettings.AnimSEAnim, Cast = cordycepSettings.AnimCast }; }

        sealed class AnimSetResult
        {
            public int Ok; public List<string> Gdts = new List<string>(), SharedGdts = new List<string>();
            /// <summary>Entries of anims written into another gun's folder (named for it), by that gun's folder / GDT name.</summary>
            public Dictionary<string, List<string>> NamedGdts = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        }

        // Anims on an animated model - the Animations tab's and a weapon's (Weapons tab > Settings > Also export its animations):
        // name\name_animated_model.xmodel_bin in model_export\black_ops_4, the anims in xanim_export\black_ops_4\name; returns
        // their xanim GDT entries (the animated model has none - it's only what APE converts the anims against)
        static AnimSetResult WriteAnimSet(Bo4AssetExporter x, string root, string name, List<Bo4AssetExporter.ModelBone> bones, ConversionRig conv,
            List<Bo4AssetExporter.ModelBone> modelBones, IList<Bo4Asset> anims, bool auto, HashSet<string> joints, AnimFormatSet formats,
            string preview, string previewAttach, List<string> errors, Action<string> progress, HashSet<long> shared = null, Func<bool> cancelled = null,
            string modelName = null, string previewParentTag = "", string previewChildTag = "", Dictionary<long, string> namedFolders = null)
        {
            var r = new AnimSetResult();
            string folder = Path.Combine("black_ops_4", name);
            string animModel = (modelName ?? name) + "_animated_model"; // its own name in the folder (a dual-wield gun's next to the base's)
            string modelRel = Path.Combine(folder, animModel + ".xmodel_bin");
            try
            {
                string modelPath = Path.Combine(root, "model_export", modelRel);
                Directory.CreateDirectory(Path.GetDirectoryName(modelPath));
                File.WriteAllBytes(modelPath, x.AnimatedModelBin(animModel, modelBones));
            }
            catch (Exception ex) { errors.Add(animModel + ": " + ex.Message); }
            int n = 0;
            foreach (var a in anims)
            {
                if (cancelled != null && cancelled()) { a.Status = "Cancelled"; a.StatusDetail = "the export was cancelled before it"; continue; }
                // a weapon's anims other weapons use too (Bo4WeaponBorrows): the default folder, not the weapon's own
                // ...and ones named for another ported gun that doesn't play them (vm_mp9_jump on smg_fastfire): that gun's folder
                // and GDT, still converted against this gun's animated model (the one that plays it)
                string namedFolder = null;
                if (namedFolders != null) namedFolders.TryGetValue(a.Header, out namedFolder);
                string animFolder = namedFolder != null ? Path.Combine("black_ops_4", namedFolder) : shared != null && shared.Contains(a.Header) ? "black_ops_4" : folder;
                string animDir = Path.Combine(root, "xanim_export", animFolder);
                Directory.CreateDirectory(animDir);
                progress(string.Format("Exporting {0}'s animations: {1} ({2}/{3})", name, a.Name, ++n, anims.Count));
                try
                {
                    var data = x.ReadAnim(a.Header, a.Name);
                    data.Name = Bo4AssetExporter.Bo3AnimEntryName(data.Name); // the BO3 name (Ray Gun Mk2 anims, BO3-named ones: _t8) - the weapon refers to the same
                    // Auto: each anim with the joints it drives (through the conversion rig), else the picked ones / all
                    var parts = auto && conv != null ? Bo4AssetExporter.AutoJoints(data, bones, conv) : joints;
                    string file = Bo4Asset.SafeFileName(data.Name);
                    var written = new List<string>();
                    if (formats.Bin)
                    {
                        File.WriteAllBytes(Path.Combine(animDir, file + ".xanim_bin"), x.XAnimBin(data, bones, parts, conv));
                        List<string> into;
                        if (namedFolder != null && !r.NamedGdts.TryGetValue(namedFolder, out into)) r.NamedGdts[namedFolder] = into = new List<string>();
                        (namedFolder != null ? r.NamedGdts[namedFolder] : animFolder == folder ? r.Gdts : r.SharedGdts).Add(Bo4AssetExporter.GdtForDisk(Bo4AssetExporter.XAnimGdt(data, Path.Combine(animFolder, file + ".xanim_bin"), modelRel, preview, previewAttach, previewParentTag, previewChildTag)));
                        written.Add(".xanim_bin");
                    }
                    if (formats.SEAnim) { File.WriteAllBytes(Path.Combine(animDir, file + ".seanim"), conv != null ? x.XAnimSEAnimBaked(data, bones, parts, conv) : x.XAnimSEAnim(data, parts)); written.Add(".seanim"); }
                    if (formats.Cast) { File.WriteAllBytes(Path.Combine(animDir, file + ".cast"), conv != null ? x.XAnimCastBaked(data, bones, parts, conv) : x.XAnimCast(data, parts)); written.Add(".cast"); }
                    var missing = Bo4AssetExporter.AnimBonesMissing(data, bones);
                    a.Status = "Exported";
                    a.StatusDetail = string.Join(", ", written) + " in xanim_export\\" + animFolder + (missing.Count > 0 ? " - not in the animated model (not exported): " + string.Join(", ", missing.Take(12)) : "");
                    r.Ok++;
                }
                catch (Exception ex) { errors.Add(a.Name + ": " + ex.Message); a.Status = "Error"; a.StatusDetail = ex.Message; }
            }
            return r;
        }

        // Writes entries into a GDT in source_data. A GDT box GDT first claims them from the per-type GDTs (a gun's own asset
        // exported earlier as shared), and the claimed models' / anims' old files the new entries don't use are removed - only
        // in the export folder.
        // entries never written (set per export): a BO3 stock entry of that type and name - BO3's is used
        static Func<string, string, bool> dropEntry;
        static readonly List<string> droppedStock = new List<string>();

        static string MergeIntoGdt(string root, string gdtPath, IEnumerable<string> texts, out int added, out int replaced, List<string> skipped = null)
        {
            var list = texts.ToList();
            if (dropEntry != null) list = list.Select(t => Bo4AssetExporter.WithoutGdtEntries(t, dropEntry, droppedStock)).ToList();
            // BO4 models / materials / images / anims / xcams named like a BO3 asset: <name>_t8, entries and references alike
            list = list.Select(Bo4AssetExporter.Bo3ClashRenamed).ToList();
            string dir = Path.GetDirectoryName(gdtPath), file = Path.GetFileName(gdtPath);
            var moved = Bo4AssetExporter.ClaimFromPerTypeGdts(dir, file, list);
            string existing = File.Exists(gdtPath) ? File.ReadAllText(gdtPath) : null;
            moved.AddRange(Bo4AssetExporter.GdtEntriesFor(existing, list)); // replaced in place: its old files too, if it moved folder
            string merged = Bo4AssetExporter.MergeGdtEntries(existing, list, Bo4AssetExporter.GdtAssetFiles(dir, file), out added, out replaced, skipped);
            if (moved.Count > 0) RemoveMovedFiles(root, moved, list);
            return merged;
        }

        // the model / anim files a claimed entry pointed at, when the new entry points elsewhere (shared folder -> the gun's)
        static void RemoveMovedFiles(string root, List<string> oldEntries, List<string> newEntries)
        {
            var rx = new System.Text.RegularExpressions.Regex("\"([^\"]+\\.(xmodel_bin|xanim_bin))\"", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            var keep = new HashSet<string>(newEntries.SelectMany(e => rx.Matches(e).Cast<System.Text.RegularExpressions.Match>()).Select(m => m.Groups[1].Value.Replace("\\\\", "\\")), StringComparer.OrdinalIgnoreCase);
            foreach (System.Text.RegularExpressions.Match m in rx.Matches(string.Join("\n", oldEntries)))
            {
                string rel = m.Groups[1].Value.Replace("\\\\", "\\");
                if (keep.Contains(rel) || Path.IsPathRooted(rel) || rel.Contains("..")) continue;
                string path = Path.Combine(root, m.Groups[2].Value.Equals("xanim_bin", StringComparison.OrdinalIgnoreCase) ? "xanim_export" : "model_export", rel);
                string folder = Path.GetDirectoryName(path), stem = Path.GetFileNameWithoutExtension(path);
                try
                {
                    // the file and its other formats (.cast / .semodel / .seanim beside it)
                    foreach (var f in Directory.Exists(folder) ? Directory.GetFiles(folder, stem + ".*") : new string[0]) File.Delete(f);
                    if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
                }
                catch (Exception) { }
            }
        }

        // the xanim entries into t8_xanims.gdt (or the GDT box's)
        static string MergeAnimGdts(string root, string customGdt, List<string> gdts, List<string> errors)
        {
            if (gdts.Count == 0) return "";
            string sourceData = Path.Combine(root, "source_data");
            Directory.CreateDirectory(sourceData);
            string gdt = customGdt ?? Bo4Asset.CombinedGdtFor(Bo4AssetType.XAnim);
            try
            {
                string gdtPath = Path.Combine(sourceData, gdt);
                int added, replaced; var skipped = new List<string>();
                File.WriteAllText(gdtPath, MergeIntoGdt(root, gdtPath, gdts, out added, out replaced, skipped));
                if (skipped.Count > 0) errors.Add(gdt + ": already in other GDTs, not written - " + string.Join(", ", skipped.Take(5)));
                return string.Format(", source_data\\{0} ({1} new, {2} replaced)", gdt, added, replaced);
            }
            catch (Exception ex) { errors.Add(gdt + ": " + ex.Message); return ""; }
        }
        // The loaded model of that name (the non-|dup copy when there are both)
        Bo4Asset FindModel(string name)
        {
            return assets.Where(a => a.Type == Bo4AssetType.XModel && string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase))
                .OrderBy(a => a.Name.Contains("|")).FirstOrDefault();
        }

        RigPart AddRigModel(string name)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0) return null;
            if (rig.Any(p => string.Equals(p.Model, name, StringComparison.OrdinalIgnoreCase))) { Status(name + " is already in the animated model."); return null; }
            var model = FindModel(name);
            var part = new RigPart { Model = model != null ? model.Name : name };
            var firstModel = rig.FirstOrDefault(); // a conversion rig's skeleton, else the first model
            if (firstModel != null) { part.Mode = RigPart.Merge; part.Parent = firstModel.Model; } // the usual case: a head into its body
            if (model == null || exporter == null) part.Info = "not loaded";
            else
            {
                try { part.Bones = exporter.ReadModelBones(model.Header); part.Info = part.Bones.Count + " bones"; }
                catch (Exception ex) { part.Info = "unreadable: " + ex.Message; }
            }
            part.PropertyChanged += (s, e) => { if (e.PropertyName == "Mode" || e.PropertyName == "Parent" || e.PropertyName == "Joint" || e.PropertyName == "Offset" || e.PropertyName == "Rotation") RefreshRig(); };
            rig.Add(part);
            RefreshRig();
            return part;
        }

        // Each part's choices: the other parts to merge into / parent to, and the joints of the one it's parented to
        void RefreshRig()
        {
            foreach (var p in rig.Where(r => !r.IsConversion))
            {
                var others = rig.Where(o => o != p).Select(o => o.Model).ToList();
                if (!others.SequenceEqual(p.ParentChoices)) p.ParentChoices = others;
                if (p.Parent != null && !others.Contains(p.Parent)) p.Parent = null;
                var parent = rig.FirstOrDefault(o => o.Model == p.Parent);
                // a conversion rig: its target joints ("t7:tag_weapon_right" - what the anims are written on), then its source ones
                var joints = p.Mode != RigPart.ParentTo || parent == null ? new List<string>()
                    : parent.IsConversion ? parent.Conversion.Joints.Select(j => parent.Conversion.Display(j.Name)).Concat(parent.Bones != null ? parent.Bones.Select(b => b.Name) : Enumerable.Empty<string>()).ToList()
                    : parent.Bones != null ? parent.Bones.Select(b => b.Name).ToList() : new List<string>();
                if (!joints.SequenceEqual(p.JointChoices)) p.JointChoices = joints;
                if (p.Joint != null && !joints.Contains(p.Joint)) p.Joint = null;
            }
            // the skeleton they make, and its joint tree
            rigNotes = new List<string>();
            rigBones = Bo4AssetExporter.BuildAnimatedModel(RigInputs(), rigNotes);
            // through a conversion rig the anims (and the animated model) are its target skeleton + what it doesn't have
            var conv = Conversion();
            exportBones = conv != null && rigBones.Count > 0 ? Bo4AssetExporter.ConvertedSkeleton(rigBones, conv) : rigBones;
            RebuildJointTree();
            UpdateRigCoverage();
        }

        List<Bo4AssetExporter.ModelBone> rigBones = new List<Bo4AssetExporter.ModelBone>();
        // the skeleton the anims are written on: rigBones, or rigBones through the conversion rig
        List<Bo4AssetExporter.ModelBone> exportBones = new List<Bo4AssetExporter.ModelBone>();

        ConversionRig Conversion() { var c = rig.FirstOrDefault(p => p.IsConversion); return c == null ? null : c.Conversion; }

        // ---- Add conversion rig ▾: the Maya scenes in conversion_rigs\ next to the exe (read without Maya)
        static string ConversionRigFolder { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "conversion_rigs"); } }

        void AddConversion_Click(object sender, RoutedEventArgs e)
        {
            ConversionMenu.Items.Clear();
            Directory.CreateDirectory(ConversionRigFolder);
            var files = Directory.GetFiles(ConversionRigFolder).Where(f => f.EndsWith(".mb", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".ma", StringComparison.OrdinalIgnoreCase)).OrderBy(f => f).ToList();
            foreach (var f in files)
            {
                string file = f;
                var item = new MenuItem { Header = Path.GetFileName(f), ToolTip = "Read " + Path.GetFileName(f) + " and convert the anims through it" };
                item.Click += async (s, a) => await AddConversionRig(file);
                ConversionMenu.Items.Add(item);
            }
            if (files.Count == 0) ConversionMenu.Items.Add(new MenuItem { Header = "No rigs in conversion_rigs yet", IsEnabled = false });
            ConversionMenu.Items.Add(new Separator());
            var open = new MenuItem { Header = "Open the conversion_rigs folder…", ToolTip = "Put a conversion rig's .mb / .ma here and it's listed" };
            open.Click += (s, a) => Process.Start("explorer.exe", "\"" + ConversionRigFolder + "\"");
            ConversionMenu.Items.Add(open);
            ConversionMenu.PlacementTarget = AddConversionButton;
            ConversionMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            ConversionMenu.IsOpen = true;
        }

        async Task AddConversionRig(string path)
        {
            Status("Reading " + Path.GetFileName(path) + "…");
            ConversionRig conv;
            try { conv = await Task.Run(() => ConversionRig.Load(path)); }
            catch (Exception ex) { Status("Couldn't read " + Path.GetFileName(path) + ": " + ex.Message); return; }
            // one conversion rig at a time
            foreach (var old in rig.Where(p => p.IsConversion).ToList()) rig.Remove(old);
            var part = new RigPart { Conversion = conv, Model = Path.GetFileName(path), Mode = RigPart.Convert, Bones = conv.SourceBones.Count > 0 ? conv.SourceBones : null,
                Info = string.Format("{0} source joints -> {1}{2}", conv.SourceBones.Count, conv.Joints.Count, conv.TargetNamespace.Length > 0 ? " " + conv.TargetNamespace + ":" : "") };
            rig.Insert(0, part);
            // the models already added go on its skeleton: a root model becomes merged into it
            foreach (var p in rig.Where(r => !r.IsConversion && r.Mode == RigPart.Root)) { p.Mode = RigPart.Merge; p.Parent = part.Model; }
            RefreshRig();
            Status("Conversion rig " + Path.GetFileName(path) + ": " + part.Info + (conv.Notes.Count > 0 ? " - " + string.Join("; ", conv.Notes) : "") + ".");
        }
        List<string> rigNotes = new List<string>();

        List<Bo4AssetExporter.RigInput> RigInputs()
        {
            // a conversion rig brings its own source skeleton (Blak's T8 viewarms): the root the other models go on. A model
            // parented to one of its target joints ("t7:tag_weapon_right") goes on the source joint of that name (which drives
            // it), or - when the source has none - straight under the target joint after conversion
            var conv = Conversion();
            if (conv != null) conv.Attach.Clear();
            return rig.Where(p => p.Bones != null).OrderBy(p => p.IsConversion ? 0 : 1).Select(p =>
            {
                string joint = p.Joint;
                if (conv != null && joint != null && conv.TargetNamespace.Length > 0 && joint.StartsWith(conv.TargetNamespace + ":"))
                {
                    joint = joint.Substring(conv.TargetNamespace.Length + 1);
                    if (!conv.SourceBones.Any(b => string.Equals(b.Name, joint, StringComparison.OrdinalIgnoreCase)))
                    {
                        foreach (var r in p.Bones.Where(b => b.Parent < 0)) conv.Attach[r.Name] = joint;
                        joint = conv.SourceBones.Count > 0 ? conv.SourceBones[0].Name : null; // on the source root until it's moved under the target joint
                    }
                }
                return new Bo4AssetExporter.RigInput { Model = p.Model, Bones = p.Bones, Mode = p.IsConversion ? RigPart.Root : p.Mode, Parent = p.Parent, Joint = joint,
                    Offset = RigPart.ParseVec(p.Offset), Rotation = RigPart.ParseVec(p.Rotation) };
            }).ToList();
        }

        // The name the anims and their animated model go under (xanim_export / model_export\black_ops_4\<name>, the model
        // <name>_animated_model): the box, else the weapon added (its BO3 weapon file name), else the first model's name
        string addedWeapon;
        string AnimatedModelName()
        {
            string n = Bo4Asset.SafeFileName((RigNameBox.Text ?? "").Trim());
            if (n.Length > 0) return n;
            if (!string.IsNullOrEmpty(addedWeapon)) return Bo4Asset.SafeFileName(addedWeapon);
            var first = rig.FirstOrDefault(p => p.Bones != null && !p.IsConversion) ?? rig.FirstOrDefault(p => p.Bones != null);
            return first == null ? "" : Bo4Asset.SafeFileName(first.Model);
        }

        void RigNameBox_TextChanged(object sender, TextChangedEventArgs e) { if (IsLoaded) UpdateRigCoverage(); }

        void PreviewModelBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!IsLoaded) return;
            cordycepSettings.AnimPreviewModel = PreviewModelBox.Text.Trim();
            cordycepSettings.Save();
            UpdateRigCoverage();
        }

        // APE's preview: previewModel = the box, else the first model (not a conversion rig - its own skeleton isn't a BO3 model);
        // previewAttachModel = the model parented to the rig / to another model (the gun)
        void PreviewModels(out string model, out string attach)
        {
            model = PreviewModelBox.Text.Trim();
            var root = rig.FirstOrDefault(p => !p.IsConversion && p.Mode == RigPart.Root);
            if (model.Length == 0 && Conversion() == null && root != null) model = root.Model;
            var att = rig.FirstOrDefault(p => !p.IsConversion && p.Mode == RigPart.ParentTo);
            attach = att != null ? att.Model : "";
        }

        // ---- the joint tree (Maya-style: click selects, Shift+click adds, Ctrl+click removes, Select hierarchy adds children)
        readonly System.Collections.ObjectModel.ObservableCollection<JointNode> jointRoots = new System.Collections.ObjectModel.ObservableCollection<JointNode>();
        readonly Dictionary<string, JointNode> jointByName = new Dictionary<string, JointNode>(StringComparer.OrdinalIgnoreCase);

        void RebuildJointTree()
        {
            var keep = new HashSet<string>(jointByName.Values.Where(n => n.IsSelected).Select(n => n.Key), StringComparer.OrdinalIgnoreCase);
            var convNow = Conversion();
            var targetNames = new HashSet<string>(convNow != null ? convNow.Joints.Select(j => j.Name) : Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            jointRoots.Clear(); jointByName.Clear();
            var nodes = exportBones.Select(b => new JointNode { Key = b.Name, Name = targetNames.Contains(b.Name) ? convNow.Display(b.Name) : b.Name, IsSelected = keep.Contains(b.Name) }).ToList();
            for (int i = 0; i < exportBones.Count; i++)
            {
                jointByName[nodes[i].Key] = nodes[i];
                int pa = exportBones[i].Parent;
                if (pa < 0) jointRoots.Add(nodes[i]);
                else { nodes[i].Parent = nodes[pa]; nodes[pa].Children.Add(nodes[i]); }
            }
            if (JointTree.ItemsSource == null) JointTree.ItemsSource = jointRoots;
            UpdateJointTitle();
        }

        // Auto: the tree shows the joints the first selected anim would be written with (through a conversion rig)
        bool AutoJoints { get { return AutoJointsBox.IsChecked == true && Conversion() != null; } }

        void AutoJoints_Click(object sender, RoutedEventArgs e) { ShowAutoJoints(); UpdateJointTitle(); }

        void ShowAutoJoints()
        {
            if (!AutoJoints || exporter == null || rigBones.Count == 0) return;
            var a = AnimGrid.SelectedItem as Bo4Asset;
            if (a == null) { foreach (var j in jointByName.Values) j.IsSelected = false; return; }
            HashSet<string> set;
            try { set = Bo4AssetExporter.AutoJoints(exporter.ReadAnim(a.Header, a.Name), rigBones, Conversion()); }
            catch (Exception) { return; }
            foreach (var j in jointByName.Values) j.IsSelected = set.Contains(j.Key);
            // open the branches holding them
            foreach (var j in jointByName.Values.Where(n => n.IsSelected)) for (var p = j.Parent; p != null; p = p.Parent) p.IsExpanded = true;
        }

        void UpdateJointTitle()
        {
            if (AutoJoints)
            {
                var a = AnimGrid.SelectedItem as Bo4Asset;
                JointTitle.Text = a == null ? "Auto: select an animation to see its joints" : "Auto: " + jointByName.Values.Count(j => j.IsSelected) + " of " + jointByName.Count + " joints for " + a.Name;
                return;
            }
            int n = jointByName.Values.Count(j => j.IsSelected);
            JointTitle.Text = jointByName.Count == 0 ? "Joints to export" : n == 0 ? "Joints to export: all " + jointByName.Count + " (none selected)" : "Joints to export: " + n + " of " + jointByName.Count;
        }

        // As Maya's outliner: click selects one joint, Shift+click the range from the last one clicked to this one (as the tree
        // shows them - collapsed branches aren't in it), Ctrl+click adds (or takes away) just that one
        JointNode jointAnchor;

        void Joint_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            var node = (sender as FrameworkElement)?.DataContext as JointNode;
            if (node == null) return;
            if (AutoJointsBox.IsChecked == true) { AutoJointsBox.IsChecked = false; Status("Joints are picked by hand now (Auto is off)."); }
            var mods = System.Windows.Input.Keyboard.Modifiers;
            bool ctrl = (mods & System.Windows.Input.ModifierKeys.Control) != 0, shift = (mods & System.Windows.Input.ModifierKeys.Shift) != 0;
            if (shift && jointAnchor != null)
            {
                var shown = VisibleJoints().ToList();
                int a = shown.IndexOf(jointAnchor), b = shown.IndexOf(node);
                if (a < 0) a = b;
                if (!ctrl) foreach (var j in jointByName.Values) j.IsSelected = false;
                for (int k = Math.Min(a, b); k <= Math.Max(a, b); k++) shown[k].IsSelected = true;
            }
            else if (ctrl) { node.IsSelected = !node.IsSelected; jointAnchor = node; }
            else { foreach (var j in jointByName.Values) j.IsSelected = false; node.IsSelected = true; jointAnchor = node; }
            UpdateJointTitle();
            e.Handled = true;
        }

        // the joints in the order the tree shows them (children of collapsed joints left out)
        IEnumerable<JointNode> VisibleJoints()
        {
            var stack = new Stack<JointNode>(jointRoots.Reverse());
            while (stack.Count > 0)
            {
                var n = stack.Pop();
                yield return n;
                if (n.IsExpanded) foreach (var c in n.Children.Reverse()) stack.Push(c);
            }
        }
        void SelectHierarchy_Click(object sender, RoutedEventArgs e)
        {
            foreach (var n in jointByName.Values.Where(j => j.IsSelected).ToList()) foreach (var d in n.Hierarchy()) d.IsSelected = true;
            UpdateJointTitle();
        }

        void ClearJoints_Click(object sender, RoutedEventArgs e) { foreach (var j in jointByName.Values) j.IsSelected = false; UpdateJointTitle(); }

        // the joints the export writes (null = all of them)
        HashSet<string> SelectedJoints()
        {
            var s = new HashSet<string>(jointByName.Values.Where(j => j.IsSelected).Select(j => j.Key), StringComparer.OrdinalIgnoreCase);
            return s.Count == 0 ? null : s;
        }

        // Under the setup: what the rig is missing - parts without a part / joint, and bones the selected anims drive that no
        // part has
        void UpdateRigCoverage()
        {
            UpdateAnimJoints();
            ShowAutoJoints(); UpdateJointTitle();
            if (rig.Count == 0) { RigCoverageText.Text = "Add the models the animations play on. The first is the root; each other one is merged into a part (same-name joints become one) or parented to one of its joints."; return; }
            var lines = new List<string>();
            int roots = rig.Count(p => p.Mode == RigPart.Root || p.IsConversion);
            if (roots != 1) lines.Add(roots == 0 ? "No part is the root." : rig.Any(p => p.IsConversion) ? "The conversion rig's own skeleton is the root - set the other models to Parent to (a gun: its tag_weapon_right) or Merge into it." : "Only one part can be the root (" + roots + " are).");
            foreach (var p in rig.Where(p => !p.IsConversion && p.Mode != RigPart.Root && (p.Parent == null || (p.Mode == RigPart.ParentTo && p.Joint == null))))
                lines.Add(p.Model + ": choose " + (p.Parent == null ? "the part it goes " + (p.Mode == RigPart.Merge ? "into" : "under") : "the joint it goes under") + ".");
            // a merge joins at the joints both models have, wherever they start (a head whose skeleton only goes down to j_head
            // joins at j_head); its own joints hang off their parents, so they follow the shared joint they're under
            foreach (var p in rig.Where(p => p.Mode == RigPart.Merge && p.Bones != null))
            {
                var into = rig.FirstOrDefault(o => o.Model == p.Parent);
                if (into == null || into.Bones == null) continue;
                var intoNames = new HashSet<string>(into.Bones.Select(b => b.Name), StringComparer.OrdinalIgnoreCase);
                var shared = p.Bones.Where(b => intoNames.Contains(b.Name)).ToList();
                if (shared.Count == 0) { lines.Add(p.Model + " shares no joints with " + into.Model + " - it can't merge; parent it to a joint instead."); continue; }
                // where it joins: the shared joints with no shared joint above them
                Func<Bo4AssetExporter.ModelBone, bool> sharedAbove = b => { for (int i = b.Parent; i >= 0; i = p.Bones[i].Parent) if (intoNames.Contains(p.Bones[i].Name)) return true; return false; };
                var joins = shared.Where(b => !sharedAbove(b)).Select(b => b.Name).ToList();
                // its own joints with no shared joint above them would have nothing to hang off
                var loose = p.Bones.Where(b => !intoNames.Contains(b.Name) && !sharedAbove(b)).Select(b => b.Name).ToList();
                lines.Add(string.Format("{0} merges into {1} at {2}; {3} shared joints, {4} of its own added.", p.Model, into.Model, string.Join(", ", joins), shared.Count, p.Bones.Count - shared.Count)
                    + (loose.Count > 0 ? " Not under a shared joint (added under the root): " + string.Join(", ", loose.Take(10)) + (loose.Count > 10 ? "…" : "") : ""));
            }
            var joints = new HashSet<string>(rigBones.Select(b => b.Name), StringComparer.OrdinalIgnoreCase);
            lines.Add(string.Format("The animated model {0}: {1} joints ({2} cosmetic) from {3} models.", AnimatedModelName(), rigBones.Count, rigBones.Count(b => b.Cosmetic), rig.Count(p => p.Bones != null)));
            lines.AddRange(rigNotes);
            string pm, pa; PreviewModels(out pm, out pa);
            lines.Add(pm.Length == 0 ? "APE preview: none set" + (Conversion() != null ? " - through a conversion rig, name a BO3 model weighted to its target joints in Preview on (e.g. c_t7_mp_warrior_viewarms1)." : ".")
                : "APE preview: " + pm + (pa.Length > 0 ? " with " + pa + " attached." : "."));
            var conv = Conversion();
            if (conv != null && rigBones.Count > 0)
            {
                var need = Bo4AssetExporter.ConversionSourcesMissing(rigBones, conv);
                lines.Add(string.Format("Through {0}: written on {1} joints - its {2} plus {3} of the models' own it doesn't have (under its joint of their parent's name).", rig.First(p => p.IsConversion).Model, exportBones.Count, conv.Joints.Count, exportBones.Count - conv.Joints.Count)
                    + (need.Count > 0 ? " The rig drives joints the models don't have (they keep its rest): " + string.Join(", ", need.Take(12)) + (need.Count > 12 ? "…" : "") : ""));
            }

            var anims = AnimGrid.SelectedItems.Cast<Bo4Asset>().Take(200).ToList();
            if (anims.Count > 0 && exporter != null)
            {
                var animBones = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var a in anims) { try { animBones.UnionWith(exporter.AnimBoneNames(a.Header)); } catch (Exception) { } }
                var missing = animBones.Where(b => !joints.Contains(b)).OrderBy(b => b).ToList();
                string which = anims.Count == 1 ? anims[0].Name : anims.Count + " selected animations";
                lines.Add(missing.Count == 0 ? string.Format("All {0} bones {1} drives are in it.", animBones.Count, which)
                    : string.Format("{0} of the {1} bones {2} drives aren't in it: {3}", missing.Count, animBones.Count, which, string.Join(", ", missing.Take(40)) + (missing.Count > 40 ? "…" : "")));
            }
            RigCoverageText.Text = string.Join("\n", lines);
        }

        // Joints > Animation: the joints the selected anims drive, in their order; red when no model in the rig has one (the
        // models' own skeletons and a conversion rig's source skeleton - what the anims play on)
        void UpdateAnimJoints()
        {
            var anims = AnimGrid.SelectedItems.Cast<Bo4Asset>().Take(200).ToList();
            if (anims.Count == 0 || exporter == null) { AnimJointList.ItemsSource = null; AnimJointTitle.Text = "Select animations to see the joints they drive"; return; }
            var have = new HashSet<string>(rigBones.Select(b => b.Name), StringComparer.OrdinalIgnoreCase);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var list = new List<AnimJoint>();
            foreach (var a in anims)
            {
                try { foreach (var n in exporter.AnimBoneNames(a.Header)) if (seen.Add(n)) list.Add(new AnimJoint { Name = n, Missing = !have.Contains(n) }); }
                catch (Exception) { }
            }
            // missing ones first, so a model still to add stands out
            AnimJointList.ItemsSource = list.OrderBy(j => j.Missing ? 0 : 1).ToList();
            int missing = list.Count(j => j.Missing);
            string which = anims.Count == 1 ? anims[0].Name : anims.Count + " animations";
            AnimJointTitle.Text = list.Count + " joints " + which + " drives" + (rigBones.Count == 0 ? " - no models set up yet" : missing == 0 ? " - all in the rig" : " - " + missing + " not in the rig (red)");
            AnimJointsTab.Header = missing > 0 && rigBones.Count > 0 ? "Animation (" + missing + " missing)" : "Animation";
        }
        // ---- Add weapon…: a weapon's gun + attachment models, placed as BO4 places them (by pointer - hashed names don't matter)
        void AddWeapon_Click(object sender, RoutedEventArgs e)
        {
            if (exporter == null) { Status("Load Black Ops 4 first."); return; }
            var anims = AnimGrid.SelectedItems.Cast<Bo4Asset>().Take(50).ToList();
            var x = exporter;
            var suggested = new List<long>();
            foreach (var a in anims) foreach (long w in x.WeaponsUsingAnim(a.Header)) if (!suggested.Contains(w)) suggested.Add(w);
            // the joints the anims drive that the rig set up so far lacks
            var have = new HashSet<string>(rigBones.Select(b => b.Name), StringComparer.OrdinalIgnoreCase);
            var needed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var a in anims) try { foreach (var n in x.AnimBoneNames(a.Header)) if (!have.Contains(n)) needed.Add(n); } catch (Exception) { }
            WeaponPartsWindow win = null;
            win = new WeaponPartsWindow(x, suggested, needed, rows => { if (win.WeaponName != null) addedWeapon = Bo4AssetExporter.WeaponFolderName(win.WeaponName); AddWeaponParts(rows); }) { Owner = this };
            win.Show();
        }

        void AddWeaponParts(List<WeaponPartsWindow.Row> rows)
        {
            var conv = rig.FirstOrDefault(p => p.IsConversion);
            var root = rig.FirstOrDefault(p => !p.IsConversion && p.Mode == RigPart.Root);
            int added = 0;
            foreach (var r in rows)
            {
                var wp = r.Part;
                var part = rig.FirstOrDefault(p => string.Equals(p.Model, wp.Model, StringComparison.OrdinalIgnoreCase)) ?? AddRigModel(wp.Model);
                if (part == null) continue;
                added++;
                string parent = wp.IsGun ? (conv != null ? conv.Model : root != null && root != part ? root.Model : null) : wp.ParentModel;
                if (parent == null) { part.Mode = RigPart.Root; continue; } // a gun on its own: the root
                if (!rig.Any(p => p.Model == parent)) { Status(wp.Model + ": " + parent + " isn't in the animated model - set its part by hand."); continue; }
                if (wp.Merge) { part.Mode = RigPart.Merge; part.Parent = parent; part.Info = "From " + wp.Source; continue; }
                part.Mode = RigPart.ParentTo;
                part.Parent = parent;
                // through a conversion rig the gun goes on the rig's target joint (t7:tag_weapon_right)
                part.Joint = wp.IsGun && conv != null ? conv.Conversion.Display(wp.Joint) : wp.Joint;
                part.Offset = r.Offset;
                part.Rotation = r.Rotation;
                part.Info = "From " + wp.Source;
            }
            RefreshRig();
            Status("Added " + added + " weapon part(s), placed as BO4 places them - see each row's Offset / Rotation (hover a model for where it came from).");
        }
        // Add model: the highlighted search result, else what's typed
        void AddRigModel_Click(object sender, RoutedEventArgs e)
        {
            string pick = RigModelPopup.IsOpen && RigModelList.SelectedItem != null ? (string)RigModelList.SelectedItem : RigModelBox.Text;
            AddRigModel(pick);
            RigModelPopup.IsOpen = false;
            RigModelBox.Clear();
        }

        // The model search: every loaded model's name (once per load / dictionary change), filtered as it's typed - names
        // starting with the text first
        List<string> modelNames;
        List<Bo4Asset> modelNamesOf;

        void RigModelBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            string q = RigModelBox.Text.Trim();
            if (q.Length == 0) { RigModelPopup.IsOpen = false; return; }
            if (modelNamesOf != assets || modelNames == null)
            {
                modelNames = assets.Where(a => a.Type == Bo4AssetType.XModel).Select(a => a.Name).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
                modelNamesOf = assets;
            }
            var hits = modelNames.Where(n => n.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderBy(n => n.StartsWith(q, StringComparison.OrdinalIgnoreCase) ? 0 : 1).Take(300).ToList();
            RigModelList.ItemsSource = hits;
            if (hits.Count > 0) RigModelList.SelectedIndex = 0;
            RigModelPopup.IsOpen = hits.Count > 0;
        }

        void RigModelBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            int n = RigModelList.Items.Count;
            switch (e.Key)
            {
                case System.Windows.Input.Key.Enter: AddRigModel_Click(sender, e); e.Handled = true; break;
                case System.Windows.Input.Key.Escape: RigModelPopup.IsOpen = false; e.Handled = true; break;
                case System.Windows.Input.Key.Down:
                case System.Windows.Input.Key.Up:
                    if (!RigModelPopup.IsOpen || n == 0) return;
                    RigModelList.SelectedIndex = Math.Max(0, Math.Min(n - 1, RigModelList.SelectedIndex + (e.Key == System.Windows.Input.Key.Down ? 1 : -1)));
                    RigModelList.ScrollIntoView(RigModelList.SelectedItem);
                    e.Handled = true;
                    break;
            }
        }

        void RigModelList_PreviewMouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            var item = ItemsControl.ContainerFromElement(RigModelList, e.OriginalSource as DependencyObject) as ListBoxItem;
            if (item == null) return; // the scroll bar
            RigModelList.SelectedItem = item.Content;
            AddRigModel_Click(sender, e);
            e.Handled = true;
        }

        void RemoveRigModel_Click(object sender, RoutedEventArgs e)
        {
            var p = RigGrid.SelectedItem as RigPart;
            if (p == null) return;
            rig.Remove(p);
            var firstLeft = rig.FirstOrDefault(o => !o.IsConversion);
            if (firstLeft != null && !rig.Any(o => o.Mode == RigPart.Root && !o.IsConversion)) firstLeft.Mode = RigPart.Root;
            RefreshRig();
        }

        void ClearRig_Click(object sender, RoutedEventArgs e) { rig.Clear(); addedWeapon = null; RefreshRig(); }

        void RigGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (e.Source != RigGrid) return; // a row's dropdown
            e.Handled = true;
            RemoveRigModelButton.IsEnabled = RigGrid.SelectedItem != null;
        }

        // Assets tab, right-click > Add to animated model
        void AddToRig_Click(object sender, RoutedEventArgs e)
        {
            var models = ShownGrid.SelectedItems.Cast<Bo4Asset>().Where(a => a.Type == Bo4AssetType.XModel).ToList();
            if (models.Count == 0) { Status("Select models (XMODEL) to add them to the animated model."); return; }
            foreach (var m in models) AddRigModel(m.Name);
            Status("Added " + string.Join(", ", models.Select(m => m.Name)) + " to the animated model (Animations tab).");
        }

        // The selection plus what it uses, by the ticked "also export what it uses" rules (File types): each added asset is
        // looked at in turn, so a weapon pulls its effects, they their materials, those their images - only loaded assets
        // shared (optional, filled in): assets a weapon export shares with other guns - anything they add is shared too, and a
        // shared one already in a GDT (exported) isn't added again; knownShared: the borrow check's shared assets
        static List<Bo4Asset> WithIncluded(Bo4AssetExporter x, List<Bo4Asset> list, List<Bo4Asset> allAssets, List<Bo4AssetExporter.IncludeRule> rules, Action<string> progress,
            ICollection<long> exclude = null, HashSet<long> shared = null, ICollection<long> knownShared = null, Func<Bo4Asset, string, bool> exported = null, int[] skippedShared = null,
            Dictionary<long, string> sharedGdt = null, Func<Bo4Asset, bool> alreadyPorted = null, int[] skippedPorted = null, Dictionary<long, string> ownerGdt = null,
            HashSet<long> fxPulled = null)
        {
            var byHeader = new Dictionary<long, Bo4Asset>();
            foreach (var a in allAssets) if (!byHeader.ContainsKey(a.Header)) byHeader[a.Header] = a;
            // a collision map shares its model's header: rules with a Target type look the entry up by type + header
            var byTypeHeader = new Dictionary<Tuple<Bo4AssetType, long>, Bo4Asset>();
            foreach (var a in allAssets) { var k = Tuple.Create(a.Type, a.Header); if (!byTypeHeader.ContainsKey(k)) byTypeHeader[k] = a; }
            var result = new List<Bo4Asset>(list);
            var seen = new HashSet<long>(list.Select(a => a.Header));
            if (exclude != null) seen.UnionWith(exclude); // other guns' / shared assets a weapon reaches: never added
            var seenTyped = new HashSet<Tuple<Bo4AssetType, long>>(list.Select(a => Tuple.Create(a.Type, a.Header)));
            progress("Finding what the selection uses...");
            for (int i = 0; i < result.Count; i++)
            {
                var a = result[i];
                foreach (var rule in rules)
                {
                    if (!rule.Owners.Contains(a.Type)) continue;
                    foreach (long p in x.IncludedPointers(a, rule))
                    {
                        Bo4Asset used;
                        bool sh = shared != null && (shared.Contains(a.Header) || (knownShared != null && knownShared.Contains(p)));
                        if (rule.Target.HasValue)
                        {
                            var k = Tuple.Create(rule.Target.Value, p);
                            if (!seenTyped.Add(k) || !byTypeHeader.TryGetValue(k, out used)) continue;
                        }
                        else if (!seen.Add(p) || !byHeader.TryGetValue(p, out used)) continue;
                        // exported(asset, the GDT it would go into): a shared asset already in a GDT isn't exported again - except
                        // into a gun's GDT by its name (it moves there from the exporter's per-type / model GDTs)
                        string into = null;
                        if (sh && sharedGdt != null && !sharedGdt.TryGetValue(used.Header, out into)) sharedGdt.TryGetValue(a.Header, out into);
                        if (sh && exported != null && exported(used, into)) { if (skippedShared != null) skippedShared[0]++; continue; }
                        // already ported in the mod tools (the user's / a community GDT): referenced, not exported again
                        if (alreadyPorted != null && alreadyPorted(used)) { if (skippedPorted != null) skippedPorted[0]++; continue; }
                        result.Add(used);
                        // the models effects spawn, and what those models use, go to t8_gfx.gdt (user, 2026-11-02)
                        if (fxPulled != null && (rule.Key == "fx.models" || fxPulled.Contains(a.Header)
                            && (used.Type == Bo4AssetType.XModel || used.Type == Bo4AssetType.Material || used.Type == Bo4AssetType.Image))) fxPulled.Add(used.Header);
                        if (sh) shared.Add(used.Header);
                        string g; // a shared model's materials / images go in its GDT with it
                        if (sh && sharedGdt != null && sharedGdt.TryGetValue(a.Header, out g) && !sharedGdt.ContainsKey(used.Header)) sharedGdt[used.Header] = g;
                        // what a gun's own asset pulls in goes in that gun's GDT with it
                        else if (!sh && ownerGdt != null && ownerGdt.TryGetValue(a.Header, out g) && !ownerGdt.ContainsKey(used.Header)) ownerGdt[used.Header] = g;
                    }
                }
            }
            return result;
        }

        async void Export(List<Bo4Asset> list)
        {
            if (list.Count == 0 || exporter == null) return;
            string root = OutputBox.Text.Trim();
            SetBusy(true);
            var x = exporter;
            bool raw = cordycepSettings.ExportRaw;
            bool shaderDump = cordycepSettings.ExportShaders;
            bool deriveWeapons = cordycepSettings.DeriveWeapons;
            // pixels are read only for exported images, and (into a scratch folder, not exported) for effect materials'
            // finishing pass - which needs the Black Ops 4 folder for streamed images
            bool canDecode = cordycepSettings.GameDirValid;
            var allAssets = assets;
            string gameDir = cordycepSettings.GameDir;
            Action<string> progress = msg => Dispatcher.BeginInvoke(new Action(() => Status(msg)));
            int texOk = 0, texWanted = 0; var texErrors = new List<string>(); string fxMaterialSummary = "";
            int sndOk = 0, sndWanted = 0, sndKept = 0; bool exportSounds = cordycepSettings.ExportSounds;
            bool exportBo3Matches = cordycepSettings.ExportBo3Matches;
            // the GDT box: every GDT entry this export writes goes into that one GDT (an asset it already has is replaced);
            // empty, each type's own combined GDT (t8_materials.gdt, t8_xmodels.gdt...)
            string customGdt = CustomGdtFile(GdtBox.Text);
            if (customGdt != null && Bo4AssetExporter.IsBo3StockGdtFile(Path.Combine("source_data", customGdt)))
            {
                Status(customGdt + " is one of BO3's own GDTs - choose another name (the exporter never writes into BO3's GDTs).");
                SetBusy(false);
                return;
            }
            if (customGdt != null) RememberCustomGdt(customGdt);
            Func<string, string> gdtFor = defaultGdt => customGdt ?? defaultGdt;
            // a weapon export's shared assets (other guns use them too) go to the plain per-type GDT, never the GDT box
            var sharedExport = new HashSet<long>();
            // ...and a shared model goes to its own GDT (attach_t8_optic_acog.gdt, named as its folder) with what only it brings
            var sharedGdt = new Dictionary<long, string>();
            // ...except a shared one named for a gun: that gun's GDT (wpn_t8_smg_mp9.gdt - a gun GDT, not a model GDT)
            var namedGdts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // ...and what a gun owns (its weapons, models, anims, camo tables and what they pull in) goes to its gun's GDT: the
            // GDT box when set, else the gun's own (wpn_t8_smg_capacity.gdt - its folder's name)
            var ownerGdt = new Dictionary<long, string>();
            // ...and the models effects spawn (shell casings, debris) with their materials / textures go to t8_gfx.gdt
            var fxPulled = new HashSet<long>();
            Func<Bo4Asset, string, string> gdtForAsset = (a, defaultGdt) =>
            {
                string g;
                if (fxPulled.Contains(a.Header)) return Bo4AssetExporter.FxMaterialGdtName;
                // effect materials and their textures: always t8_gfx.gdt, never the GDT box (the user's call, 2026-10-31) - lens
                // flares' textures too: effects' lights use them, and one can be an effect material's as well (2026-11-02:
                // fxt8_light_incandescent_hot, gfx8_light_incandescent_hot_em's colour map, went to the AR's GDT)
                if (defaultGdt == Bo4AssetExporter.FxMaterialGdtName || (a.Type == Bo4AssetType.Image && (a.SubKind == Bo4AssetExporter.SubImageEffect || a.SubKind == Bo4AssetExporter.SubImageLensFlare))) return Bo4AssetExporter.FxMaterialGdtName;
                // tracers, impact / entity tables, rumbles, shared weapon sounds, surface sound defs / FX tables: always their own
                // t8_ GDT (t8_tracers.gdt...), never a weapon's (2026-11-02)
                if (Bo4AssetExporter.InSharedGdt(a)) return defaultGdt;
                if (sharedGdt.TryGetValue(a.Header, out g)) return g;
                if (sharedExport.Contains(a.Header)) return defaultGdt;
                return ownerGdt.TryGetValue(a.Header, out g) ? g : gdtFor(defaultGdt);
            };
            // the stock GDT holding BO3's entry of that type / name, when it's in this export folder (a second entry: gdtDB "Duplicate asset")
            // any GDT entry (physpreset, surface FX table, surface sound def...) BO3's stock GDTs already define is left out -
            // BO3's is used; Settings > Also export assets identical to BO3's writes it unless BO3's entry is in this export folder
            lock (droppedStock) droppedStock.Clear();
            lock (Bo4AssetExporter.ClaimedFrom) Bo4AssetExporter.ClaimedFrom.Clear();
            // an export folder from before the t8_ names: its bo4_*.gdt move to their t8_ names first
            List<string> migrated;
            try { migrated = Bo4AssetExporter.MigrateLegacyGdts(Path.Combine(root, "source_data")); } catch (Exception) { migrated = new List<string>(); }
            lock (x.BlankedFx) x.BlankedFx.Clear();
            lock (x.SoftLightBakes) x.SoftLightBakes.Clear();
            bool writeBo3Matches = cordycepSettings.ExportBo3Matches;
            dropEntry = (name, gdf) =>
            {
                if (gdf == null || !Bo4AssetExporter.IsBo3StockEntry(gdf, name)) return false;
                if (!writeBo3Matches) return true;
                string rel = Bo4AssetExporter.Bo3StockEntryFile(gdf, name);
                return rel != null && File.Exists(Path.Combine(root, rel));
            };
            Func<string, string, string> stockClash = (gdf, name) =>
            {
                string rel = Bo4AssetExporter.Bo3StockEntryFile(gdf, name);
                return rel != null && File.Exists(Path.Combine(root, rel)) ? rel : null;
            };
            var includeRules = Bo4AssetExporter.IncludeRules.Where(r => cordycepSettings.Includes.Contains(r.Key)).ToList();
            int picked = list.Count;
            string modTools = cordycepSettings.CheckModTools ? ModToolsDir() : null; // Settings > Skip what's already in my BO3 GDTs (off by default)
            // the export folder may be the mod tools folder itself: its own GDTs are the exporter's (claimed, replaced), not "ported"
            if (modTools != null && Path.GetFullPath(modTools).TrimEnd('\\').Equals(Path.GetFullPath(root).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) modTools = null;
            int inModTools = 0;
            // Weapons tab > Settings > Also export its models / animations (through the chosen conversion rig)
            bool weaponModels = cordycepSettings.WeaponModels, weaponAnims = cordycepSettings.WeaponAnims;
            string weaponRig = string.IsNullOrEmpty(cordycepSettings.WeaponConversionRig) ? null : Path.Combine(ConversionRigFolder, cordycepSettings.WeaponConversionRig);
            var animFormats = AnimFormats();
            string previewArms = string.IsNullOrWhiteSpace(cordycepSettings.AnimPreviewModel) ? "c_t7_mp_warrior_viewarms1" : cordycepSettings.AnimPreviewModel.Trim();
            string weaponAnimSummary = "", borrowSummary = "", weaponSoundSummary = "";
            bool weaponSounds = cordycepSettings.WeaponSounds, combinedAliases = cordycepSettings.CombinedSoundAliases;
            lock (x.LiveFilledFx) x.LiveFilledFx.Clear();
            lock (x.LiveOnlyRunners) x.LiveOnlyRunners.Clear();
            ShowProgress("Exporting " + list.Count + " asset" + (list.Count == 1 ? "" : "s") + (list.Any(a => a.Type == Bo4AssetType.Weapon) ? " (+ what the weapons use)" : ""));
            Tuple<int, List<string>> result;
            try
            {
            result = await Task.Run(() =>
            {
                int ok = 0; var errors = new List<string>();
                // a weapon's models into black_ops_4\<weapon file name> (each model otherwise gets its own folder). Made for another
                // gun: left out. Shared with other guns: exported once, to its own folder + the per-type GDT (research\weapon_export_decisions.md)
                Bo4AssetExporter.ModelFolderOverride.Clear();
                try { x.BuildModelPairs(); } catch (Exception ex) { errors.Add("view / world model pairs: " + ex.Message); } // hashed view + world models share a folder
                var weaponsHere = list.Where(a => a.Type == Bo4AssetType.Weapon).ToList();
                // weapons on the same gun (smg_capacity_t8_zm + _upgraded_zm) share one folder - the shortest name's - and
                // their anims are exported once
                var gunOf = new Dictionary<long, long>(); var gunName = new Dictionary<long, string>();
                foreach (var w in weaponsHere)
                {
                    long g = w.Header;
                    try { var ps = x.WeaponParts(w.Header); if (ps.Count > 0) { g = ps[0].Header; gunName[g] = ps[0].Model; } } catch (Exception) { }
                    gunOf[w.Header] = g;
                }
                // the folder (and animated model): the gun's model name without _view / _world (wpn_t8_smg_capacity_view ->
                // wpn_t8_smg_capacity, as the other models' folders), else (hashed) the weapon's name - the GDT box or not (2026-11-02)
                Func<long, IEnumerable<Bo4Asset>, string> gunFolderName = (g, ws) =>
                {
                    string gn; string stem = gunName.TryGetValue(g, out gn) && !gn.StartsWith("hash_") ? Bo4AssetExporter.ViewWorldStem(gn) ?? gn : null;
                    return stem ?? Bo4AssetExporter.WeaponFolderName(ws.Select(w => w.Name).OrderBy(n => n.Length).ThenBy(n => n, StringComparer.Ordinal).First());
                };
                // each gun model's own name (its animated model's), and the folder: that name without a dual-wield / left-hand
                // _dw / _lh - the dual-wield Saug's wpn_t8_smg_handling_dw_view shares wpn_t8_smg_handling's folder and GDT (user, 2026-11-03)
                var gunStemOf = weaponsHere.GroupBy(w => gunOf[w.Header]).ToDictionary(g => g.Key, g => Bo4Asset.SafeFileName(gunFolderName(g.Key, g)));
                var folderOf = gunStemOf.ToDictionary(kv => kv.Key, kv => System.Text.RegularExpressions.Regex.Replace(kv.Value, "_(dw|lh)$", ""));
                // variants of one weapon (same base weapon, W+0x70) share their family's folder and GDT - its first named gun's,
                // over every loaded member, so each level exported on its own lands in the same place: hero_scepter_lv1..3 ->
                // wpn_t8_zm_melee_staff_ra_lvl1 (user, 2026-11-04)
                foreach (var w in weaponsHere)
                {
                    string ff = null;
                    try { ff = x.WeaponFamilyFolder(w.Header); } catch (Exception) { }
                    if (!string.IsNullOrEmpty(ff)) folderOf[gunOf[w.Header]] = Bo4Asset.SafeFileName(ff);
                }
                // a weapon whose base weapon (W+0x70) is in this export shares the base's folder and GDT even on its own gun model:
                // ray_gun_upgraded_zm (wpn_t8_zm_raygun_upg_view) -> ray_gun_zm's wpn_t8_zm_raygun (user, 2026-11-03)
                var baseGun = new Dictionary<long, long>();
                {
                    var gunByRef = new Dictionary<string, long>();
                    foreach (var w in weaponsHere) { string r = Bo4AssetExporter.WeaponFolderName(w.Name); if (!gunByRef.ContainsKey(r)) gunByRef[r] = gunOf[w.Header]; }
                    foreach (var w in weaponsHere)
                    {
                        long bg; string br = x.WeaponBaseRef(w.Header);
                        if (br.Length > 0 && gunByRef.TryGetValue(br, out bg) && bg != gunOf[w.Header] && !baseGun.ContainsKey(gunOf[w.Header])) baseGun[gunOf[w.Header]] = bg;
                    }
                    foreach (var g in baseGun.Keys.ToList())
                    {
                        long r = g; var seen = new HashSet<long> { g };
                        while (baseGun.ContainsKey(r) && seen.Add(baseGun[r])) r = baseGun[r]; // chains (upgraded -> plain -> base)
                        folderOf[g] = folderOf[r];
                    }
                }
                // a dual-wield left hand (BO4 inventory DWLEFTHAND) shares its other half's folder and GDT, by the weapons' own link
                // (W+0x740), not their models' names: the Spectral Shield's door (zhield_spectral_lh_zm on
                // wpn_t8_zm_esc_shield_door_view) is the key-hand zhield_spectral_dw_zm's gun (user, 2026-11-08)
                foreach (var w in weaponsHere)
                {
                    if (!x.IsLeftHandWeapon(w.Header)) continue;
                    long partner = x.DualWieldPartner(w.Header);
                    if (partner == 0) continue;
                    string pf = null;
                    long pg;
                    if (gunOf.TryGetValue(partner, out pg)) pf = folderOf[pg];
                    else
                    {
                        try { pf = x.WeaponFamilyFolder(partner); } catch (Exception) { }
                        if (string.IsNullOrEmpty(pf))
                            try { var ps = x.WeaponParts(partner); if (ps.Count > 0 && !ps[0].Model.StartsWith("hash_")) pf = System.Text.RegularExpressions.Regex.Replace(Bo4AssetExporter.ViewWorldStem(ps[0].Model) ?? ps[0].Model, "_(dw|lh)$", ""); } catch (Exception) { }
                    }
                    if (!string.IsNullOrEmpty(pf)) folderOf[gunOf[w.Header]] = Bo4Asset.SafeFileName(pf);
                }
                // the gun's GDT: the GDT box, else <folder>.gdt - a GDT box GDT like any other (claims, replaces in place)
                var gunGdtOf = folderOf.ToDictionary(kv => kv.Key, kv => customGdt ?? kv.Value + ".gdt");
                foreach (var w in weaponsHere) ownerGdt[w.Header] = gunGdtOf[gunOf[w.Header]];
                if (customGdt == null)
                    foreach (var g in gunGdtOf.Values.Distinct().ToList())
                    {
                        if (Bo4AssetExporter.IsBo3StockGdtFile(Path.Combine("source_data", g))) { errors.Add(g + " is one of BO3's own GDTs - its weapons go to the per-type GDTs"); foreach (var k in ownerGdt.Where(kv => kv.Value == g).Select(kv => kv.Key).ToList()) ownerGdt.Remove(k); continue; }
                        Dispatcher.Invoke(new Action(() => RememberCustomGdt(g)));
                    }
                var borrows = new Dictionary<long, List<Bo4AssetExporter.WeaponBorrow>>();
                var picked0 = new HashSet<long>(list.Select(a => a.Header)); // picked by hand: always exported
                int modelsLeftOut = 0, sharedSkipped = 0, namedShared = 0;
                // a shared asset is exported once: not when a GDT in this export folder's source_data already has it
                Dictionary<string, List<string>> inGdts = null; // entry name -> the GDT files defining it
                Func<Bo4Asset, Func<string, bool>, bool> inGdtWhere = (a, counts) =>
                {
                    if (inGdts == null)
                    {
                        inGdts = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                        string sd = Path.Combine(root, "source_data");
                        if (Directory.Exists(sd))
                            foreach (var f in Directory.GetFiles(sd, "*.gdt"))
                                try
                                {
                                    foreach (var en in Bo4AssetExporter.GdtEntryNames(File.ReadAllText(f)))
                                    {
                                        List<string> fl;
                                        if (!inGdts.TryGetValue(en, out fl)) inGdts[en] = fl = new List<string>();
                                        fl.Add(Path.GetFileName(f));
                                    }
                                }
                                catch (Exception) { }
                    }
                    string n = Bo4AssetExporter.Bo3ClashName(a); // the name its entry is written under (_t8 when BO3 has its own)
                    List<string> files;
                    return inGdts.TryGetValue(n, out files) && files.Any(counts);
                };
                Func<Bo4Asset, bool> alreadyInGdt = a => inGdtWhere(a, f => true);
                // shared, but named for a gun (attach_t8_smg_mp9_silencer_02 -> wpn_t8_smg_mp9, user 2026-11-19): written into that
                // gun's GDT + folder every export (as a gun's own), claimed out of the exporter's per-type / model GDTs; only a GDT
                // that isn't the exporter's (a hand port) or another gun's GDT having it already keeps it there
                Func<Bo4Asset, string, bool> alreadyInOtherGdt = (a, target) =>
                {
                    var movable = Bo4AssetExporter.ExporterGdtNames();
                    lock (Bo4AssetExporter.CustomGdtNames) movable.ExceptWith(Bo4AssetExporter.CustomGdtNames);
                    return inGdtWhere(a, f => !f.Equals(target, StringComparison.OrdinalIgnoreCase) && !movable.Contains(f));
                };
                Func<Bo4Asset, string, bool> sharedAlreadyExported = (a, into) => into != null && namedGdts.Contains(into) ? alreadyInOtherGdt(a, into) : alreadyInGdt(a);
                // a gun is ported when its GDT is in this export folder, or this export writes it
                Func<string, bool> gunPorted = g => File.Exists(Path.Combine(root, "source_data", g)) || (customGdt == null && gunGdtOf.Values.Contains(g, StringComparer.OrdinalIgnoreCase));
                Action<string> rememberNamedGdt = g =>
                {
                    if (!namedGdts.Add(g)) return;
                    Dispatcher.Invoke(new Action(() => RememberCustomGdt(g)));
                };
                if ((weaponModels || weaponAnims) && weaponsHere.Count > 0)
                {
                    progress("Working out what the weapons borrow from other weapons…");
                    foreach (var w in weaponsHere)
                        try { borrows[w.Header] = x.WeaponBorrows(w.Header, includeRules.Count > 0, gunPorted); }
                        catch (Exception ex) { errors.Add(w.Name + " borrowed assets: " + ex.Message); borrows[w.Header] = new List<Bo4AssetExporter.WeaponBorrow>(); }
                }
                if (weaponModels && weaponsHere.Count > 0)
                {
                    var modelByHeader = allAssets.Where(a => a.Type == Bo4AssetType.XModel).GroupBy(a => a.Header).ToDictionary(g => g.Key, g => g.First());
                    list = list.ToList();
                    foreach (var w in weaponsHere)
                    {
                        string folder = folderOf[gunOf[w.Header]];
                        var notOwn = borrows[w.Header].Where(b => b.Kind == "Model").ToDictionary(b => b.Header, b => b.Borrowed);
                        var namedFolder = borrows[w.Header].Where(b => b.Kind == "Model" && !b.Borrowed && !string.IsNullOrEmpty(b.NamedFolder)).ToDictionary(b => b.Header, b => b.NamedFolder);
                        var heads = x.WeaponModelHeaders(w.Header);
                        try { heads.AddRange(x.WeaponAttachmentModels(w.Header)); } catch (Exception ex) { errors.Add(w.Name + " attachments: " + ex.Message); }
                        foreach (long h in heads.Distinct())
                        {
                            Bo4Asset m;
                            bool borrowed;
                            if (!modelByHeader.TryGetValue(h, out m)) continue;
                            if (notOwn.TryGetValue(h, out borrowed))
                            {
                                if (borrowed) { modelsLeftOut++; continue; }
                                string nf;
                                if (!picked0.Contains(h) && namedFolder.TryGetValue(h, out nf) && !Bo4AssetExporter.IsBo3StockGdtFile(Path.Combine("source_data", nf + ".gdt")))
                                {
                                    // shared, named for a ported gun: that gun's GDT and folder (its old model GDT's entries are
                                    // claimed). Named for a gun not ported yet: the borrow check made it that gun's (left out above)
                                    string ng = nf + ".gdt";
                                    if (alreadyInOtherGdt(m, ng)) { sharedSkipped++; continue; }
                                    rememberNamedGdt(ng);
                                    sharedExport.Add(h);
                                    sharedGdt[h] = ng;
                                    namedShared++;
                                    Bo4AssetExporter.ModelFolderOverride[m.Name] = nf;
                                    if (!list.Contains(m)) list.Add(m);
                                    continue;
                                }
                                if (!picked0.Contains(h) && alreadyInGdt(m)) { sharedSkipped++; continue; }
                                if (!picked0.Contains(h))
                                {
                                    sharedExport.Add(h);
                                    sharedGdt[h] = Path.GetFileName(Bo4AssetExporter.ModelFolder(m.Name)) + ".gdt";
                                }
                                if (!list.Contains(m)) list.Add(m);
                                continue;
                            }
                            if (!Bo4AssetExporter.ModelFolderOverride.ContainsKey(m.Name)) Bo4AssetExporter.ModelFolderOverride[m.Name] = folder;
                            if (!ownerGdt.ContainsKey(h) && ownerGdt.ContainsKey(w.Header)) ownerGdt[h] = ownerGdt[w.Header];
                            if (!list.Contains(m)) list.Add(m);
                        }
                    }
                }
                // what the weapons' models / materials use: other guns' left out, shared ones (and what only they use) exported
                // once to the per-type GDTs
                var madeForOthers = new HashSet<long>(borrows.Values.SelectMany(l => l).Where(b => b.Borrowed && b.Kind != "Animation").Select(b => b.Header));
                madeForOthers.ExceptWith(picked0);
                var knownShared = new HashSet<long>(borrows.Values.SelectMany(l => l).Where(b => !b.Borrowed).Select(b => b.Header));
                knownShared.ExceptWith(picked0);
                // shared materials / textures named for a gun go into that gun's GDT too (what a named model brings follows it there)
                foreach (var b in borrows.Values.SelectMany(l => l).Where(b => !b.Borrowed && (b.Kind == "Material" || b.Kind == "Image") && !string.IsNullOrEmpty(b.NamedFolder) && !picked0.Contains(b.Header)))
                {
                    string ng = b.NamedFolder + ".gdt";
                    if (sharedGdt.ContainsKey(b.Header) || Bo4AssetExporter.IsBo3StockGdtFile(Path.Combine("source_data", ng))) continue;
                    sharedGdt[b.Header] = ng;
                    rememberNamedGdt(ng);
                }
                var skippedShared = new int[1];
                // what an export pulls in that the mod tools' own / community GDTs already have (a port of it) isn't exported again
                HashSet<string> modToolsNames = null;
                if (includeRules.Count > 0 && modTools != null)
                    try { progress("Reading the GDTs in " + modTools + "…"); modToolsNames = Bo4AssetExporter.ModToolsGdtNames(modTools); } catch (Exception ex) { errors.Add("mod tools GDTs: " + ex.Message); }
                Func<Bo4Asset, bool> inModToolsGdt = a =>
                {
                    if (modToolsNames == null || modToolsNames.Count == 0) return false;
                    string n = a.Type == Bo4AssetType.Material ? Bo4Asset.MaterialBaseName(a.Name) : a.Type == Bo4AssetType.Image ? Bo4AssetExporter.GdtImageName(a.Name) : a.Name;
                    return modToolsNames.Contains(n);
                };
                var modToolsSkipped = new int[1];
                if (includeRules.Count > 0) list = WithIncluded(x, list, allAssets, includeRules, progress, madeForOthers, sharedExport, knownShared, sharedAlreadyExported, skippedShared, sharedGdt, inModToolsGdt, modToolsSkipped, ownerGdt, fxPulled);
                inModTools = modToolsSkipped[0];
                lock (Bo4AssetExporter.ModelGdtNames) Bo4AssetExporter.ModelGdtNames.UnionWith(sharedGdt.Values.Where(g => !namedGdts.Contains(g)));
                sharedSkipped += skippedShared[0];
                if (borrows.Count > 0 && (modelsLeftOut + sharedExport.Count + sharedSkipped) > 0)
                    borrowSummary = string.Format(", shared with other guns: {0} exported ({1} into their models' own GDTs, {4} into the GDTs of the guns they're named for, the rest into the per-type GDTs), {2} already in a GDT{3}", sharedExport.Count, sharedGdt.Count(kv => !namedGdts.Contains(kv.Value)), sharedSkipped,
                        modelsLeftOut > 0 ? ", " + modelsLeftOut + " models made for other guns left out" : "", sharedGdt.Count(kv => namedGdts.Contains(kv.Value)));
                // which guns the left-out models / materials / textures belong to (they stay missing until that gun is exported)
                var leftOutByGun = borrows.Values.SelectMany(l => l).Where(b => b.Borrowed && b.Kind != "Animation" && !picked0.Contains(b.Header))
                    .GroupBy(b => b.Header).Select(g => g.First()).GroupBy(b => b.Owner).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase).ToList();
                if (leftOutByGun.Count > 0)
                    borrowSummary += ", borrowed from other guns (left out, missing until that gun is exported): " + string.Join("; ", leftOutByGun.Select(g =>
                        g.Key + " - " + string.Join(", ", g.GroupBy(b => b.Kind).Select(k => k.Count() + " " + k.Key.ToLowerInvariant() + (k.Count() == 1 ? "" : "s")))));
                // what is exported as <name>_t8 (BO3's fast files have their own of that name): references follow only these -
                // this export's assets, the weapons' own anims, and the export folder's _t8 entries from earlier exports
                {
                    var t8 = new List<string>();
                    foreach (var a in list)
                    {
                        string n = Bo4AssetExporter.Bo3ClashName(a);
                        if (n.EndsWith("_t8", StringComparison.OrdinalIgnoreCase) && !a.Name.EndsWith("_t8", StringComparison.OrdinalIgnoreCase)) t8.Add(n.Substring(0, n.Length - 3));
                    }
                    if (weaponAnims)
                        foreach (var w in weaponsHere)
                            try
                            {
                                List<Bo4AssetExporter.WeaponBorrow> wb;
                                var borrowed = borrows.TryGetValue(w.Header, out wb) ? new HashSet<long>(wb.Where(b => b.Kind == "Animation" && b.Borrowed).Select(b => b.Header)) : new HashSet<long>();
                                foreach (long an in x.WeaponViewAnims(w.Header))
                                    if (!borrowed.Contains(an)) { string nm = x.AnimAssetName(an); if (Bo4AssetExporter.Bo3AssetNameClashes("xanim", nm)) t8.Add(nm); }
                            }
                            catch (Exception) { }
                    string sdir = Path.Combine(root, "source_data");
                    if (Directory.Exists(sdir))
                        foreach (var f in Directory.GetFiles(sdir, "*.gdt"))
                            try { foreach (var en in Bo4AssetExporter.GdtEntryNames(File.ReadAllText(f))) if (en.EndsWith("_t8", StringComparison.OrdinalIgnoreCase)) t8.Add(en.Substring(0, en.Length - 3)); }
                            catch (Exception) { }
                    Bo4AssetExporter.SetBo3T8Names(t8);
                }
                var jobs = new List<Bo4AssetExporter.ImageJob>();
                var soundJobs = new List<KeyValuePair<long, string>>(); // sound banks' audio: (file hash, FileSpec under sound_assets)

                // Every asset writes only itself: effects / beams name their materials, materials name their textures, weapons
                // their icons - those are exported from their own lists (Materials > Effect materials, Images...)
                var fxMaterialAssets = new List<Bo4Asset>(); // effect materials: one merged GDT, finished after a pixel pass
                var matByName = allAssets.Where(t => t.Type == Bo4AssetType.Material).GroupBy(t => t.Name).ToDictionary(g => g.Key, g => g.First());
                var matGdtCache = new Dictionary<string, string>();
                var imageGdts = new List<string>(); var imageAssets = new List<Bo4Asset>(); // each image's own entry (t8_images.gdt)
                var gdtGroups = new Dictionary<string, List<Tuple<Bo4Asset, string>>>(StringComparer.OrdinalIgnoreCase); // combined GDT -> its assets' entries
                var modelJobs = new List<Tuple<Bo4Asset, Bo4AssetExporter.ModelData>>(); // models: written once their streamed LODs are read
                // weapons: variants are written as derived entries of their base weapon when that's in this same export
                // (Settings ▾ > Derive weapon variants) - decided from the selection alone, so the order doesn't matter
                x.SetOutputRoot(root); // accuracy graphs already in share\raw\accuracy are reused, never overwritten
                if (list.Any(a => a.Type == Bo4AssetType.Weapon))
                    x.SetWeaponDerivation(allAssets.Where(t => t.Type == Bo4AssetType.Weapon).Select(t => new KeyValuePair<string, long>(t.Name, t.Header)),
                        deriveWeapons ? list.Where(t => t.Type == Bo4AssetType.Weapon).Select(t => t.Name) : Enumerable.Empty<string>());
                // attachment uniques: each derives from its weapon's _none AU when that's exported too (as BO3's smg_standard.gdt)
                x.SetAttachmentUniqueDerivation(deriveWeapons ? list.Where(t => t.Type == Bo4AssetType.AttachmentUnique).Select(t => new KeyValuePair<string, long>(t.Name, t.Header))
                    : Enumerable.Empty<KeyValuePair<string, long>>());
                if (list.Any(a => a.Type == Bo4AssetType.Fx || a.Type == Bo4AssetType.Beam || a.Type == Bo4AssetType.Material)) x.LearnEffectTechsets(matByName.Values.Select(a => new KeyValuePair<long, string>(a.Header, a.Name)));
                Func<string, string> matGdt = bo4 =>
                {
                    string g; Bo4Asset ma;
                    if (matGdtCache.TryGetValue(bo4, out g)) return g;
                    g = matByName.TryGetValue(bo4, out ma) ? Bo4AssetExporter.RenameEffectMaterial(x.ExportEffectMaterial(ma), bo4) : null;
                    matGdtCache[bo4] = g;
                    return g;
                };
                Func<Bo4Asset, string> effectGdt = m => matGdt(m.Name); // an effect material's (unfinished) GDT, image entries included
                x.EfxMaterialIsEmissive = bo4 =>
                {
                    string stock = Bo4AssetExporter.Bo3StockEffectMaterialType(Bo4AssetExporter.EfxMaterialName(bo4));
                    if (stock != null) return stock.Contains("emissive");
                    string g = matGdt(bo4);
                    if (g == null) return null;
                    return System.Text.RegularExpressions.Regex.IsMatch(g, "\"materialType\" \"[^\"]*emissive");
                };
                int assetAt = 0;
                foreach (var a in list)
                {
                    if (exportCancelled) { a.Status = "Cancelled"; a.StatusDetail = "the export was cancelled before it"; continue; }
                    progress(string.Format("Exporting {0} {1} ({2}/{3})", a.TypeLabel, a.Name, ++assetAt, list.Count));
                    try
                    {
                        string dir = Path.Combine(root, a.OutputFolder);
                        Directory.CreateDirectory(dir);
                        // BO4's default textures are BO3's own stock images of the same name ($ ones are the engine's built-ins:
                        // never written), and BO4 reuses some of BO3's own materials (mtl_wpn_t7_paint_left, the Cordite's paint-shop
                        // part) - BO3's are used, unless Settings ▾ > Also export assets identical to BO3's (and BO3's entry isn't
                        // already in a GDT in this export folder: a second one is a gdtDB "Duplicate asset")
                        if (a.Type == Bo4AssetType.Image && Bo4AssetExporter.IsBo3StockImage(a.Name))
                        {
                            string inGdt = stockClash("image", a.Name);
                            if (!exportBo3Matches || a.Name.StartsWith("$") || inGdt != null)
                            {
                                ok++;
                                a.StatusDetail = a.Name + " is one of BO3's stock images" + (inGdt != null && exportBo3Matches ? " (in " + inGdt + " here)" : "") + " - materials reference it, nothing written";
                                a.Status = "BO3 stock";
                                continue;
                            }
                        }
                        // (effect materials BO4 gives another brightness are the exception: written as _t8 copies - EfxMaterialName)
                        if (a.Type == Bo4AssetType.Material && Bo4AssetExporter.IsBo3StockEntry("material", Bo4Asset.MaterialBaseName(a.Name))
                            && !Bo4AssetExporter.IsTracerMaterial(a.Name) && !Bo4AssetExporter.HasOtherBrightness(a.Name))
                        {
                            string inGdt = stockClash("material", Bo4Asset.MaterialBaseName(a.Name));
                            if (!exportBo3Matches || inGdt != null)
                            {
                                ok++;
                                a.StatusDetail = Bo4Asset.MaterialBaseName(a.Name) + " is one of BO3's stock materials" + (inGdt != null && exportBo3Matches ? " (in " + inGdt + " here)" : "") + " - models use BO3's, nothing written";
                                a.Status = "BO3 stock";
                                continue;
                            }
                        }
                        // a destructible def BO3's mod tools already ship (defaultdestructible in model_export\code.gdt): a second entry
                        // of that name is a gdtDB "Duplicate asset" - BO3's is used
                        if (a.Type == Bo4AssetType.Destructible && Bo4AssetExporter.IsBo3StockEntry("destructibledef", a.Name))
                        {
                            string inGdt = stockClash("destructibledef", a.Name);
                            if (!exportBo3Matches || inGdt != null)
                            {
                                ok++;
                                a.StatusDetail = a.Name + " is one of BO3's stock destructible defs - BO3's is used, nothing written";
                                a.Status = "BO3 stock";
                                continue;
                            }
                        }
                        // models: skeleton + best LOD read now; the files (and GDT entry) are written after the loop, once the
                        // streamed LODs have been read from the xpaks in one go
                        if (a.Type == Bo4AssetType.XModel)
                        {
                            if (!x.ModelBin && !x.ModelCast && !x.ModelSEModel) throw new InvalidOperationException("no model format is ticked (Settings ▾ > Model formats)");
                            modelJobs.Add(Tuple.Create(a, x.ReadModel(a.Header, a.Name)));
                            continue;
                        }
                        if (a.Type == Bo4AssetType.Image)
                        {
                            // the PNG + the image's own entry in source_data\t8_images.gdt, set up as the asset that uses it needs
                            // (a material's texture slot, a lens flare's effect map, 2D for weapon icons / UI) - never its materials
                            var job = x.ImageAssetJob(a);
                            if (job == null) throw new InvalidOperationException("no pixels to read (not loaded, or neither streamed nor in memory)");
                            jobs.Add(job);
                            imageGdts.Add(x.ImageEntryGdt(a, effectGdt));
                            imageAssets.Add(a);
                            a.StatusDetail = Path.Combine(a.OutputFolder, a.FileName);
                            ok++;
                            a.Status = "Exported";
                            continue;
                        }
                        // Settings ▾ > Also export material shaders: the BO4 shaders, annotated, to bo4_shaders\<material>
                        if (shaderDump && a.Type == Bo4AssetType.Material)
                        {
                            try { x.ExportShaders(a, Path.Combine(root, Bo4AssetExporter.ShaderFolder(a))); }
                            catch (Exception ex) { errors.Add(a.FileName + ": shaders - " + ex.Message); }
                        }
                        // effect materials: into the merged effect material GDT once their finishing pass has run (below)
                        if (a.Type == Bo4AssetType.Material && a.SubKind == Bo4AssetExporter.SubMaterialEffect)
                        {
                            fxMaterialAssets.Add(a);
                            ok++;
                            a.StatusDetail = Path.Combine("source_data", gdtForAsset(a, Bo4AssetExporter.FxMaterialGdtName));
                            a.Status = "Exported";
                            continue;
                        }
                        // tracers, rumbles, xcams...: identical to BO3's own asset of that name -> nothing to write (weapons use BO3's);
                        // different -> name_t8, none in BO3 -> the BO4 name (the file name follows the entry name)
                        if (a.IsWeaponSupport)
                        {
                            a.Bo3EntryName = x.SupportEntryName(a.Type, a.Header);
                            string sameAs = x.SupportSameAs(a.Type, a.Header), conflict = x.SupportConflict(a.Type, a.Header);
                            // Settings ▾ > Also export assets identical to BO3's: written under BO3's name, unless that GDT is in this
                            // export folder (BO3's fast files / another folder: no clash)
                            bool sameInFolder = sameAs != null && sameAs.EndsWith(".gdt", StringComparison.OrdinalIgnoreCase) && File.Exists(Path.Combine(root, sameAs));
                            if (sameAs != null && (!exportBo3Matches || sameInFolder))
                            {
                                ok++;
                                a.StatusDetail = "the same as " + a.Bo3EntryName + " in " + sameAs + " - nothing written, weapons reference that one";
                                a.Status = "BO3 stock";
                                continue;
                            }
                            if (conflict != null) throw new InvalidOperationException(conflict);
                        }
                        // BO4's gamedata files, at their own paths under share\raw: what's already at that path is never replaced - byte
                        // for byte BO3's own = nothing written, anything different there = t8_<name> next to it
                        if (a.IsGameData)
                        {
                            var gameDataFiles = x.WriteGameData(a, root, exportBo3Matches, raw);
                            ok++;
                            a.StatusDetail = gameDataFiles.Count == 0 ? a.GameDataPath + " is the same as BO3's own file - nothing written" : string.Join(", ", gameDataFiles);
                            a.Status = gameDataFiles.Count == 0 ? "BO3 stock" : "Exported";
                            continue;
                        }
                        if (a.IsBinary) File.WriteAllBytes(Path.Combine(dir, a.FileName), x.ExportBinary(a)); // fonts
                        // .str files merge into what's on disk (other loads' strings stay); accuracy graphs never replace a
                        // different existing file (the list name already says t8_ when one is taken)
                        else if (a.Type == Bo4AssetType.Localize) x.WriteLocalizeStrFiles(x.LocalizeFileKeys(a), Path.Combine(root, Bo4AssetExporter.LocalizeFolder));
                        else if (a.Type == Bo4AssetType.Accuracy) x.WriteAccuracyAsset(a, Path.Combine(root, Bo4AssetExporter.AccuracyFolder));
                        else if (a.Type == Bo4AssetType.Fx)
                        {
                            if (x.FxEmpty(a.Header))
                            {
                                // only runners Cordycep can't read: BO3 rejects an effect with no elements - not written, its users blank it
                                lock (x.BlankedFx) x.BlankedFx.Add(a.Name);
                                a.Status = "Not written"; a.StatusDetail = "nothing readable in it (only runners to effects that can't be read) - BO3 rejects an empty effect";
                                ok++;
                                continue;
                            }
                            var fx = x.ExportEfx(a.Header);
                            File.WriteAllText(Path.Combine(dir, a.FileName), fx.Text);
                            // the effect its emission list came from, when BO4 only has a stub for it (Bo4EfxWriter.ExportEfx)
                            if (fx.EmitText != null) File.WriteAllText(Path.Combine(dir, Path.GetFileNameWithoutExtension(a.FileName) + "_emit.efx"), fx.EmitText);
                            foreach (var w in fx.Warnings.Where(w => !w.StartsWith("unresolved material"))) errors.Add(a.FileName + ": " + w);
                        }
                        else if (a.Extension == ".gdt")
                        {
                            // into its type's combined GDT once the loop is done (source_data\t8_materials.gdt...)
                            List<Tuple<Bo4Asset, string>> g;
                            if (!gdtGroups.TryGetValue(gdtForAsset(a, a.CombinedGdtName), out g)) gdtGroups[gdtForAsset(a, a.CombinedGdtName)] = g = new List<Tuple<Bo4Asset, string>>();
                            g.Add(Tuple.Create(a, Bo4AssetExporter.GdtForDisk(x.Export(a))));
                        }
                        else File.WriteAllText(Path.Combine(dir, a.FileName), x.Export(a));
                        if (a.IsWeaponSupport) x.WriteWeaponSupportFiles(a.Type, a.Header, exportBo3Matches); // rumble .rmb graphs / xcam .xcam_export
                        // Settings ▾ > Also export sound files: the WAVs the alias CSV's FileSpecs name (written after the loop)
                        if (a.Type == Bo4AssetType.Sound && exportSounds) soundJobs.AddRange(x.SoundFileJobs(a.Header));

                        // The same asset as BO4 stores it, with none of the BO3 changes (Settings ▾ > Also export raw BO4 data)
                        if (raw)
                        {
                            string rawDir = Path.Combine(root, a.RawOutputFolder);
                            Directory.CreateDirectory(rawDir);
                            if (a.IsBinary) File.WriteAllBytes(Path.Combine(rawDir, a.RawFileName), x.ExportBinary(a));
                            else File.WriteAllText(Path.Combine(rawDir, a.RawFileName), x.ExportRaw(a));
                        }
                        ok++;
                        a.StatusDetail = Path.Combine(a.OutputFolder, a.Extension == ".gdt" ? gdtForAsset(a, a.CombinedGdtName) : a.FileName);
                        a.Status = "Exported";
                    }
                    catch (Exception ex)
                    {
                        errors.Add(a.FileName + ": " + ex.Message);
                        a.StatusDetail = ex.Message;
                        a.Status = "Error";
                    }
                }

                // Models: the best LOD's vertex data - streamed ones from Black Ops 4's xpaks (one helper run), resident ones from
                // memory - then the ticked formats: .xmodel_bin (+ its entry in t8_xmodels.gdt), .cast, .semodel
                if (modelJobs.Count > 0)
                {
                    var want = new Dictionary<ulong, int>();
                    foreach (var mj in modelJobs)
                        foreach (var l in x.LodsToWrite(mj.Item2)) if (l.DataPtr == 0 && l.XpakKey != 0 && canDecode) want[l.XpakKey] = l.DataSize;
                    var streamed = new Dictionary<ulong, byte[]>(); var streamErrors = new List<string>();
                    if (want.Count > 0 && !exportCancelled)
                    {
                        progress(string.Format("Reading {0} streamed model LODs…", want.Count));
                        try { streamed = ImageExtractor.ReadXpakEntries(gameDir, want, streamErrors, progress); } catch (Exception ex) { streamErrors.Add(ex.Message); }
                    }
                    int modelAt = 0;
                    foreach (var mj in modelJobs)
                    {
                        var a = mj.Item1; var md = mj.Item2; string note = null;
                        if (exportCancelled) { a.Status = "Cancelled"; a.StatusDetail = "the export was cancelled before it was written"; continue; }
                        progress(string.Format("Writing model {0} ({1}/{2})", a.Name, ++modelAt, modelJobs.Count));
                        try
                        {
                            // each LOD's data: in memory, or read from the xpaks above
                            var lods = x.LodsToWrite(md);
                            var missing = new List<Bo4AssetExporter.ModelData>();
                            foreach (var l in lods)
                            {
                                byte[] data;
                                if (l.DataPtr != 0) l.Data = x.ReadResidentModelData(l);
                                else if (streamed.TryGetValue(l.XpakKey, out data)) l.Data = data;
                                else missing.Add(l);
                            }
                            var have = lods.Where(l => l.Data != null).ToList();
                            if (missing.Count > 0)
                            {
                                // a streamed LOD can't be read (not installed, or no Black Ops 4 folder)
                                var first = missing[0];
                                string why = !canDecode ? "the Black Ops 4 folder isn't set (Settings ▾)" : streamErrors.FirstOrDefault(er => er.IndexOf(first.XpakKey.ToString("X16"), StringComparison.OrdinalIgnoreCase) >= 0) ?? "their xpak entries couldn't be read";
                                if (have.Count == 0)
                                {
                                    // best LOD only, and it's missing: the best one in memory instead
                                    var fb = md.Fallbacks.FirstOrDefault();
                                    if (fb == null) throw new InvalidOperationException("LOD" + md.Lod + " is streamed and " + why + " (no LOD of it is in memory)");
                                    fb.Data = x.ReadResidentModelData(fb);
                                    have.Add(fb);
                                }
                                note = "LOD" + string.Join(", LOD", missing.Select(l => l.Lod)) + " streamed and " + why + " - " + (have[0] == lods[0] ? "not written" : "LOD" + have[0].Lod + " is the main file");
                                have[0].Notes.Add(note);
                            }
                            string dir = Path.Combine(root, Bo4AssetExporter.ModelFolder(a.Name));
                            Directory.CreateDirectory(dir);
                            string baseName = Bo4Asset.SafeFileName(a.Name);
                            // a gun whose view mag rides on the mag's own root joint gets that joint (the AR Accurate's tag_clip)
                            foreach (var l in have.Distinct()) x.AddGunExtraJoints(l, a.Header);
                            // a left-hand gun's joints that clash with its right-hand gun's are written with _le (the Saug's camo tags)
                            foreach (var l in have.Distinct()) x.RenameLeftGunJoints(l, a.Header);
                            var written = new List<string>();
                            if (x.ModelBin)
                            {
                                for (int i = 0; i < have.Count; i++) File.WriteAllBytes(Path.Combine(dir, Bo4AssetExporter.ModelBinName(a.Name, have[i].Lod, i == 0)), x.XModelBin(have[i]));
                                written.Add(have.Count + " .xmodel_bin in " + Bo4AssetExporter.ModelFolder(a.Name));
                                List<Tuple<Bo4Asset, string>> g;
                                if (!gdtGroups.TryGetValue(gdtForAsset(a, a.CombinedGdtName), out g)) gdtGroups[gdtForAsset(a, a.CombinedGdtName)] = g = new List<Tuple<Bo4Asset, string>>();
                                g.Add(Tuple.Create(a, Bo4AssetExporter.GdtForDisk(x.XModelGdt(md, have))));
                                written.Add(Path.Combine("source_data", gdtForAsset(a, a.CombinedGdtName)));
                                // BO4's own bullet collision mesh (BulletCollisionLOD Custom)
                                if (Bo4AssetExporter.BulletCollisionLod(md, have) == "Custom")
                                {
                                    File.WriteAllBytes(Path.Combine(dir, Bo4AssetExporter.BulletMeshName(a.Name)), x.XModelBulletBin(md));
                                    written.Add(Bo4AssetExporter.BulletMeshName(a.Name));
                                }
                            }
                            if (x.ModelCast)
                            {
                                foreach (var l in have) File.WriteAllBytes(Path.Combine(dir, baseName + "_LOD" + l.Lod + ".cast"), x.XModelCast(l));
                                written.Add(have.Count + " .cast");
                            }
                            if (x.ModelSEModel)
                            {
                                foreach (var l in have) File.WriteAllBytes(Path.Combine(dir, baseName + "_LOD" + l.Lod + ".semodel"), x.XModelSEModel(l));
                                written.Add(have.Count + " .semodel");
                            }
                            if (raw)
                            {
                                string rawDir = Path.Combine(root, a.RawOutputFolder);
                                Directory.CreateDirectory(rawDir);
                                File.WriteAllText(Path.Combine(rawDir, a.RawFileName), x.ExportRaw(a));
                            }
                            if (note != null) errors.Add(a.Name + ": " + note);
                            ok++;
                            a.StatusDetail = string.Join(", ", written) + (note != null ? " - " + note : "");
                            a.Status = "Exported";
                        }
                        catch (Exception ex)
                        {
                            errors.Add(a.Name + ": " + ex.Message);
                            a.StatusDetail = ex.Message;
                            a.Status = "Error";
                        }
                    }
                }

                // GDT assets: one combined GDT per type in source_data (t8_materials.gdt, t8_weapons.gdt...) - an asset it
                // already has is replaced. The per-entry file an earlier export wrote for one of these assets (only that
                // asset's entries in it) is moved out to bo4_replaced_gdts so gdtDB doesn't see the asset twice.
                string sourceData = Path.Combine(root, "source_data");
                int legacyMoved = 0;
                foreach (var grp in gdtGroups)
                {
                    try
                    {
                        string gdtPath = Path.Combine(sourceData, grp.Key);
                        foreach (var ag in grp.Value)
                        {
                            string legacy = Path.Combine(sourceData, ag.Item1.FileName);
                            if (string.Equals(ag.Item1.FileName, grp.Key, StringComparison.OrdinalIgnoreCase) || !File.Exists(legacy)
                                || Bo4AssetExporter.IsBo3StockGdtFile(Path.Combine("source_data", ag.Item1.FileName))) continue;
                            var mine = new HashSet<string>(Bo4AssetExporter.GdtEntryNames(ag.Item2), StringComparer.OrdinalIgnoreCase);
                            var theirs = Bo4AssetExporter.GdtEntryNames(File.ReadAllText(legacy));
                            if (theirs.Count == 0 || !theirs.All(mine.Contains)) continue;
                            string moved = Path.Combine(root, "bo4_replaced_gdts", ag.Item1.FileName);
                            Directory.CreateDirectory(Path.GetDirectoryName(moved));
                            if (File.Exists(moved)) File.Delete(moved);
                            File.Move(legacy, moved);
                            legacyMoved++;
                        }
                        var skipped = new List<string>(); int added, replaced;
                        File.WriteAllText(gdtPath, MergeIntoGdt(root, gdtPath, grp.Value.Select(t => t.Item2), out added, out replaced, skipped));
                        fxMaterialSummary += string.Format(", source_data\\{0} ({1} new, {2} replaced)", grp.Key, added, replaced);
                        // an asset another of the exporter's GDTs already defines isn't written (gdtDB: "Duplicate asset")
                        var skippedNames = new HashSet<string>(skipped.Select(s => s.Substring(0, s.IndexOf(" ("))), StringComparer.OrdinalIgnoreCase);
                        foreach (var ag in grp.Value)
                        {
                            var names = Bo4AssetExporter.GdtEntryNames(ag.Item2);
                            if (names.Count == 0 || !names.All(skippedNames.Contains)) continue;
                            ag.Item1.Status = "In other GDT";
                            ag.Item1.StatusDetail = "already defined in " + string.Join(", ", skipped.Where(s => names.Contains(s.Substring(0, s.IndexOf(" (")), StringComparer.OrdinalIgnoreCase))
                                .Select(s => s.Substring(s.IndexOf(" (") + 2).TrimEnd(')')).Distinct()) + " - not written (remove it there to export it here)";
                        }
                        if (skipped.Count > 0) errors.Add(grp.Key + ": already in other GDTs, not written - " + string.Join(", ", skipped.Take(5)) + (skipped.Count > 5 ? "…" : ""));
                    }
                    catch (Exception ex) { errors.Add(grp.Key + ": " + ex.Message); }
                }
                if (legacyMoved > 0) fxMaterialSummary += string.Format(", {0} old per-entry GDTs moved to bo4_replaced_gdts", legacyMoved);

                // Effect materials BO3 doesn't already ship (BO3's own stay on BO3's stock material); their finishing pass reads
                // their colour / mask pixels from a scratch folder - none of those images is exported with them
                var fxGdts = new List<string>();
                var finishJobs = new List<Bo4AssetExporter.ImageJob>();
                foreach (var m in fxMaterialAssets)
                {
                    if (Bo4AssetExporter.Bo3StockEffectMaterialType(Bo4AssetExporter.EfxMaterialName(m.Name)) != null
                        && (!exportBo3Matches || stockClash("material", Bo4AssetExporter.EfxMaterialName(m.Name)) != null)) { m.StatusDetail = "BO3 ships this effect material - not written"; continue; }
                    string g = matGdt(m.Name);
                    if (g == null) { errors.Add("effect material not readable: " + m.Name); continue; }
                    fxGdts.Add(g);
                    if (canDecode) try { finishJobs.AddRange(x.EffectFinishJobs(m, g)); } catch (Exception ex) { errors.Add(m.Name + ": " + ex.Message); }
                }

                // The exported images, as PNGs where their entries point (texture_assets\black_ops_4)
                string texDir = Path.Combine(root, "texture_assets", "black_ops_4");
                var peaks = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
                if (jobs.Count > 0)
                {
                    texWanted = jobs.Select(j => j.FileName.ToLowerInvariant()).Distinct().Count();
                    progress(string.Format("Exporting {0} images…", texWanted));
                    try { texOk = ImageExtractor.Run(gameDir, jobs, texDir, texErrors, progress, peaks, ExportCancelled); }
                    catch (Exception ex) { texErrors.Add("images: " + ex.Message); }
                }

                // BO4's soft-light colour tints, baked into the copies their materials now name (ApplySoftLightTints) - made from
                // the colour maps just written
                List<Bo4AssetExporter.SoftLightBake> bakes;
                lock (x.SoftLightBakes) bakes = x.SoftLightBakes.ToList();
                foreach (var bake in bakes)
                {
                    string src = Path.Combine(texDir, bake.Source + ".png"), dst = Path.Combine(texDir, bake.Target + ".png");
                    if (!File.Exists(src)) { errors.Add(bake.Target + ": its colour map " + bake.Source + ".png wasn't written - no soft-light copy"); continue; }
                    try { Bo4AssetExporter.BakeSoftLightTint(src, dst, bake.R, bake.G, bake.B); }
                    catch (Exception ex) { errors.Add(bake.Target + ": " + ex.Message); }
                }

                // Weapons tab > Settings > Its sounds: each gun's sound aliases as its own CSV (+ merged into the combined t8_weapons.csv
                // when that's ticked), their audio with the sound banks' below. Names BO3 also uses are <name>_t8 (Bo4GunSounds.cs).
                if (weaponSounds && weaponsHere.Count > 0 && !exportCancelled)
                {
                    string aliasDir = Path.Combine(root, "share", "raw", "sound", "aliases");
                    var combinedRows = new List<Dictionary<string, string>>();
                    var inCombined = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    int gunCsvs = 0, gunAliases = 0;
                    foreach (var gun in weaponsHere.GroupBy(w => folderOf[gunOf[w.Header]]))
                    {
                        try
                        {
                            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                            foreach (var w in gun) names.UnionWith(x.WeaponSoundAliasNames(w.Header));
                            var files = new List<KeyValuePair<long, string>>();
                            var missing = new List<string>();
                            var rows = x.GunAliasRows(names, files, missing);
                            if (missing.Count > 0) errors.Add(gun.Key + ": " + missing.Count + " sound alias(es) aren't in any loaded sound bank (load the zone that has them) - " + string.Join(", ", missing.Take(5)) + (missing.Count > 5 ? "…" : ""));
                            if (rows.Count == 0) continue;
                            Directory.CreateDirectory(aliasDir);
                            File.WriteAllText(Path.Combine(aliasDir, gun.Key + ".csv"), Bo4AssetExporter.AliasCsv(rows));
                            gunCsvs++; gunAliases += rows.Select(r => r["Name"]).Distinct(StringComparer.OrdinalIgnoreCase).Count();
                            foreach (var g in rows.GroupBy(r => r["Name"], StringComparer.OrdinalIgnoreCase))
                                if (inCombined.Add(g.Key)) combinedRows.AddRange(g); // an alias two guns share goes in once
                            if (exportSounds) soundJobs.AddRange(files);
                        }
                        catch (Exception ex) { errors.Add(gun.Key + " sounds: " + ex.Message); }
                    }
                    if (combinedAliases && combinedRows.Count > 0)
                        try
                        {
                            string combined = Path.Combine(aliasDir, Bo4AssetExporter.CombinedAliasCsv);
                            File.WriteAllText(combined, Bo4AssetExporter.MergeAliasCsv(File.Exists(combined) ? File.ReadAllText(combined) : null, combinedRows));
                        }
                        catch (Exception ex) { errors.Add(Bo4AssetExporter.CombinedAliasCsv + ": " + ex.Message); }
                    if (gunCsvs > 0)
                        weaponSoundSummary = string.Format(", {0} sound aliases in {1} gun alias CSV{2}{3}", gunAliases, gunCsvs, gunCsvs == 1 ? "" : "s",
                            combinedAliases ? " (+ " + Bo4AssetExporter.CombinedAliasCsv + ")" : "");
                }

                // The sound banks' audio, as WAVs at the FileSpecs their alias CSVs name (sound_assets\...) - read from BO4's .sab
                // banks in its CASC storage, so it needs the Black Ops 4 folder
                if (soundJobs.Count > 0 && !exportCancelled)
                {
                    sndWanted = soundJobs.Select(j => j.Value.ToLowerInvariant()).Distinct().Count();
                    if (!canDecode) errors.Add("sounds: set the Black Ops 4 folder (Settings ▾) to export sound files");
                    else
                    {
                        progress(string.Format("Exporting {0} sound files…", sndWanted));
                        try { sndOk = SoundExtractor.Run(gameDir, soundJobs, Path.Combine(root, "sound_assets"), errors, progress, out sndKept); }
                        catch (Exception ex) { errors.Add("sounds: " + ex.Message); }
                    }
                }

                // HDR effect colour images: BO3's emissive blend wants colour / mask with the mask in the alpha - the mask is read
                // from the scratch folder (it isn't exported with the image)
                var maskMerges = new List<KeyValuePair<Bo4Asset, Bo4AssetExporter.ImageJob>>();
                foreach (var a in imageAssets.Where(i => i.SubKind == Bo4AssetExporter.SubImageEffect && peaks.ContainsKey(Bo4AssetExporter.GdtImageName(i.Name) + ".png")))
                    try { var mj = x.EffectMaskFor(a, effectGdt); if (mj != null) maskMerges.Add(new KeyValuePair<Bo4Asset, Bo4AssetExporter.ImageJob>(a, mj)); } catch (Exception) { }
                var scratchJobs = finishJobs.Concat(maskMerges.Select(k => k.Value)).ToList();
                var scratchPeaks = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
                string scratch = Path.Combine(Path.GetTempPath(), AppInfo.TempPrefix + Guid.NewGuid().ToString("N"));
                try
                {
                    if (scratchJobs.Count > 0)
                    {
                        progress(string.Format("Reading {0} effect textures (not exported)…", scratchJobs.Count));
                        var scratchErrors = new List<string>();
                        try { ImageExtractor.Run(gameDir, scratchJobs, scratch, scratchErrors, progress, scratchPeaks, ExportCancelled); } catch (Exception ex) { scratchErrors.Add(ex.Message); }
                        if (scratchErrors.Count > 0) errors.Add("effect texture pass: " + string.Join("; ", scratchErrors.Take(3)));
                    }
                    foreach (var mm in maskMerges)
                    {
                        string col = Path.Combine(texDir, Bo4AssetExporter.GdtImageName(mm.Key.Name) + ".png"), mask = Path.Combine(scratch, mm.Value.FileName);
                        if (File.Exists(col) && File.Exists(mask)) try { Bo4AssetExporter.MergeMaskUnpremultiplied(col, mask); mm.Key.StatusDetail += " (emissive mask merged in)"; } catch (Exception ex) { errors.Add(mm.Key.Name + ": " + ex.Message); }
                    }
                    // finish the effect materials against the scratch copies (HDR white point -> scaleRGB, mismatched masks)
                    if (fxGdts.Count > 0)
                    {
                        var notes = new List<string>();
                        fxGdts = fxGdts.Select(g => Bo4AssetExporter.StripImageEntries(Bo4AssetExporter.FinishEffectMaterials(g, scratch, scratchPeaks, notes))).ToList();
                    }
                }
                finally { try { if (Directory.Exists(scratch)) Directory.Delete(scratch, true); } catch (Exception) { } }

                // UI / 2D images: an image whose PNG failed is an error; the rest get their image.gdf entries
                if (imageAssets.Count > 0)
                {
                    var keepByGdt = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < imageAssets.Count; i++)
                    {
                        var a = imageAssets[i];
                        string fail = texErrors.FirstOrDefault(er => er.StartsWith(a.FileName, StringComparison.OrdinalIgnoreCase));
                        if (fail != null || !File.Exists(Path.Combine(root, a.OutputFolder, a.FileName)))
                        {
                            bool stopped = fail == null && exportCancelled;
                            a.Status = stopped ? "Cancelled" : "Error"; a.StatusDetail = stopped ? "the export was cancelled before its PNG was written" : fail ?? "the PNG wasn't written"; ok--; continue;
                        }
                        string g = gdtForAsset(a, Bo4AssetExporter.ImageGdtName);
                        List<string> l;
                        if (!keepByGdt.TryGetValue(g, out l)) keepByGdt[g] = l = new List<string>();
                        l.Add(imageGdts[i]);
                    }
                    foreach (var kg in keepByGdt)
                        try
                        {
                            string gdtPath = Path.Combine(root, "source_data", kg.Key);
                            Directory.CreateDirectory(Path.GetDirectoryName(gdtPath));
                            int added, replaced;
                            File.WriteAllText(gdtPath, Bo4AssetExporter.GdtForDisk(MergeIntoGdt(root, gdtPath, kg.Value, out added, out replaced)));
                            fxMaterialSummary += string.Format(", {0} images -> source_data\\{1} ({2} new, {3} replaced)", kg.Value.Count, Path.GetFileName(gdtPath), added, replaced);
                        }
                        catch (Exception ex) { errors.Add("images: " + ex.Message); }
                }

                // the (finished) effect materials, merged into source_data\t8_gfx.gdt - not when cancelled (their finishing pass
                // may not have run: an unfinished entry would replace a good one)
                if (fxGdts.Count > 0 && exportCancelled)
                {
                    foreach (var m in fxMaterialAssets) { m.Status = "Cancelled"; m.StatusDetail = "the export was cancelled before its finishing pass - not written"; ok--; }
                    fxGdts.Clear();
                }
                if (fxGdts.Count > 0)
                {
                    try
                    {
                        var finished = fxGdts;
                        string gdtPath = Path.Combine(root, "source_data", Bo4AssetExporter.FxMaterialGdtName); // never the GDT box
                        Directory.CreateDirectory(Path.GetDirectoryName(gdtPath));
                        int added, replaced;
                        File.WriteAllText(gdtPath, Bo4AssetExporter.GdtForDisk(MergeIntoGdt(root, gdtPath, finished, out added, out replaced)));
                        fxMaterialSummary += string.Format(", {0} effect materials -> source_data\\{1} ({2} new, {3} replaced)", fxGdts.Count, Path.GetFileName(gdtPath), added, replaced);
                    }
                    catch (Exception ex) { errors.Add("effect materials: " + ex.Message); }
                }
                // weapons only name their localized strings - those are exported from the STR list. Their AI accuracy graphs come
                // with the weapon-support include (share\raw\accuracy; a graph already there with the same knots is skipped)
                x.TakeUsedLocalize();
                var usedAccuracy = x.TakeUsedAccuracy();
                if (usedAccuracy.Count > 0 && includeRules.Any(r => r.Key == "weapon.support"))
                    try
                    {
                        int accuWritten = x.WriteAccuracyFiles(usedAccuracy, Path.Combine(root, Bo4AssetExporter.AccuracyFolder));
                        fxMaterialSummary += string.Format(", {0} accuracy graphs -> {1} ({2} written)", usedAccuracy.Count, Bo4AssetExporter.AccuracyFolder, accuWritten);
                    }
                    catch (Exception ex) { errors.Add("accuracy graphs: " + ex.Message); }
                // a weapon's viewmodel anims, through the chosen conversion rig
                if (weaponAnims && weaponsHere.Count > 0 && !exportCancelled)
                {
                    if (weaponRig == null || !File.Exists(weaponRig)) errors.Add("weapon animations: choose a conversion rig (Weapons tab > Settings) - the anims need arms");
                    else
                    {
                        ConversionRig conv = null;
                        try { progress("Reading " + Path.GetFileName(weaponRig) + "…"); conv = ConversionRig.Load(weaponRig); } catch (Exception ex) { errors.Add(Path.GetFileName(weaponRig) + ": " + ex.Message); }
                        if (conv != null)
                        {
                            var animByHeader = allAssets.Where(a => a.Type == Bo4AssetType.XAnim).GroupBy(a => a.Header).ToDictionary(g => g.Key, g => g.First());
                            int animsOk = 0, animsAll = 0, animsSkipped = 0; var sharedAnimGdts = new List<string>();
                            var animGdts = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase); // the gun's GDT -> its anim entries
                            var animsDone = new HashSet<long>(); var skippedAnims = new HashSet<long>();
                            // the animated model is rebuilt by every weapon on the gun and the last one written wins - so each
                            // builds it from ALL the gun's anims, not just the ones it adds: the AR Accurate's last variant needed
                            // no mag, its rig dropped the mag and tag_clip, and the reloads lost the mag's motion (2026-11-03)
                            var gunRigAnims = new Dictionary<string, List<Bo4Asset>>(StringComparer.OrdinalIgnoreCase);
                            foreach (var w in weaponsHere)
                            {
                                List<Bo4Asset> l; string gname = gunStemOf[gunOf[w.Header]];
                                if (!gunRigAnims.TryGetValue(gname, out l)) gunRigAnims[gname] = l = new List<Bo4Asset>();
                                try { foreach (long h in x.WeaponViewAnims(w.Header)) if (!l.Any(e => e.Header == h)) l.Add(new Bo4Asset { Type = Bo4AssetType.XAnim, Header = h }); } catch (Exception) { }
                            }
                            // ...and from every weapon writing that animated model: the plain Saug and its right-hand dual-wield
                            // half share one, and only the dual-wield half brings the left gun - the union, so no write drops it
                            var rigByModel = new Dictionary<string, List<Bo4AssetExporter.RigInput>>(StringComparer.OrdinalIgnoreCase);
                            Func<string, List<Bo4AssetExporter.RigInput>> RigFor = am =>
                            {
                                List<Bo4AssetExporter.RigInput> rig;
                                if (rigByModel.TryGetValue(am, out rig)) return rig;
                                rig = new List<Bo4AssetExporter.RigInput>();
                                foreach (var ww in weaponsHere.Where(v => gunStemOf[gunOf[v.Header]] == am))
                                    try { foreach (var ri in WeaponAnimRig(x, ww.Header, conv, gunRigAnims[am])) if (!rig.Any(q => q.Model == ri.Model)) rig.Add(ri); } catch (Exception) { }
                                return rigByModel[am] = rig;
                            };
                            // base guns first: anims a derived gun shares (ray_gun_upgraded_zm's vm_raygun_*) are written once, by
                            // the base, against its animated model and with its gun in the preview (user, 2026-11-03)
                            foreach (var w in weaponsHere.OrderBy(v => baseGun.ContainsKey(gunOf[v.Header]) ? 1 : 0).ToList())
                                try
                                {
                                    if (exportCancelled) break;
                                    string name = folderOf[gunOf[w.Header]];
                                    // anims made for another weapon are left out (missing assets); shared ones are exported once, to the
                                    // default folder + t8_xanims.gdt, unless a GDT already has them
                                    var wb = borrows.ContainsKey(w.Header) ? borrows[w.Header] : new List<Bo4AssetExporter.WeaponBorrow>();
                                    var skip = new HashSet<long>(wb.Where(b => b.Kind == "Animation" && b.Borrowed).Select(b => b.Header));
                                    var shared = new HashSet<long>();
                                    var namedAnims = new Dictionary<long, string>(); // anim -> the ported gun's folder it's named for
                                    foreach (var b in wb.Where(b => b.Kind == "Animation" && !b.Borrowed))
                                    {
                                        var ba = new Bo4Asset { Type = Bo4AssetType.XAnim, Header = b.Header, Name = b.Name };
                                        if (!string.IsNullOrEmpty(b.NamedFolder) && !Bo4AssetExporter.IsBo3StockGdtFile(Path.Combine("source_data", b.NamedFolder + ".gdt")))
                                        {
                                            // named for a ported gun that doesn't play it: that gun's GDT + folder, refreshed each export
                                            // like the gun's own (only a hand port / another gun's GDT having it already keeps it there)
                                            if (alreadyInOtherGdt(ba, b.NamedFolder + ".gdt")) skip.Add(b.Header); else namedAnims[b.Header] = b.NamedFolder;
                                            continue;
                                        }
                                        if (alreadyInGdt(ba)) skip.Add(b.Header); else shared.Add(b.Header);
                                    }
                                    var anims = x.WeaponViewAnims(w.Header).Where(h => !skip.Contains(h) && !animsDone.Contains(h)).Select(h => { Bo4Asset a; return animByHeader.TryGetValue(h, out a) ? a : new Bo4Asset { Type = Bo4AssetType.XAnim, Header = h, Name = x.AnimAssetName(h) }; }).ToList();
                                    // (a skipped anim isn't "done": another gun in this export may own it - the Cordite skipping
                                    // vm_mp9_swim_uw_putaway as the MP9's used to stop the MP9 writing it, 2026-11-03)
                                    animsSkipped += skip.Count(h => !animsDone.Contains(h) && skippedAnims.Add(h));
                                    if (anims.Count == 0) continue;
                                    animsDone.UnionWith(anims.Select(a => a.Header)); // a variant on the same gun adds only anims the base doesn't have
                                    string animModel = gunStemOf[gunOf[w.Header]]; // a dual-wield gun keeps its own animated model in the shared folder
                                    var bones = Bo4AssetExporter.BuildAnimatedModel(RigFor(animModel), new List<string>());
                                    // APE's preview: the arms (Animations tab > Preview on, else BO3's c_t7_mp_warrior_viewarms1), the
                                    // weapon's gun on its viewmodelTag (a left-hand gun names its own) by the gun's root joint
                                    string pvGun = "", pvParent = "", pvChild = "";
                                    try
                                    {
                                        var gp = x.WeaponParts(w.Header).FirstOrDefault(p => p.IsGun);
                                        if (gp != null) { pvGun = gp.Model; pvParent = gp.Joint ?? ""; pvChild = gp.Joints.FirstOrDefault() ?? ""; }
                                    }
                                    catch (Exception) { }
                                    var set = WriteAnimSet(x, root, name, bones, conv, Bo4AssetExporter.ConvertedSkeleton(bones, conv), anims, true, null, animFormats,
                                        previewArms, pvGun, errors, progress, shared, ExportCancelled, animModel, pvParent, pvChild, namedAnims);
                                    animsOk += set.Ok; animsAll += anims.Count; sharedAnimGdts.AddRange(set.SharedGdts);
                                    foreach (var kv in set.NamedGdts)
                                    {
                                        string ng = kv.Key + ".gdt";
                                        rememberNamedGdt(ng);
                                        List<string> nl; if (!animGdts.TryGetValue(ng, out nl)) animGdts[ng] = nl = new List<string>();
                                        nl.AddRange(kv.Value);
                                    }
                                    string gunGdt; if (!ownerGdt.TryGetValue(w.Header, out gunGdt)) gunGdt = customGdt ?? Bo4Asset.CombinedGdtFor(Bo4AssetType.XAnim);
                                    List<string> ag; if (!animGdts.TryGetValue(gunGdt, out ag)) animGdts[gunGdt] = ag = new List<string>();
                                    ag.AddRange(set.Gdts);
                                }
                                catch (Exception ex) { errors.Add(w.Name + " animations: " + ex.Message); }
                            weaponAnimSummary = string.Format(", {0}/{1} weapon animations through {2}{3}", animsOk, animsAll, conv.Name, animsSkipped > 0 ? " (" + animsSkipped + " made for other guns or already exported left out - see the Weapons tab's Borrows pane)" : "") + string.Concat(animGdts.Select(kv => MergeAnimGdts(root, kv.Key, kv.Value, errors))) + MergeAnimGdts(root, null, sharedAnimGdts, errors);
                        }
                    }
                }
                // second pass: a per-type GDT entry another GDT in source_data also has (a gun's GDT, a hand port dropped in) goes
                try
                {
                    List<string> remaining;
                    var pruned = Bo4AssetExporter.PrunePerTypeDuplicates(Path.Combine(root, "source_data"), out remaining);
                    if (pruned.Count > 0)
                    {
                        RemoveMovedFiles(root, pruned, remaining);
                        borrowSummary += ", " + pruned.Count + " per-type GDT entries removed (another GDT in source_data has them)";
                    }
                }
                catch (Exception ex) { errors.Add("duplicate check: " + ex.Message); }
                // the t8_melee DLL's weapon list: BO4 behaviours BO3's GDT has no key for (Bo4Weapons.UpdateT8WeaponList)
                try { borrowSummary += x.UpdateT8WeaponList(root, list.Where(a => a.Type == Bo4AssetType.Weapon).Select(a => a.Header)); }
                catch (Exception ex) { errors.Add(Bo4AssetExporter.T8WeaponListFile + ": " + ex.Message); }
                return Tuple.Create(ok, errors);
            });
            }
            finally { HideProgress(); }
            SetBusy(false);
            dropEntry = null;
            if (Bo4AssetExporter.ClaimedFrom.Count > 0)
                borrowSummary += ", entries moved out of " + string.Join(", ", Bo4AssetExporter.ClaimedFrom.OrderBy(n => n)) + " - copy those GDTs to BO3 too, or the old copies there define them twice";
            if (migrated.Count > 0) borrowSummary += ", " + migrated.Count + " old bo4_ GDTs moved to their t8_ names";
            if (inModTools > 0) borrowSummary += ", " + inModTools + " already in your BO3 GDTs (" + modTools + ") - referenced, not exported";
            if (x.LiveFilledFx.Count > 0) borrowSummary += ", " + x.LiveFilledFx.Count + " effects' runners filled from the captured links";
            if (x.LiveOnlyRunners.Count > 0) borrowSummary += ", captured runner effects Cordycep didn't load (referenced, not exported): " + string.Join(", ", x.LiveOnlyRunners.Take(4)) + (x.LiveOnlyRunners.Count > 4 ? "..." : "");
            if (x.BlankedFx.Count > 0) borrowSummary += ", " + x.BlankedFx.Count + " unreadable effects left empty (" + string.Join(", ", x.BlankedFx.Take(4)) + (x.BlankedFx.Count > 4 ? "..." : "") + ")";
            if (droppedStock.Count > 0) borrowSummary += ", " + droppedStock.Distinct().Count() + " BO3 stock entries not written (BO3's are used: " + string.Join(", ", droppedStock.Distinct().Take(4)) + (droppedStock.Distinct().Count() > 4 ? "..." : "") + ")";
            foreach (var g in sharedGdt.Values.Distinct()) if (!namedGdts.Contains(g) && !cordycepSettings.ModelGdts.Contains(g, StringComparer.OrdinalIgnoreCase)) cordycepSettings.ModelGdts.Add(g);
            if (sharedGdt.Count > 0) cordycepSettings.Save();
            string tex = texWanted > 0 ? string.Format(", {0}/{1} textures", texOk, texWanted) : "";
            if (sndWanted > 0) tex += string.Format(", {0}/{1} sound files{2}", sndOk + sndKept, sndWanted, sndKept > 0 ? " (" + sndKept + " were already in sound_assets)" : "");
            var allErrors = result.Item2.Concat(texErrors).ToList();
            string included = list.Count > picked ? string.Format(" ({0} of them used by the selection)", list.Count - picked) : "";
            Status((exportCancelled ? "Cancelled - kept what was finished: " : "") + string.Format("Exported {0}/{1} assets{6}{2}{5} to {3}{4}", result.Item1, list.Count, tex, root, raw ? " (raw BO4 data in raw\\)" : "", fxMaterialSummary + weaponAnimSummary + weaponSoundSummary + borrowSummary, included) +
                   (allErrors.Count > 0 ? "  ·  " + allErrors.Count + " problems: " + string.Join("; ", allErrors.Take(3)) : ""));
        }

        void Browse_Click(object sender, RoutedEventArgs e)
        {
            using (var dlg = new System.Windows.Forms.FolderBrowserDialog { SelectedPath = OutputBox.Text, Description = "Export folder" })
                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK) OutputBox.Text = dlg.SelectedPath;
        }

        void OpenFolder_Click(object sender, RoutedEventArgs e)
        {
            string dir = OutputBox.Text.Trim();
            Directory.CreateDirectory(dir);
            Process.Start("explorer.exe", "\"" + dir + "\"");
        }
    }
}
