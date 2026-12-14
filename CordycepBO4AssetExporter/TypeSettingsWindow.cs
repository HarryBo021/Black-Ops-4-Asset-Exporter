using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace CordycepBO4AssetExporter
{
    /// <summary>
    /// A tab's export settings (the Models / Animations tabs' Settings… button): only settings - the tab itself lists what's
    /// there, so there's no show / hide tick. Changes apply straight away.
    /// </summary>
    public sealed class TypeSettingsWindow : Window
    {
        public TypeSettingsWindow(string title, string description, Action<StackPanel> build)
        {
            Title = title;
            Width = 480;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStyle = WindowStyle.ToolWindow;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = (Brush)FindResource("Bg");

            var root = new StackPanel { Margin = new Thickness(14) };
            root.Children.Add(new TextBlock { Text = description, TextWrapping = TextWrapping.Wrap, Foreground = (Brush)FindResource("FgDim"), Margin = new Thickness(0, 0, 0, 4) });
            var panel = new StackPanel();
            build(panel);
            root.Children.Add(new ScrollViewer { Content = panel, MaxHeight = 520, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            var close = new Button { Content = "Close", Padding = new Thickness(10, 3, 10, 3), IsCancel = true, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            close.Click += (s, e) => Close();
            root.Children.Add(close);
            Content = root;
        }

        public static void Header(StackPanel panel, string text)
        {
            panel.Children.Add(new TextBlock { Text = text, Foreground = (Brush)Application.Current.FindResource("FgDim"), Margin = new Thickness(0, 14, 0, 6) });
        }

        public static void Note(StackPanel panel, string text)
        {
            panel.Children.Add(new TextBlock { Text = text, Foreground = (Brush)Application.Current.FindResource("FgDim"), Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap });
        }

        // a text label keeps its underscores (plain string content would make them access keys)
        public static CheckBox Box(StackPanel panel, string text, string tip, bool on, Action<bool> set)
        {
            var c = new CheckBox { Content = new TextBlock { Text = text }, IsChecked = on, Margin = new Thickness(0, 3, 0, 3), ToolTip = tip };
            c.Click += (s, e) => set(c.IsChecked == true);
            panel.Children.Add(c);
            return c;
        }
    }
}
