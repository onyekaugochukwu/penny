using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using WF = System.Windows.Forms;

namespace Penny
{
    public partial class ToolbarWindow : Window
    {
        private const int MaxCustomColors = 15;

        private readonly PennyController _c;
        private IntPtr _hwnd;
        private bool _syncing;
        private bool _fitting;
        private readonly List<(Button button, Color color)> _swatches = new();

        public IntPtr Handle => _hwnd;

        public ToolbarWindow(PennyController controller)
        {
            _c = controller;
            InitializeComponent();
            BuildSwatches();

            Picker.ColorChanged += col => _c.SetColor(col);
            Picker.SaveRequested += col =>
            {
                _c.AddCustomColor(col);
                RebuildCustomSwatches();
            };
            Picker.HexFocusRequested += AllowKeyboard;

            SizeChanged += (s, e) => FitToScreen();
            DpiChanged += (s, e) => Dispatcher.BeginInvoke(new Action(FitToScreen));
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            _hwnd = new WindowInteropHelper(this).Handle;
            // Tool window (not in Alt+Tab) that never steals focus from the app you're presenting.
            Native.AddExStyle(_hwnd, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE);
        }

        // ================================================================== state → UI

        public void UpdateState()
        {
            _syncing = true;
            try
            {
                var st = _c.State;
                var s = _c.Settings;
                var t = st.Tool;

                BtnCursor.IsChecked = t == Tool.Cursor;
                BtnPen.IsChecked = t == Tool.Pen;
                BtnHighlighter.IsChecked = t == Tool.Highlighter;
                BtnEraser.IsChecked = t == Tool.Eraser;
                BtnShape.IsChecked = t.IsShape();
                BtnText.IsChecked = t == Tool.Text;

                var shape = t.IsShape() ? t : s.LastShape;
                Ui.SetIcon(BtnShape, Ui.Icon(shape.ToString()));
                OptLine.IsChecked = shape == Tool.Line;
                OptArrow.IsChecked = shape == Tool.Arrow;
                OptRect.IsChecked = shape == Tool.Rectangle;
                OptEllipse.IsChecked = shape == Tool.Ellipse;

                var slot = t == Tool.Eraser || t == Tool.Cursor ? BrushSlot.Pen : t.Slot();
                var brush = s.Brush(slot);
                var color = Palette.Parse(brush.Color, Colors.Red);
                ColorDot.Fill = new SolidColorBrush(color);
                double max = slot.SizeRange().max;
                double d = 8 + 12 * Math.Sqrt(Math.Clamp(brush.Size / max, 0, 1));
                ColorDot.Width = ColorDot.Height = d;

                BtnUndo.IsEnabled = _c.Undo.CanUndo;
                BtnRedo.IsEnabled = _c.Undo.CanRedo;
                BtnHide.IsChecked = st.InkHidden;
                Ui.SetIcon(BtnHide, Ui.Icon(st.InkHidden ? "EyeOff" : "Eye"));
                BtnWhiteboard.IsChecked = st.Board == BoardMode.Whiteboard;
                BtnBlackboard.IsChecked = st.Board == BoardMode.Blackboard;
                BtnFade.IsChecked = s.FadingInk;
                BtnHalo.IsChecked = s.CursorHalo;

                Shell.Visibility = s.ToolbarCollapsed ? Visibility.Collapsed : Visibility.Visible;
                Mini.Visibility = s.ToolbarCollapsed ? Visibility.Visible : Visibility.Collapsed;
                MiniBadge.Visibility = t == Tool.Cursor ? Visibility.Collapsed : Visibility.Visible;
                MiniBadgeIcon.Data = Ui.Icon(t == Tool.Cursor ? "Cursor" : t.ToString());
                Mini.ToolTip = t == Tool.Cursor ? "Penny — click to open, drag to move" : $"Penny — {t.DisplayName()} (click to open)";

                if (ColorPopup.IsOpen) PrepareColorPopup();
            }
            finally { _syncing = false; }
        }

        public void UpdateTooltips()
        {
            var s = _c.Settings;
            string Tip(string text, HotkeyAction a)
            {
                var hk = s.GetHotkey(a);
                return hk.IsEmpty ? text : $"{text}    {hk}";
            }
            BtnCursor.ToolTip = Tip("Cursor mode — use your apps, keep the ink", HotkeyAction.CursorMode);
            BtnPen.ToolTip = Tip("Pen", HotkeyAction.Pen);
            BtnHighlighter.ToolTip = Tip("Highlighter", HotkeyAction.Highlighter);
            BtnEraser.ToolTip = Tip("Eraser", HotkeyAction.Eraser);
            BtnShape.ToolTip = "Shapes and arrows — click to choose";
            BtnText.ToolTip = Tip("Text", HotkeyAction.Text);
            BtnColor.ToolTip = "Colour and size";
            BtnUndo.ToolTip = Tip("Undo", HotkeyAction.Undo);
            BtnRedo.ToolTip = Tip("Redo", HotkeyAction.Redo);
            BtnClear.ToolTip = Tip("Clear all ink", HotkeyAction.Clear);
            BtnHide.ToolTip = Tip("Hide / show ink", HotkeyAction.ToggleInk);
            BtnWhiteboard.ToolTip = Tip("Whiteboard", HotkeyAction.Whiteboard);
            BtnBlackboard.ToolTip = Tip("Blackboard", HotkeyAction.Blackboard);
            BtnFade.ToolTip = Tip("Fading ink — marks fade as you talk", HotkeyAction.FadingInk);
            BtnHalo.ToolTip = Tip("Highlighted cursor", HotkeyAction.CursorHalo);
            BtnShot.ToolTip = "Screenshot";
            BtnSettings.ToolTip = "Settings";
            BtnCollapse.ToolTip = "Collapse toolbar (double-click the logo too)";
            BtnClose.ToolTip = "Close Penny";
            Ui.SetHint(OptLine, s.GetHotkey(HotkeyAction.Line).ToString());
            Ui.SetHint(OptArrow, s.GetHotkey(HotkeyAction.Arrow).ToString());
            Ui.SetHint(OptRect, s.GetHotkey(HotkeyAction.Rectangle).ToString());
            Ui.SetHint(OptEllipse, s.GetHotkey(HotkeyAction.Ellipse).ToString());
            Ui.SetHint(ShotRegion, s.GetHotkey(HotkeyAction.ScreenshotRegion).ToString());
            Ui.SetHint(ShotScreen, s.GetHotkey(HotkeyAction.ScreenshotScreen).ToString());
            Ui.SetHint(ShotAll, s.GetHotkey(HotkeyAction.ScreenshotAll).ToString());
        }

        public void CloseFlyouts()
        {
            ShapePopup.IsOpen = false;
            ColorPopup.IsOpen = false;
            ShotPopup.IsOpen = false;
        }

        // ================================================================== layout

        public void ApplyLayout()
        {
            var s = _c.Settings;
            bool horizontal = s.ToolbarHorizontal;
            Stack.Orientation = horizontal ? Orientation.Horizontal : Orientation.Vertical;
            foreach (var sep in new[] { Sep1, Sep2, Sep3, Sep4 })
            {
                if (horizontal) { sep.Width = 1; sep.Height = double.NaN; sep.Margin = new Thickness(4, 7, 4, 7); }
                else { sep.Height = 1; sep.Width = double.NaN; sep.Margin = new Thickness(7, 4, 7, 4); }
            }
            var placement = horizontal ? PlacementMode.Bottom : PlacementMode.Right;
            ShapePopup.Placement = ColorPopup.Placement = ShotPopup.Placement = placement;
            Zoom.ScaleX = Zoom.ScaleY = s.ToolbarScale;
            Dispatcher.BeginInvoke(new Action(FitToScreen), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        /// <summary>Shrink the toolbar if it would not fit on a small screen.</summary>
        private void FitToScreen()
        {
            if (_fitting || _hwnd == IntPtr.Zero || !IsVisible) return;
            _fitting = true;
            try
            {
                var work = WF.Screen.FromHandle(_hwnd).WorkingArea;
                double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
                double wanted = _c.Settings.ToolbarScale;
                Zoom.ScaleX = Zoom.ScaleY = wanted;
                UpdateLayout();
                double h = ActualHeight * dpi, w = ActualWidth * dpi;
                double fit = Math.Min(work.Height / Math.Max(1, h), work.Width / Math.Max(1, w));
                if (fit < 1)
                {
                    double z = Math.Max(0.55, wanted * fit * 0.98);
                    Zoom.ScaleX = Zoom.ScaleY = z;
                    UpdateLayout();
                }
                KeepOnScreen();
            }
            finally { _fitting = false; }
        }

        public void RestorePosition()
        {
            var s = _c.Settings;
            if (_hwnd == IntPtr.Zero) return;
            if (!double.IsNaN(s.ToolbarLeft) && !double.IsNaN(s.ToolbarTop))
            {
                Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, (int)s.ToolbarLeft, (int)s.ToolbarTop, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
                KeepOnScreen();
            }
            else
            {
                // First run: middle of the right edge of the primary screen, like a pen tray.
                var work = WF.Screen.PrimaryScreen.WorkingArea;
                Native.GetWindowRect(_hwnd, out var r);
                int w = r.Right - r.Left, h = r.Bottom - r.Top;
                int x = work.Right - w - 4, y = work.Top + Math.Max(0, (work.Height - h) / 2);
                Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, x, y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
            }
        }

        /// <summary>Make sure the visible bar sits inside some screen's work area.</summary>
        private void KeepOnScreen()
        {
            if (_hwnd == IntPtr.Zero) return;
            Native.GetWindowRect(_hwnd, out var r);
            var rect = new System.Drawing.Rectangle(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
            var screen = WF.Screen.FromRectangle(rect);
            var work = screen.WorkingArea;
            int inset = (int)(14 * VisualTreeHelper.GetDpi(this).DpiScaleX);
            int x = Math.Clamp(rect.Left, work.Left - inset, Math.Max(work.Left - inset, work.Right - rect.Width + inset));
            int y = Math.Clamp(rect.Top, work.Top - inset, Math.Max(work.Top - inset, work.Bottom - rect.Height + inset));
            if (x != rect.Left || y != rect.Top)
                Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, x, y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        }

        /// <summary>After dragging: snap to nearby screen edges, then remember the spot.</summary>
        private void SnapAndSave()
        {
            if (_hwnd == IntPtr.Zero) return;
            Native.GetWindowRect(_hwnd, out var r);
            var rect = new System.Drawing.Rectangle(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
            var work = WF.Screen.FromRectangle(rect).WorkingArea;
            double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
            int inset = (int)(14 * dpi), gap = (int)(6 * dpi), snap = (int)(24 * dpi);
            int x = rect.Left, y = rect.Top;
            int visL = rect.Left + inset, visR = rect.Right - inset, visT = rect.Top + inset, visB = rect.Bottom - inset;
            if (Math.Abs(visL - work.Left) < snap) x = work.Left + gap - inset;
            else if (Math.Abs(work.Right - visR) < snap) x = work.Right - gap - rect.Width + inset;
            if (Math.Abs(visT - work.Top) < snap) y = work.Top + gap - inset;
            else if (Math.Abs(work.Bottom - visB) < snap) y = work.Bottom - gap - rect.Height + inset;
            if (x != rect.Left || y != rect.Top)
                Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, x, y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
            KeepOnScreen();
            Native.GetWindowRect(_hwnd, out r);
            _c.Settings.ToolbarLeft = r.Left;
            _c.Settings.ToolbarTop = r.Top;
            _c.SaveSettings();
        }

        /// <summary>The hex box needs keyboard focus, so let the toolbar activate while the colour flyout is open.</summary>
        private void AllowKeyboard()
        {
            if (_hwnd == IntPtr.Zero) return;
            Native.RemoveExStyle(_hwnd, Native.WS_EX_NOACTIVATE);
            Activate();
        }

        private void ColorPopup_Closed(object sender, EventArgs e)
        {
            if (_hwnd != IntPtr.Zero) Native.AddExStyle(_hwnd, Native.WS_EX_NOACTIVATE);
            PickerHost.Visibility = Visibility.Collapsed;
        }

        // ================================================================== dragging

        private void Grip_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2)
            {
                _c.ToggleCollapsed();
                return;
            }
            CloseFlyouts();
            try { DragMove(); } catch (InvalidOperationException) { }
            SnapAndSave();
        }

        private void Mini_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            Native.GetWindowRect(_hwnd, out var before);
            try { DragMove(); } catch (InvalidOperationException) { }
            Native.GetWindowRect(_hwnd, out var after);
            int moved = Math.Abs(after.Left - before.Left) + Math.Abs(after.Top - before.Top);
            if (moved < 4) _c.ToggleCollapsed();
            else SnapAndSave();
        }

        // ================================================================== tools

        private void Tool_Click(object sender, RoutedEventArgs e)
        {
            if (_syncing) return;
            if (sender is FrameworkElement fe && Enum.TryParse(fe.Tag as string, out Tool tool))
            {
                CloseFlyouts();
                _c.SetTool(tool);
            }
        }

        private void Shape_Click(object sender, RoutedEventArgs e)
        {
            if (!_c.State.Tool.IsShape()) _c.SetTool(_c.Settings.LastShape);
            else UpdateState();
            ColorPopup.IsOpen = ShotPopup.IsOpen = false;
            ShapePopup.IsOpen = true;
        }

        private void Shape_RightClick(object sender, MouseButtonEventArgs e)
        {
            ShapePopup.IsOpen = true;
            e.Handled = true;
        }

        private void ShapeOption_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && Enum.TryParse(fe.Tag as string, out Tool tool))
                _c.SetTool(tool);
            ShapePopup.IsOpen = false;
        }

        // ================================================================== colour & size

        private void BuildSwatches()
        {
            Swatches.Children.Clear();
            _swatches.Clear();
            for (int i = 0; i < Palette.Colors.Length; i++)
            {
                var col = Palette.Parse(Palette.Colors[i], Colors.Black);
                var b = MakeSwatch(col, Palette.Names[i]);
                Swatches.Children.Add(b);
                _swatches.Add((b, col));
            }
            RebuildCustomSwatches();
        }

        private Button MakeSwatch(Color col, string name)
        {
            var b = new Button
            {
                Style = (Style)FindResource("Penny.Swatch"),
                Background = new SolidColorBrush(col),
                ToolTip = name,
                Width = 31,
                Height = 31,
            };
            b.Click += (s, e) => { _c.SetColor(col); PrepareColorPopup(); };
            return b;
        }

        private void RebuildCustomSwatches()
        {
            CustomSwatches.Children.Clear();
            _swatches.RemoveAll(x => CustomSwatchTag.Equals(x.button.Tag));
            foreach (var hex in _c.Settings.CustomColors.Take(MaxCustomColors))
            {
                var col = Palette.Parse(hex, Colors.Black);
                var b = MakeSwatch(col, Palette.ToRgbHex(col) + " — right-click to remove");
                b.Tag = CustomSwatchTag;
                string captured = hex;
                b.MouseRightButtonUp += (s, e) =>
                {
                    _c.Settings.CustomColors.Remove(captured);
                    _c.SaveSettings();
                    RebuildCustomSwatches();
                    e.Handled = true;
                };
                CustomSwatches.Children.Add(b);
                _swatches.Add((b, col));
            }

            var plus = new Button
            {
                Style = (Style)FindResource("Penny.Swatch"),
                Background = Brushes.Transparent,
                ToolTip = "Pick a custom colour",
                Width = 31,
                Height = 31,
                Content = new Path
                {
                    Data = Ui.Icon("Plus"),
                    Stroke = (Brush)FindResource("Penny.Text"),
                    StrokeThickness = 2,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    Stretch = Stretch.Uniform,
                    Width = 10,
                    Height = 10,
                },
            };
            plus.Click += (s, e) =>
            {
                bool show = PickerHost.Visibility != Visibility.Visible;
                PickerHost.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
                if (show) Picker.SetColor(CurrentColor());
            };
            CustomSwatches.Children.Add(plus);
            if (ColorPopup.IsOpen) MarkSelectedSwatch();
        }

        private const string CustomSwatchTag = "custom";

        private BrushSlot CurrentSlot()
        {
            var t = _c.State.Tool;
            return t == Tool.Cursor ? BrushSlot.Pen : t.Slot();
        }

        private Color CurrentColor()
        {
            var slot = CurrentSlot();
            return Palette.Parse(_c.Settings.Brush(slot == BrushSlot.Eraser ? BrushSlot.Pen : slot).Color, Colors.Red);
        }

        private void Color_Click(object sender, RoutedEventArgs e)
        {
            bool open = !ColorPopup.IsOpen;
            ShapePopup.IsOpen = ShotPopup.IsOpen = false;
            if (open) PrepareColorPopup();
            ColorPopup.IsOpen = open;
        }

        private void PrepareColorPopup()
        {
            bool was = _syncing;
            _syncing = true;
            try
            {
                var slot = CurrentSlot();
                bool eraser = slot == BrushSlot.Eraser;
                ColorSection.Visibility = eraser ? Visibility.Collapsed : Visibility.Visible;
                ColorTitle.Text = slot switch
                {
                    BrushSlot.Highlighter => "HIGHLIGHTER COLOUR",
                    BrushSlot.Text => "TEXT COLOUR",
                    _ => _c.State.Tool.IsShape() ? "SHAPE COLOUR" : "PEN COLOUR",
                };
                SizeTitle.Text = eraser ? "ERASER SIZE" : slot == BrushSlot.Text ? "TEXT SIZE" : "SIZE";
                if (eraser && _c.Settings.EraseWholeStrokes) SizeTitle.Text = "ERASER SIZE (used for partial erasing)";

                var (min, max) = slot.SizeRange();
                double size = eraser ? _c.Settings.EraserSize : _c.Settings.Brush(slot).Size;
                if (!SizeSlider.IsMouseCaptureWithin)
                {
                    SizeSlider.Minimum = min;
                    SizeSlider.Maximum = max;
                    SizeSlider.Value = Math.Clamp(size, min, max);
                }
                UpdateSizePreview();

                SizePresets.Children.Clear();
                var presets = slot.Presets();
                foreach (var p in presets)
                {
                    double dot = 4 + 14 * (p - presets[0]) / Math.Max(1, presets[^1] - presets[0]);
                    var b = new Button
                    {
                        Width = 44,
                        Height = 30,
                        Margin = new Thickness(0, 0, 6, 0),
                        ToolTip = $"{p:0}",
                        Content = new Ellipse { Width = dot, Height = dot, Fill = (Brush)FindResource("Penny.Text") },
                    };
                    b.SetResourceReference(StyleProperty, "Penny.SmallButton");
                    double value = p;
                    b.Click += (s, e) => _c.SetSize(value);
                    SizePresets.Children.Add(b);
                }
                MarkSelectedSwatch();
            }
            finally { _syncing = was; }
        }

        private void MarkSelectedSwatch()
        {
            var cur = CurrentColor();
            var accent = (Brush)FindResource("Penny.Accent");
            foreach (var (button, color) in _swatches)
                button.BorderBrush = color.R == cur.R && color.G == cur.G && color.B == cur.B ? accent : Brushes.Transparent;
        }

        private void UpdateSizePreview()
        {
            double v = SizeSlider.Value;
            SizeValue.Text = v.ToString("0");
            var slot = CurrentSlot();
            double scale = slot == BrushSlot.Text ? 0.35 : 1;
            SizePreview.Width = SizePreview.Height = Math.Clamp(v * scale, 2, 38);
            SizePreview.Fill = slot == BrushSlot.Eraser
                ? new SolidColorBrush(Color.FromArgb(90, 255, 255, 255))
                : new SolidColorBrush(CurrentColor());
        }

        private void SizeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (SizeValue == null) return; // during InitializeComponent
            UpdateSizePreview();
            if (_syncing) return;
            _c.SetSize(Math.Round(e.NewValue));
        }

        // ================================================================== actions

        private void Undo_Click(object sender, RoutedEventArgs e) => _c.PerformUndo();
        private void Redo_Click(object sender, RoutedEventArgs e) => _c.PerformRedo();
        private void Clear_Click(object sender, RoutedEventArgs e) => _c.ClearAll();
        private void Hide_Click(object sender, RoutedEventArgs e) => _c.ToggleInkHidden();
        private void Whiteboard_Click(object sender, RoutedEventArgs e) => _c.ToggleBoard(BoardMode.Whiteboard);
        private void Blackboard_Click(object sender, RoutedEventArgs e) => _c.ToggleBoard(BoardMode.Blackboard);
        private void Fade_Click(object sender, RoutedEventArgs e) => _c.ToggleFading();
        private void Halo_Click(object sender, RoutedEventArgs e) => _c.ToggleHalo();
        private void Settings_Click(object sender, RoutedEventArgs e) { CloseFlyouts(); _c.OpenSettings(); }
        private void Collapse_Click(object sender, RoutedEventArgs e) { CloseFlyouts(); _c.ToggleCollapsed(); }
        private void Close_Click(object sender, RoutedEventArgs e) => _c.Exit();

        private void Shot_Click(object sender, RoutedEventArgs e)
        {
            ShapePopup.IsOpen = ColorPopup.IsOpen = false;
            ShotPopup.IsOpen = !ShotPopup.IsOpen;
        }

        private void ShotRegion_Click(object sender, RoutedEventArgs e) { ShotPopup.IsOpen = false; _c.TakeScreenshot(ScreenshotKind.Region); }
        private void ShotScreen_Click(object sender, RoutedEventArgs e) { ShotPopup.IsOpen = false; _c.TakeScreenshot(ScreenshotKind.CurrentScreen); }
        private void ShotAll_Click(object sender, RoutedEventArgs e) { ShotPopup.IsOpen = false; _c.TakeScreenshot(ScreenshotKind.AllScreens); }
        private void ShotFolder_Click(object sender, RoutedEventArgs e) { ShotPopup.IsOpen = false; _c.OpenScreenshotFolder(); }
    }
}
