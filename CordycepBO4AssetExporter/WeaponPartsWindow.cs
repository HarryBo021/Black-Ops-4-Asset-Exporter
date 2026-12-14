using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using CordycepBO4AssetExporter.Core;

namespace CordycepBO4AssetExporter
{
    /// <summary>
    /// Animations tab > Add weapon…: a weapon's gun and attachment models, each placed as BO4 places it (Bo4WeaponParts.cs),
    /// ticked to add to the animated model. The weapons whose anim tables hold the selected anims come first; parts covering
    /// joints those anims drive that the rig lacks are ticked to start with.
    /// </summary>
    public sealed class WeaponPartsWindow : Window
    {
        public sealed class Row : INotifyPropertyChanged
        {
            public event PropertyChangedEventHandler PropertyChanged;
            bool add;
            public bool Add { get { return add; } set { add = value; var h = PropertyChanged; if (h != null) h(this, new PropertyChangedEventArgs("Add")); } }
            public Bo4AssetExporter.WeaponPart Part { get; set; }
            public string Model { get { return Part.Model; } }
            public string On { get; set; }
            public string Offset { get; set; }
            public string Rotation { get; set; }
            public string Covers { get; set; }
            public string Source { get { return Part.Source; } }
        }

        readonly Bo4AssetExporter x;
        readonly HashSet<string> needed;
        readonly ComboBox weapons = new ComboBox { IsEditable = true, IsTextSearchEnabled = true, MinWidth = 320 };
        readonly DataGrid grid = new DataGrid { AutoGenerateColumns = false, CanUserAddRows = false, HeadersVisibility = DataGridHeadersVisibility.Column, GridLinesVisibility = DataGridGridLinesVisibility.None };
        readonly TextBlock status = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
        readonly Dictionary<string, long> byName = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        readonly Action<List<Row>> onAdd;

        /// <summary>The weapon whose parts are listed (BO4 name).</summary>
        public string WeaponName { get; private set; }

        public WeaponPartsWindow(Bo4AssetExporter x, List<long> suggested, HashSet<string> neededJoints, Action<List<Row>> onAdd)
        {
            this.x = x; this.needed = neededJoints; this.onAdd = onAdd;
            Title = "Add weapon";
            Width = 1100; Height = 620;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = (Brush)FindResource("Bg");
            var fg = (Brush)FindResource("Fg"); var dim = (Brush)FindResource("FgDim");
            status.Foreground = dim;

            var names = new List<string>();
            foreach (long w in suggested) { string n = x.WeaponName(w); if (!byName.ContainsKey(n)) { byName[n] = w; names.Add(n); } }
            var rest = new List<string>();
            foreach (long w in x.WeaponHeaders) { string n = x.WeaponName(w); if (!byName.ContainsKey(n)) { byName[n] = w; rest.Add(n); } }
            names.AddRange(rest.OrderBy(n => n, StringComparer.OrdinalIgnoreCase));
            weapons.ItemsSource = names;
            weapons.SelectionChanged += async (s, e) => { if (weapons.SelectedItem != null) await Load((string)weapons.SelectedItem); };

            var top = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            top.Children.Add(new TextBlock { Text = "Weapon", Foreground = dim, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
            top.Children.Add(weapons);
            top.Children.Add(new TextBlock { Foreground = dim, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis,
                Text = suggested.Count > 0 ? suggested.Count + " weapon(s) use the selected animations - listed first" : "No selected animation is in a loaded weapon's anim table - pick the weapon" });

            grid.Background = (Brush)FindResource("Panel"); grid.Foreground = fg; grid.BorderBrush = (Brush)FindResource("Border");
            grid.RowBackground = new SolidColorBrush(Color.FromRgb(0x26, 0x28, 0x2C)); grid.AlternatingRowBackground = new SolidColorBrush(Color.FromRgb(0x36, 0x38, 0x3E)); grid.AlternationCount = 2;
            var tick = new DataGridCheckBoxColumn { Header = "Add", Binding = new Binding("Add") { UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged }, Width = 44 };
            grid.Columns.Add(tick);
            Func<string, string, double, bool, DataGridTextColumn> col = (h, b, wdt, edit) => new DataGridTextColumn { Header = h, Binding = new Binding(b), Width = new DataGridLength(wdt, DataGridLengthUnitType.Star), IsReadOnly = !edit };
            grid.Columns.Add(col("Model", "Model", 2.4, false));
            grid.Columns.Add(col("On", "On", 2.2, false));
            grid.Columns.Add(col("Offset (x, y, z)", "Offset", 1.3, true));
            grid.Columns.Add(col("Rotation (p, y, r)", "Rotation", 1, true));
            grid.Columns.Add(col("Covers", "Covers", 1.6, false));
            grid.Columns.Add(col("From", "Source", 2.6, false));

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
            var addBtn = new Button { Content = "Add ticked", Style = (Style)FindResource("AccentButton") };
            addBtn.Click += (s, e) =>
            {
                grid.CommitEdit(DataGridEditingUnit.Row, true);
                var rows = (grid.ItemsSource as List<Row> ?? new List<Row>()).Where(r => r.Add).ToList();
                if (rows.Count == 0) { status.Text = "Nothing ticked."; return; }
                onAdd(rows); Close();
            };
            var close = new Button { Content = "Close", IsCancel = true, Margin = new Thickness(0) };
            close.Click += (s, e) => Close();
            buttons.Children.Add(addBtn); buttons.Children.Add(close);

            var root = new DockPanel { Margin = new Thickness(14) };
            DockPanel.SetDock(top, Dock.Top); root.Children.Add(top);
            DockPanel.SetDock(buttons, Dock.Bottom); root.Children.Add(buttons);
            DockPanel.SetDock(status, Dock.Bottom); root.Children.Add(status);
            root.Children.Add(grid);
            Content = root;
            if (names.Count > 0 && suggested.Count > 0) weapons.SelectedIndex = 0;
        }

        async Task Load(string weapon)
        {
            long w; if (!byName.TryGetValue(weapon, out w)) return;
            WeaponName = weapon;
            status.Text = "Reading " + weapon + "…";
            List<Bo4AssetExporter.WeaponPart> parts;
            try { parts = await Task.Run(() => x.WeaponParts(w)); }
            catch (Exception ex) { status.Text = "Couldn't read " + weapon + ": " + ex.Message; return; }
            var covered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var rows = new List<Row>();
            foreach (var p in parts)
            {
                var mine = p.Joints.Where(needed.Contains).ToList();
                var row = new Row
                {
                    Part = p,
                    On = p.IsGun ? "the arms / conversion rig: " + p.Joint : p.Merge ? "merged into " + p.ParentModel + " at " + p.Joint : p.ParentModel + " : " + p.Joint,
                    Offset = RigPart.FormatVec(p.Offset), Rotation = RigPart.FormatVec(p.Rotation),
                    Covers = mine.Count == 0 ? "" : mine.Count + " needed: " + string.Join(", ", mine.Take(3)) + (mine.Count > 3 ? "…" : ""),
                };
                // ticked: the gun, and the first part covering each joint the anims need that nothing has yet
                row.Add = p.IsGun || mine.Any(j => !covered.Contains(j));
                if (row.Add) covered.UnionWith(mine);
                rows.Add(row);
            }
            grid.ItemsSource = rows;
            int missing = needed.Count(j => !covered.Contains(j));
            status.Text = parts.Count + " parts (the gun + " + (parts.Count - 1) + " attachment models). " + (needed.Count == 0 ? "Select animations first to tick the parts they need."
                : rows.Count(r => r.Add) + " ticked - they cover " + needed.Count(covered.Contains) + " of the " + needed.Count + " joints the anims need that the rig lacks" + (missing > 0 ? "; still not covered: " + string.Join(", ", needed.Where(j => !covered.Contains(j)).Take(10)) : "."));
        }
    }
}
