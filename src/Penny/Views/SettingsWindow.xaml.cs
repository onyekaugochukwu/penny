using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Penny
{
    public sealed class InverseBoolConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is bool b ? !b : value;
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => value is bool b ? !b : value;
    }

    public partial class SettingsWindow : Window
    {
        private readonly PennyController _c;
        private readonly Dictionary<HotkeyAction, (TextBox box, TextBlock error)> _rows = new();
        private bool _applyQueued;
        private bool _loading = true;

        public SettingsWindow(PennyController controller)
        {
            _c = controller;
            InitializeComponent();
            DataContext = _c.Settings;

            var v = typeof(SettingsWindow).Assembly.GetName().Version;
            VersionText.Text = v == null ? "Version 1.0" : $"Version {v.Major}.{v.Minor}.{v.Build}";
            TipDraw.Text = _c.Settings.GetHotkey(HotkeyAction.ToggleDraw).ToString();

            BuildHotkeyRows();

            // Apply any change straight away.
            RootGrid.AddHandler(ToggleButton.CheckedEvent, new RoutedEventHandler(AnyChanged));
            RootGrid.AddHandler(ToggleButton.UncheckedEvent, new RoutedEventHandler(AnyChanged));
            RootGrid.AddHandler(RangeBase.ValueChangedEvent, new RoutedPropertyChangedEventHandler<double>((s, e) => AnyChanged(s, e)));
            RootGrid.AddHandler(Selector.SelectionChangedEvent, new SelectionChangedEventHandler((s, e) => AnyChanged(s, e)));
            FolderBox.LostFocus += AnyChanged;
            Loaded += (s, e) => _loading = false;
            Closed += (s, e) => { _c.RegisterHotkeys(); _c.ApplySettings(); _c.SaveSettings(); };
        }

        private void AnyChanged(object sender, RoutedEventArgs e)
        {
            if (_loading || _applyQueued) return;
            if (e.OriginalSource is RadioButton rb && rb.GroupName == "Nav") return;
            _applyQueued = true;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                _applyQueued = false;
                _c.ApplySettings();
            }), DispatcherPriority.Background);
        }

        private void Nav_Checked(object sender, RoutedEventArgs e)
        {
            if (PageGeneral == null) return; // during InitializeComponent
            PageGeneral.Visibility = NavGeneral.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            PageInk.Visibility = NavInk.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            PageCursor.Visibility = NavCursor.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            PageShots.Visibility = NavShots.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            PageKeys.Visibility = NavKeys.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            PageAbout.Visibility = NavAbout.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        }

        // ================================================================== screenshots

        private void Browse_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.OpenFolderDialog
            {
                Title = "Choose where Penny saves screenshots",
                InitialDirectory = Directory.Exists(_c.Settings.ScreenshotFolder) ? _c.Settings.ScreenshotFolder : null,
            };
            if (dlg.ShowDialog(this) == true)
            {
                _c.Settings.ScreenshotFolder = dlg.FolderName;
                FolderBox.Text = dlg.FolderName;
                _c.ApplySettings();
            }
        }

        private void OpenFolder_Click(object sender, RoutedEventArgs e) => _c.OpenScreenshotFolder();

        private void OpenDataFolder_Click(object sender, RoutedEventArgs e)
        {
            try { Process.Start(new ProcessStartInfo(App.DataFolder) { UseShellExecute = true }); }
            catch (Exception ex) { App.LogCrash(ex); }
        }

        // ================================================================== hotkeys

        private void BuildHotkeyRows()
        {
            HotkeyRows.Children.Clear();
            _rows.Clear();
            string[] groups = { "Modes & tools", "Editing", "Presenting", "Screenshots", "Toolbar & brush" };
            HotkeyAction[][] members =
            {
                new[] { HotkeyAction.ToggleDraw, HotkeyAction.CursorMode, HotkeyAction.Pen, HotkeyAction.Highlighter, HotkeyAction.Eraser,
                        HotkeyAction.Line, HotkeyAction.Arrow, HotkeyAction.Rectangle, HotkeyAction.Ellipse, HotkeyAction.Text },
                new[] { HotkeyAction.Undo, HotkeyAction.Redo, HotkeyAction.Clear, HotkeyAction.ToggleInk },
                new[] { HotkeyAction.Whiteboard, HotkeyAction.Blackboard, HotkeyAction.FadingInk, HotkeyAction.CursorHalo },
                new[] { HotkeyAction.ScreenshotRegion, HotkeyAction.ScreenshotScreen, HotkeyAction.ScreenshotAll },
                new[] { HotkeyAction.ToggleToolbar, HotkeyAction.SizeUp, HotkeyAction.SizeDown, HotkeyAction.NextColor, HotkeyAction.PrevColor },
            };

            for (int g = 0; g < groups.Length; g++)
            {
                HotkeyRows.Children.Add(new TextBlock
                {
                    Text = groups[g],
                    FontWeight = FontWeights.SemiBold,
                    Margin = new Thickness(0, g == 0 ? 6 : 14, 0, 4),
                });
                foreach (var a in members[g]) HotkeyRows.Children.Add(MakeRow(a));
            }
            RefreshHotkeyErrors();
        }

        private UIElement MakeRow(HotkeyAction action)
        {
            var grid = new Grid { Margin = new Thickness(0, 3, 0, 3) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(180) });
            grid.RowDefinitions.Add(new RowDefinition());
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var label = new TextBlock { Text = HotkeyDefaults.Label(action), VerticalAlignment = VerticalAlignment.Center };
            var box = new TextBox
            {
                IsReadOnly = true,
                IsReadOnlyCaretVisible = false,
                Text = _c.Settings.GetHotkey(action).ToString(),
                Padding = new Thickness(6, 4, 6, 4),
                Cursor = Cursors.Hand,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                FontFamily = new FontFamily("Segoe UI Semibold"),
                ToolTip = "Click, then press the new shortcut",
            };
            var error = new TextBlock
            {
                Foreground = new SolidColorBrush(Color.FromRgb(0xC6, 0x28, 0x28)),
                FontSize = 11.5,
                Visibility = Visibility.Collapsed,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 2, 0, 0),
            };
            Grid.SetColumn(box, 1);
            Grid.SetRow(error, 1);
            Grid.SetColumnSpan(error, 2);
            grid.Children.Add(label);
            grid.Children.Add(box);
            grid.Children.Add(error);

            box.GotKeyboardFocus += (s, e) =>
            {
                _c.SuspendHotkeys();
                box.Tag = box.Text;
                box.Text = "Press keys…";
                box.Background = new SolidColorBrush(Color.FromRgb(0xFF, 0xF4, 0xEC));
            };
            box.LostKeyboardFocus += (s, e) =>
            {
                box.Background = Brushes.White;
                if (box.Text == "Press keys…") box.Text = box.Tag as string ?? "";
                _c.RegisterHotkeys();
                RefreshHotkeyErrors();
            };
            box.PreviewKeyDown += (s, e) => CaptureKey(action, box, e);

            _rows[action] = (box, error);
            return grid;
        }

        private void CaptureKey(HotkeyAction action, TextBox box, KeyEventArgs e)
        {
            e.Handled = true;
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift
                or Key.LWin or Key.RWin or Key.ImeProcessed or Key.DeadCharProcessed)
            {
                // Show the modifiers held so far.
                string partial = "";
                if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) partial += "Ctrl+";
                if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) partial += "Alt+";
                if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) partial += "Shift+";
                if (Keyboard.Modifiers.HasFlag(ModifierKeys.Windows)) partial += "Win+";
                box.Text = partial.Length > 0 ? partial + "…" : "Press keys…";
                return;
            }

            var mods = Keyboard.Modifiers;
            if (mods == ModifierKeys.None && key == Key.Escape)
            {
                Keyboard.ClearFocus();
                return;
            }
            if (mods == ModifierKeys.None && (key == Key.Back || key == Key.Delete))
            {
                _c.Settings.SetHotkey(action, Hotkey.None);
                box.Tag = "";
                box.Text = "";
                Keyboard.ClearFocus();
                return;
            }

            bool isFunctionKey = key >= Key.F1 && key <= Key.F24;
            bool hasRealModifier = (mods & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) != 0;
            if (!hasRealModifier && !isFunctionKey)
            {
                box.Text = "Add Ctrl, Alt or Win";
                return;
            }

            var hk = new Hotkey(mods, key);
            _c.Settings.SetHotkey(action, hk);
            box.Tag = hk.ToString();
            box.Text = hk.ToString();
            Keyboard.ClearFocus();
        }

        private void RefreshHotkeyErrors()
        {
            var all = _c.Settings.AllHotkeys();
            foreach (var (action, (box, error)) in _rows)
            {
                var hk = all[action];
                string msg = null;
                if (!hk.IsEmpty)
                {
                    var dup = all.FirstOrDefault(kv => kv.Key != action && kv.Value.Equals(hk));
                    if (!dup.Value.IsEmpty && dup.Key != action)
                        msg = $"Also used for “{HotkeyDefaults.Label(dup.Key)}”";
                    else if (_c.FailedHotkeys.Contains(action))
                        msg = "Another app already uses this shortcut";
                }
                error.Text = msg ?? "";
                error.Visibility = msg == null ? Visibility.Collapsed : Visibility.Visible;
                if (!box.IsKeyboardFocused) box.Text = hk.ToString();
            }
        }

        private void ResetHotkeys_Click(object sender, RoutedEventArgs e)
        {
            _c.Settings.ResetHotkeys();
            _c.RegisterHotkeys();
            RefreshHotkeyErrors();
            _c.ApplySettings();
        }
    }
}
