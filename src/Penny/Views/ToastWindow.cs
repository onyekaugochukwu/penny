using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Penny
{
    /// <summary>Small "screenshot taken" card in the corner with a thumbnail and Open / Folder buttons.</summary>
    public sealed class ToastWindow : Window
    {
        private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(5) };

        public ToastWindow(BitmapSource thumb, string title, string detail, string filePath)
        {
            Title = "Penny";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            ShowActivated = false;
            SizeToContent = SizeToContent.WidthAndHeight;
            FontFamily = new FontFamily("Segoe UI");

            var app = Application.Current;
            var card = new Border
            {
                Style = (Style)app.FindResource("Penny.Flyout"),
                Width = 340,
                Cursor = Cursors.Hand,
            };
            var dock = new DockPanel();
            var img = new Border
            {
                Width = 96,
                Height = 60,
                CornerRadius = new CornerRadius(6),
                ClipToBounds = true,
                Background = new ImageBrush(thumb) { Stretch = Stretch.UniformToFill },
                BorderBrush = (Brush)app.FindResource("Penny.Border"),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 12, 0),
            };
            DockPanel.SetDock(img, Dock.Left);
            dock.Children.Add(img);

            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, FontSize = 13, Foreground = (Brush)app.FindResource("Penny.Text") });
            if (!string.IsNullOrEmpty(detail))
                text.Children.Add(new TextBlock { Text = detail, FontSize = 11.5, Foreground = (Brush)app.FindResource("Penny.TextDim"), TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0) });

            if (!string.IsNullOrEmpty(filePath))
            {
                var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
                var open = new Button { Content = "Open", Margin = new Thickness(0, 0, 6, 0) };
                open.SetResourceReference(StyleProperty, "Penny.SmallButton");
                open.Click += (s, e) => { Launch(filePath, false); Close(); };
                var folder = new Button { Content = "Show in folder" };
                folder.SetResourceReference(StyleProperty, "Penny.SmallButton");
                folder.Click += (s, e) => { Launch(filePath, true); Close(); };
                buttons.Children.Add(open);
                buttons.Children.Add(folder);
                text.Children.Add(buttons);
            }
            dock.Children.Add(text);
            card.Child = dock;
            Content = card;

            card.MouseLeftButtonUp += (s, e) =>
            {
                if (e.OriginalSource is DependencyObject d && FindParent<Button>(d) != null) return;
                if (!string.IsNullOrEmpty(filePath)) Launch(filePath, false);
                Close();
            };
            MouseEnter += (s, e) => _timer.Stop();
            MouseLeave += (s, e) => _timer.Start();
            _timer.Tick += (s, e) => FadeOut();
            Loaded += (s, e) =>
            {
                var work = SystemParameters.WorkArea;
                Left = work.Right - ActualWidth - 4;
                Top = work.Bottom - ActualHeight - 4;
                Opacity = 0;
                BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));
                _timer.Start();
            };
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            var h = new WindowInteropHelper(this).Handle;
            Native.AddExStyle(h, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE);
        }

        private void FadeOut()
        {
            _timer.Stop();
            var a = new DoubleAnimation(Opacity, 0, TimeSpan.FromMilliseconds(250));
            a.Completed += (s, e) => Close();
            BeginAnimation(OpacityProperty, a);
        }

        private static void Launch(string path, bool inFolder)
        {
            try
            {
                if (inFolder) Process.Start("explorer.exe", $"/select,\"{path}\"");
                else Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch (Exception ex) { App.LogCrash(ex); }
        }

        private static T FindParent<T>(DependencyObject d) where T : DependencyObject
        {
            while (d != null)
            {
                if (d is T t) return t;
                d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
            }
            return null;
        }
    }
}
