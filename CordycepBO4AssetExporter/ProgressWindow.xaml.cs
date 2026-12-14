using System;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Threading;

namespace CordycepBO4AssetExporter
{
    /// <summary>
    /// The export progress pop-up: what's being exported right now, and a bar. It shows the main window's status messages
    /// while an export runs - a message with a count ("Textures: 12/350", "Exporting x (3/120)") fills the bar, any other
    /// step shows it moving. Closed by the export when it's done. Cancel (or closing it) asks the export to stop after the
    /// current step - the export keeps what's finished and closes the window itself.
    /// </summary>
    public partial class ProgressWindow : Window
    {
        static readonly Regex CountRx = new Regex("(\\d+)\\s*/\\s*(\\d+)(?!.*\\d+\\s*/\\s*\\d+)");
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly DispatcherTimer timer;
        bool done;

        /// <summary>Raised once, when the user cancels.</summary>
        public event Action CancelRequested;
        public bool Cancelling { get; private set; }

        void Cancel_Click(object sender, RoutedEventArgs e) { RequestCancel(); }

        void RequestCancel()
        {
            if (Cancelling) return;
            Cancelling = true;
            CancelButton.IsEnabled = false;
            CancelButton.Content = "Cancelling…";
            HeaderText.Text = "Cancelling - finishing the current step…";
            var h = CancelRequested;
            if (h != null) h();
        }

        public ProgressWindow(Window owner, string header)
        {
            InitializeComponent();
            Owner = owner;
            HeaderText.Text = header;
            StepText.Text = "Starting…";
            timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            timer.Tick += (s, e) => TimeText.Text = Elapsed();
            timer.Start();
            TimeText.Text = Elapsed();
            Closing += (s, e) => { if (!done) { e.Cancel = true; RequestCancel(); } };
        }

        string Elapsed()
        {
            var t = clock.Elapsed;
            return (t.TotalHours >= 1 ? ((int)t.TotalHours) + ":" + t.ToString("mm\\:ss") : t.ToString("m\\:ss")) + " elapsed";
        }

        /// <summary>The current step (a status message).</summary>
        public void Update(string message)
        {
            StepText.Text = message;
            StepText.ToolTip = message;
            var m = CountRx.Match(message);
            int n, total;
            if (m.Success && int.TryParse(m.Groups[1].Value, out n) && int.TryParse(m.Groups[2].Value, out total) && total > 0 && n <= total)
            {
                Bar.IsIndeterminate = false;
                Bar.Maximum = total;
                Bar.Value = n;
                CountText.Text = n + " / " + total;
            }
            else
            {
                Bar.IsIndeterminate = true;
                CountText.Text = "";
            }
        }

        /// <summary>Closes it (the export finished).</summary>
        public void Finish()
        {
            done = true;
            timer.Stop();
            Close();
        }
    }
}
