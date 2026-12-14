using System.IO;
using System.Windows;
using System.Windows.Controls;
using CordycepBO4AssetExporter.Core;

namespace CordycepBO4AssetExporter
{
    /// <summary>Where Cordycep and Black Ops 4 are, and what to load. Save writes them to cordycep.ini.</summary>
    public partial class CordycepSettingsWindow : Window
    {
        readonly CordycepSettings settings;
        string commonFiles; // which common files load - only changed through Choose…

        public CordycepSettingsWindow(CordycepSettings settings)
        {
            InitializeComponent();
            this.settings = settings;

            CordycepExeBox.Text = settings.CordycepExe;
            GameDirBox.Text = settings.GameDir;
            LocaleBox.Text = settings.LocalePrefix;
            FastFilesBox.Text = settings.FastFiles;
            commonFiles = settings.CommonFiles;
            CloseOnExitBox.IsChecked = settings.CloseOnExit;

            if (settings.UseWolff)
            {
                Title = "Fast files to load";
                IntroText.Text = "Load reads these fast files straight from the Black Ops 4 folder. Neither Cordycep nor the game has to run. Each one is converted the first time it's used and kept until the game updates.";
                CordycepPathRow.Visibility = Visibility.Collapsed;
                CordycepCommandRows.Visibility = Visibility.Collapsed;
            }

            TextChangedEventHandler update = (s, e) => UpdateCommand();
            CordycepExeBox.TextChanged += update;
            GameDirBox.TextChanged += update;
            LocaleBox.TextChanged += update;
            FastFilesBox.TextChanged += update;
            UpdateCommand();
        }

        // What's in the boxes, as settings (without touching the real ones until Save)
        CordycepSettings FromBoxes()
        {
            return new CordycepSettings
            {
                CordycepExe = CordycepExeBox.Text.Trim().Trim('"'),
                GameDir = GameDirBox.Text.Trim().Trim('"'),
                LocalePrefix = LocaleBox.Text.Trim(),
                FastFiles = FastFilesBox.Text.Trim(),
                CommonFiles = commonFiles,
                CloseOnExit = CloseOnExitBox.IsChecked == true,
                UseWolff = settings.UseWolff,
            };
        }

        void UpdateCommand()
        {
            var s = FromBoxes();
            CommandBox.Text = "Cordycep.CLI.exe " + s.Arguments;
        }

        void ChooseFastFiles_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new FastFilesWindow(FromBoxes()) { Owner = this };
            if (dlg.ShowDialog() != true) return;
            commonFiles = dlg.CommonFiles;
            FastFilesBox.Text = dlg.FastFiles;
            UpdateCommand(); // the common files may have changed even if the box didn't
        }

        void BrowseCordycep_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Cordycep.CLI.exe|Cordycep.CLI.exe|Programs (*.exe)|*.exe", FileName = CordycepExeBox.Text };
            try { if (File.Exists(CordycepExeBox.Text)) dlg.InitialDirectory = Path.GetDirectoryName(CordycepExeBox.Text); } catch { }
            if (dlg.ShowDialog(this) == true) CordycepExeBox.Text = dlg.FileName;
        }

        void BrowseGame_Click(object sender, RoutedEventArgs e)
        {
            using (var dlg = new System.Windows.Forms.FolderBrowserDialog { SelectedPath = GameDirBox.Text, Description = "Black Ops 4 install folder" })
                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK) GameDirBox.Text = dlg.SelectedPath;
        }

        void Save_Click(object sender, RoutedEventArgs e)
        {
            var s = FromBoxes();
            string problem = s.UseWolff ? WolffSource.Problem(s) : s.Problem();
            if (problem != null && MessageBox.Show(this, problem + "\n\nSave anyway?", Title, MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;

            settings.CordycepExe = s.CordycepExe;
            settings.GameDir = s.GameDir;
            settings.LocalePrefix = s.LocalePrefix;
            settings.FastFiles = s.FastFiles;
            settings.CommonFiles = s.CommonFiles;
            settings.CloseOnExit = s.CloseOnExit;
            settings.Save();
            DialogResult = true;
        }

        void Cancel_Click(object sender, RoutedEventArgs e) { DialogResult = false; }
    }
}
