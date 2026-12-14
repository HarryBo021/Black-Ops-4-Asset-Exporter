using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CordycepBO4AssetExporter.Core;

namespace CordycepBO4AssetExporter
{
    /// <summary>
    /// Tick boxes for every fast file installed in Black Ops 4 (read from its CASC storage by the bo4images helper and
    /// cached). Gives back CommonFiles ("*" when every common file is ticked, so Cordycep's loadcommonfiles is used) and
    /// FastFiles (everything else ticked) - the caller saves them.
    /// </summary>
    public partial class FastFilesWindow : Window
    {
        readonly string gameDir;
        readonly List<string> handlerCommon;
        readonly HashSet<string> common;
        readonly HashSet<string> ticked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        List<string> installed = new List<string>(); // what Black Ops 4 has (empty until read)
        readonly HashSet<string> extra = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // ticked/added names it doesn't list

        static readonly string[] Families = { "core", "zm", "mp", "wz", "cp" };
        static readonly string[] GroupTitles = { "Core", "Zombies", "Multiplayer", "Blackout", "Campaign", "Variants and others" };

        public string CommonFiles { get; private set; }
        public string FastFiles { get; private set; }

        public FastFilesWindow(CordycepSettings settings)
        {
            InitializeComponent();
            gameDir = settings.GameDir ?? "";
            handlerCommon = settings.HandlerCommonFiles();
            common = new HashSet<string>(handlerCommon, StringComparer.OrdinalIgnoreCase);
            foreach (var ff in settings.CommonFileList.Concat(settings.FastFileList)) { ticked.Add(ff); extra.Add(ff); }

            var cached = CordycepSettings.CachedFastFiles(gameDir);
            if (cached != null)
            {
                SetInstalled(cached);
                StatusText.Text = installed.Count + " fast files in Black Ops 4 (from the last time they were read - Re-read if the game has been updated).";
            }
            else
            {
                Rebuild();
                Loaded += (s, e) => Refresh();
            }
        }

        void SetInstalled(List<string> names)
        {
            installed = names;
            foreach (var n in installed) extra.Remove(n);
            Rebuild();
        }

        async void Refresh()
        {
            if (string.IsNullOrWhiteSpace(gameDir) || !System.IO.Directory.Exists(gameDir))
            {
                StatusText.Text = "Set the Black Ops 4 folder first (Settings ▾ > Set Black Ops 4 path) to list its fast files. You can still add them by name below.";
                return;
            }
            RefreshButton.IsEnabled = false;
            StatusText.Text = "Reading the fast file list from Black Ops 4…";
            string error = null;
            var names = await Task.Run(() => ImageExtractor.ListFastFiles(gameDir, out error));
            RefreshButton.IsEnabled = true;
            if (names == null)
            {
                StatusText.Text = "Couldn't list Black Ops 4's fast files (" + error + "). The common files are shown - add others by name below.";
                return;
            }
            CordycepSettings.CacheFastFiles(gameDir, names);
            SetInstalled(names);
            StatusText.Text = installed.Count + " fast files in Black Ops 4.";
        }

        // A language / regional / resolution version of another listed fast file: <prefix>_<name>, prefix not a mode (zm_, mp_…)
        bool IsVariant(string name, HashSet<string> all)
        {
            for (int i = name.IndexOf('_'); i > 0; i = name.IndexOf('_', i + 1))
                if (!Families.Contains(name.Substring(0, i).ToLowerInvariant()) && all.Contains(name.Substring(i + 1))) return true;
            return false;
        }

        int GroupOf(string name, bool variant)
        {
            if (variant) return GroupTitles.Length - 1;
            int u = name.IndexOf('_');
            int f = u > 0 ? Array.IndexOf(Families, name.Substring(0, u).ToLowerInvariant()) : -1;
            return f < 0 ? GroupTitles.Length - 1 : f;
        }

        void Rebuild()
        {
            var all = new HashSet<string>(installed.Concat(handlerCommon).Concat(extra), StringComparer.OrdinalIgnoreCase);
            string search = SearchBox.Text.Trim();
            bool showVariants = ShowVariantsBox.IsChecked == true;

            ListPanel.Children.Clear();
            var shown = all.Select(n => new { Name = n, Variant = IsVariant(n, all) })
                .Where(x => showVariants || !x.Variant || ticked.Contains(x.Name))
                .Where(x => search.Length == 0 || x.Name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
                .GroupBy(x => GroupOf(x.Name, x.Variant)).OrderBy(g => g.Key);
            foreach (var g in shown)
            {
                ListPanel.Children.Add(new TextBlock { Text = GroupTitles[g.Key], FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, ListPanel.Children.Count == 0 ? 0 : 10, 0, 4) });
                var wrap = new WrapPanel();
                // common files first, in the order Cordycep loads them
                foreach (var x in g.OrderBy(x => common.Contains(x.Name) ? handlerCommon.FindIndex(h => h.Equals(x.Name, StringComparison.OrdinalIgnoreCase)) : int.MaxValue).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
                {
                    string name = x.Name;
                    var box = new CheckBox { Content = name, Width = 230, Margin = new Thickness(0, 2, 0, 2), IsChecked = ticked.Contains(name) };
                    if (common.Contains(name)) { box.FontWeight = FontWeights.SemiBold; box.ToolTip = "A common file: other fast files' assets depend on it"; }
                    else if (installed.Count > 0 && !installed.Contains(name, StringComparer.OrdinalIgnoreCase)) box.ToolTip = "Black Ops 4 doesn't list this one";
                    box.Checked += (s, e) => { ticked.Add(name); UpdateSummary(); };
                    box.Unchecked += (s, e) => { ticked.Remove(name); UpdateSummary(); };
                    wrap.Children.Add(box);
                }
                ListPanel.Children.Add(wrap);
            }
            if (ListPanel.Children.Count == 0) ListPanel.Children.Add(new TextBlock { Text = "Nothing matches.", Foreground = (System.Windows.Media.Brush)FindResource("FgDim") });
            UpdateSummary();
        }

        void UpdateSummary()
        {
            int c = handlerCommon.Count(ticked.Contains), other = ticked.Count(n => !common.Contains(n));
            Title = "Fast files to load - " + c + "/" + handlerCommon.Count + " common, " + other + " other";
        }

        void Filter_Changed(object sender, RoutedEventArgs e) { if (IsLoaded) Rebuild(); }

        void Refresh_Click(object sender, RoutedEventArgs e) { Refresh(); }

        void CommonOnly_Click(object sender, RoutedEventArgs e) { ticked.Clear(); ticked.UnionWith(handlerCommon); Rebuild(); }

        void None_Click(object sender, RoutedEventArgs e) { ticked.Clear(); Rebuild(); }

        void Add_Click(object sender, RoutedEventArgs e)
        {
            foreach (var n in AddBox.Text.Split(new[] { ' ', ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string name = n.Trim();
                if (name.EndsWith(".ff", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 3);
                if (name.Length == 0) continue;
                ticked.Add(name);
                if (!installed.Contains(name, StringComparer.OrdinalIgnoreCase)) extra.Add(name);
            }
            AddBox.Clear();
            Rebuild();
        }

        void AddBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) { Add_Click(sender, e); e.Handled = true; }
        }

        void Save_Click(object sender, RoutedEventArgs e)
        {
            var tickedCommon = handlerCommon.Where(ticked.Contains).ToList();
            if (!ticked.Any(n => n.StartsWith("core_", StringComparison.OrdinalIgnoreCase)) && ticked.Count > 0 &&
                MessageBox.Show(this, "No core_ fast files are ticked - most other fast files need them to load.\n\nSave anyway?", Title, MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;
            CommonFiles = tickedCommon.Count == handlerCommon.Count ? CordycepSettings.AllCommonFiles : string.Join(" ", tickedCommon);
            var all = new HashSet<string>(installed.Concat(handlerCommon).Concat(extra), StringComparer.OrdinalIgnoreCase);
            FastFiles = string.Join(" ", ticked.Where(n => !common.Contains(n))
                .OrderBy(n => GroupOf(n, IsVariant(n, all))).ThenBy(n => n, StringComparer.OrdinalIgnoreCase));
            DialogResult = true;
        }

        void Cancel_Click(object sender, RoutedEventArgs e) { DialogResult = false; }
    }
}
