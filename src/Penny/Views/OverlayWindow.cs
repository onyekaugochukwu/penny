using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using WF = System.Windows.Forms;

namespace Penny
{
    /// <summary>
    /// A transparent, always-on-top sheet of glass covering one monitor. Holds that monitor's ink.
    /// In cursor mode it is click-through; in drawing modes it captures pen, touch and mouse.
    /// </summary>
    public sealed class OverlayWindow : Window
    {
        private static readonly FontFamily TextFont = new FontFamily("Segoe UI");
        private const string TextTag = "penny-text";

        private readonly PennyController _c;
        private readonly Border _board;
        private IntPtr _hwnd;
        private bool _clickThrough = true;
        private Tool _tool = Tool.Cursor;
        private int _suppress;
        private bool _gestureOpen;

        // Shape drawing
        private Stroke _shape;
        private Point _shapeStart;
        private Tool _shapeTool;

        // Text editing
        private TextBox _editor;
        private TextBlock _editing;

        public WF.Screen Screen { get; private set; }
        public InkCanvas Ink { get; }
        public IntPtr Handle => _hwnd;
        public bool IsEditingText => _editor != null;

        public OverlayWindow(PennyController controller, WF.Screen screen)
        {
            _c = controller;
            Screen = screen;

            Title = "Penny ink";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            ShowActivated = false;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = screen.Bounds.Left;
            Top = screen.Bounds.Top;
            Width = 200;
            Height = 200;

            // Alpha=1 everywhere so the layered window receives input over "empty" areas in draw mode.
            var root = new Grid { Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)) };
            _board = new Border { Background = null, IsHitTestVisible = false };
            Ink = new InkCanvas
            {
                Background = Brushes.Transparent,
                UseCustomCursor = true,
                EditingMode = InkCanvasEditingMode.None,
                EditingModeInverted = InkCanvasEditingMode.EraseByStroke,
            };
            root.Children.Add(_board);
            root.Children.Add(Ink);
            Content = root;

            Ink.Strokes.StrokesChanged += OnStrokesChanged;
            Ink.PreviewMouseLeftButtonDown += OnPreviewDown;
            Ink.PreviewMouseMove += OnPreviewMove;
            Ink.PreviewMouseLeftButtonUp += OnPreviewUp;
            Ink.LostMouseCapture += (s, e) => { if (_shape != null && Mouse.LeftButton == MouseButtonState.Released) FinishShape(); };
            Ink.PreviewStylusDown += (s, e) => BeginGesture();
            Ink.PreviewStylusUp += (s, e) => Dispatcher.BeginInvoke(new Action(EndGesture), DispatcherPriority.Input);
            Ink.PreviewMouseWheel += OnWheel;
            PreviewKeyDown += OnKeyDown;
            Activated += (s, e) => _c.RaiseFloatingWindows();
            Deactivated += (s, e) => EndGesture();
            DpiChanged += (s, e) => Dispatcher.BeginInvoke(new Action(() => { PlaceOnScreen(); RefreshCursor(); }));
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            _hwnd = new WindowInteropHelper(this).Handle;
            Native.AddExStyle(_hwnd, Native.WS_EX_TOOLWINDOW | (_clickThrough ? Native.WS_EX_TRANSPARENT : 0));
            PlaceOnScreen();
        }

        public void MoveTo(WF.Screen screen)
        {
            Screen = screen;
            PlaceOnScreen();
        }

        /// <summary>Cover the monitor exactly, in physical pixels (works for any DPI mix).</summary>
        public void PlaceOnScreen()
        {
            if (_hwnd == IntPtr.Zero) return;
            var b = Screen.Bounds;
            Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, b.Left, b.Top, b.Width, b.Height, Native.SWP_NOACTIVATE);
        }

        // ------------------------------------------------------------------ modes

        public void SetClickThrough(bool through)
        {
            _clickThrough = through;
            if (_hwnd == IntPtr.Zero) return;
            if (through) Native.AddExStyle(_hwnd, Native.WS_EX_TRANSPARENT);
            else Native.RemoveExStyle(_hwnd, Native.WS_EX_TRANSPARENT);
        }

        public void SetBoard(BoardMode mode)
        {
            var s = _c.Settings;
            _board.Background = mode switch
            {
                BoardMode.Whiteboard => new SolidColorBrush(Palette.Parse(s.WhiteboardColor, Colors.White)),
                BoardMode.Blackboard => new SolidColorBrush(Palette.Parse(s.BlackboardColor, Color.FromRgb(0x1E, 0x26, 0x22))),
                _ => null,
            };
        }

        public void SetInkVisible(bool visible)
        {
            Ink.Visibility = visible ? Visibility.Visible : Visibility.Hidden;
        }

        public void ApplyTool(Tool tool)
        {
            if (tool != Tool.Text) CommitText();
            if (_shape != null) CancelShape();
            _tool = tool;
            var s = _c.Settings;

            switch (tool)
            {
                case Tool.Pen:
                {
                    var b = s.Pen;
                    Ink.DefaultDrawingAttributes = new DrawingAttributes
                    {
                        Color = Palette.Parse(b.Color, Colors.Red),
                        Width = b.Size,
                        Height = b.Size,
                        FitToCurve = s.SmoothInk,
                        IgnorePressure = !s.PressureEnabled,
                        StylusTip = StylusTip.Ellipse,
                        IsHighlighter = false,
                    };
                    Ink.EditingMode = InkCanvasEditingMode.Ink;
                    break;
                }
                case Tool.Highlighter:
                {
                    var b = s.Highlighter;
                    Ink.DefaultDrawingAttributes = new DrawingAttributes
                    {
                        Color = Palette.Parse(b.Color, Colors.Yellow),
                        Width = Math.Max(2, b.Size * 0.35),
                        Height = b.Size,
                        FitToCurve = s.SmoothInk,
                        IgnorePressure = true,
                        StylusTip = StylusTip.Rectangle,
                        IsHighlighter = true,
                    };
                    Ink.EditingMode = InkCanvasEditingMode.Ink;
                    break;
                }
                case Tool.Eraser:
                    Ink.EraserShape = new EllipseStylusShape(s.EraserSize, s.EraserSize);
                    Ink.EditingMode = s.EraseWholeStrokes ? InkCanvasEditingMode.EraseByStroke : InkCanvasEditingMode.EraseByPoint;
                    break;
                default:
                    Ink.EditingMode = InkCanvasEditingMode.None;
                    break;
            }
            RefreshCursor();
        }

        public void RefreshCursor()
        {
            var s = _c.Settings;
            double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
            var slot = _tool.Slot();
            var brush = s.Brush(slot);
            var color = Palette.Parse(brush.Color, Colors.Red);
            Ink.Cursor = CursorFactory.For(_tool, color, brush.Size, s.EraserSize, s.EraseWholeStrokes, scale);
        }

        // ------------------------------------------------------------------ recording

        private void OnStrokesChanged(object sender, StrokeCollectionChangedEventArgs e)
        {
            if (_suppress > 0 || _c.Undo.IsApplying) return;
            _c.Undo.RecordStrokes(Ink, e.Added, e.Removed);
            if (_c.Settings.FadingInk)
                foreach (var st in e.Added) _c.Fader.Track(Ink, st);
        }

        private void BeginGesture()
        {
            if (_gestureOpen) return;
            _gestureOpen = true;
            _c.Undo.BeginGroup();
        }

        private void EndGesture()
        {
            if (!_gestureOpen) return;
            _gestureOpen = false;
            _c.Undo.EndGroup();
        }

        public void ClearInk()
        {
            CommitText();
            if (_shape != null) CancelShape();
            var elements = Ink.Children.OfType<UIElement>().ToList();
            if (elements.Count > 0)
            {
                _c.Undo.RecordElements(Ink, null, elements);
                _c.Undo.Silently(() => Ink.Children.Clear());
            }
            if (Ink.Strokes.Count > 0) Ink.Strokes.Clear(); // recorded through StrokesChanged
        }

        public bool HasInk => Ink.Strokes.Count > 0 || Ink.Children.Count > 0;

        // ------------------------------------------------------------------ pointer input

        private void OnPreviewDown(object sender, MouseButtonEventArgs e)
        {
            var p = e.GetPosition(Ink);

            if (_tool == Tool.Text)
            {
                if (_editor != null && e.OriginalSource is DependencyObject d && IsInside(_editor, d)) return;
                var hit = TextAt(p);
                CommitText();
                BeginText(p, hit);
                e.Handled = true;
                return;
            }

            BeginGesture();

            if (_tool.IsShape())
            {
                StartShape(p);
                e.Handled = true;
            }
            else if (_tool == Tool.Eraser)
            {
                EraseTextAt(p);
            }
        }

        private void OnPreviewMove(object sender, MouseEventArgs e)
        {
            var p = e.GetPosition(Ink);
            if (_shape != null)
            {
                UpdateShape(p);
                e.Handled = true;
            }
            else if (_tool == Tool.Eraser && e.LeftButton == MouseButtonState.Pressed)
            {
                EraseTextAt(p);
            }
        }

        private void OnPreviewUp(object sender, MouseButtonEventArgs e)
        {
            if (_shape != null)
            {
                UpdateShape(e.GetPosition(Ink));
                FinishShape();
                e.Handled = true;
            }
            // Let InkCanvas finish the stroke / erase first so it joins this undo step.
            Dispatcher.BeginInvoke(new Action(EndGesture), DispatcherPriority.Input);
        }

        private void OnWheel(object sender, MouseWheelEventArgs e)
        {
            if (!_c.Settings.WheelChangesSize || _tool == Tool.Cursor || _editor != null) return;
            _c.AdjustSize(e.Delta > 0 ? +1 : -1);
            e.Handled = true;
        }

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (_editor != null) return; // the text box handles its own keys
            bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
            if (e.Key == Key.Escape)
            {
                _c.SetTool(Tool.Cursor);
                e.Handled = true;
            }
            else if (ctrl && e.Key == Key.Z)
            {
                if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) _c.PerformRedo(); else _c.PerformUndo();
                e.Handled = true;
            }
            else if (ctrl && e.Key == Key.Y)
            {
                _c.PerformRedo();
                e.Handled = true;
            }
        }

        // ------------------------------------------------------------------ shapes

        private void StartShape(Point p)
        {
            var b = _c.Settings.Pen;
            _shapeTool = _tool;
            _shapeStart = p;
            var attrs = new DrawingAttributes
            {
                Color = Palette.Parse(b.Color, Colors.Red),
                Width = b.Size,
                Height = b.Size,
                FitToCurve = false,
                IgnorePressure = true,
                StylusTip = StylusTip.Ellipse,
            };
            _shape = new Stroke(ShapeBuilder.Build(_shapeTool, p, p, b.Size, false), attrs);
            _suppress++;
            try { Ink.Strokes.Add(_shape); }
            finally { _suppress--; }
            Ink.CaptureMouse();
        }

        private void UpdateShape(Point p)
        {
            if (_shape == null) return;
            var mods = Keyboard.Modifiers;
            if (mods.HasFlag(ModifierKeys.Shift)) p = ShapeBuilder.Constrain(_shapeTool, _shapeStart, p);
            bool fromCenter = mods.HasFlag(ModifierKeys.Control) && (_shapeTool is Tool.Rectangle or Tool.Ellipse);
            _shape.StylusPoints = ShapeBuilder.Build(_shapeTool, _shapeStart, p, _shape.DrawingAttributes.Width, fromCenter);
        }

        private void FinishShape()
        {
            var shape = _shape;
            if (shape == null) return;
            _shape = null;
            if (Ink.IsMouseCaptured) Ink.ReleaseMouseCapture();

            var bounds = shape.GetBounds();
            if (bounds.Width < 4 && bounds.Height < 4)
            {
                _suppress++;
                try { Ink.Strokes.Remove(shape); }
                finally { _suppress--; }
                return;
            }
            _c.Undo.RecordStrokes(Ink, new[] { shape }, null);
            if (_c.Settings.FadingInk) _c.Fader.Track(Ink, shape);
        }

        private void CancelShape()
        {
            var shape = _shape;
            _shape = null;
            if (shape == null) return;
            if (Ink.IsMouseCaptured) Ink.ReleaseMouseCapture();
            _suppress++;
            try { Ink.Strokes.Remove(shape); }
            finally { _suppress--; }
        }

        // ------------------------------------------------------------------ text

        private static bool IsInside(DependencyObject container, DependencyObject d)
        {
            while (d != null)
            {
                if (d == container) return true;
                d = d is Visual || d is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
            }
            return false;
        }

        private TextBlock TextAt(Point p)
        {
            for (int i = Ink.Children.Count - 1; i >= 0; i--)
            {
                if (Ink.Children[i] is TextBlock tb && tb.Visibility == Visibility.Visible && (tb.Tag as string) == TextTag)
                {
                    var r = new Rect(InkCanvas.GetLeft(tb), InkCanvas.GetTop(tb), tb.ActualWidth, tb.ActualHeight);
                    r.Inflate(4, 4);
                    if (r.Contains(p)) return tb;
                }
            }
            return null;
        }

        private void EraseTextAt(Point p)
        {
            var tb = TextAt(p);
            if (tb == null) return;
            _c.Undo.RecordElements(Ink, null, new[] { tb });
            _c.Undo.Silently(() => Ink.Children.Remove(tb));
        }

        private void BeginText(Point p, TextBlock existing)
        {
            var b = _c.Settings.Text;
            var color = Palette.Parse(b.Color, Colors.Red);

            _editing = existing;
            _editor = new TextBox
            {
                Style = (Style)FindResource("Penny.InkTextBox"),
                Text = existing?.Text ?? "",
                FontSize = existing?.FontSize ?? b.Size,
                Foreground = existing?.Foreground ?? new SolidColorBrush(color),
                CaretBrush = existing?.Foreground ?? new SolidColorBrush(color),
                FontFamily = TextFont,
                FontWeight = FontWeights.SemiBold,
            };

            double left, top;
            if (existing != null)
            {
                left = InkCanvas.GetLeft(existing);
                top = InkCanvas.GetTop(existing);
                existing.Visibility = Visibility.Hidden;
            }
            else
            {
                left = p.X - 6;
                top = p.Y - _editor.FontSize * 0.75;
            }
            InkCanvas.SetLeft(_editor, left);
            InkCanvas.SetTop(_editor, top);

            _editor.PreviewKeyDown += OnEditorKey;
            _editor.LostKeyboardFocus += (s, e) =>
            {
                // Clicking the toolbar etc. finishes the text.
                if (s == _editor) Dispatcher.BeginInvoke(new Action(() => { if (s == _editor && !_editor.IsKeyboardFocusWithin) CommitText(); }), DispatcherPriority.Input);
            };

            _c.Undo.Silently(() => Ink.Children.Add(_editor));

            Activate();
            var ed = _editor;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (ed != _editor) return;
                ed.Focus();
                Keyboard.Focus(ed);
                ed.CaretIndex = ed.Text.Length;
            }), DispatcherPriority.Input);
        }

        /// <summary>Colour/size changed while typing: update the live text.</summary>
        public void RestyleEditor()
        {
            if (_editor == null || _tool != Tool.Text) return;
            var b = _c.Settings.Text;
            var brush = new SolidColorBrush(Palette.Parse(b.Color, Colors.Red));
            _editor.Foreground = brush;
            _editor.CaretBrush = brush;
            _editor.FontSize = b.Size;
        }

        private void OnEditorKey(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape || (e.Key == Key.Return && !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)))
            {
                CommitText();
                e.Handled = true;
            }
        }

        public void CommitText()
        {
            var ed = _editor;
            if (ed == null) return;
            _editor = null;
            var original = _editing;
            _editing = null;

            string text = (ed.Text ?? "").TrimEnd('\r', '\n', ' ', '\t');
            _c.Undo.Silently(() => Ink.Children.Remove(ed));

            if (original != null)
            {
                original.Visibility = Visibility.Visible;
                if (text == original.Text) return;
                TextBlock replacement = text.Length > 0 ? MakeText(text, ed) : null;
                _c.Undo.Silently(() =>
                {
                    Ink.Children.Remove(original);
                    if (replacement != null) Ink.Children.Add(replacement);
                });
                _c.Undo.RecordElements(Ink, replacement != null ? new UIElement[] { replacement } : null, new UIElement[] { original });
                if (replacement != null && _c.Settings.FadingInk) _c.Fader.Track(Ink, replacement);
            }
            else if (text.Length > 0)
            {
                var tb = MakeText(text, ed);
                _c.Undo.Silently(() => Ink.Children.Add(tb));
                _c.Undo.RecordElements(Ink, new UIElement[] { tb }, null);
                if (_c.Settings.FadingInk) _c.Fader.Track(Ink, tb);
            }
        }

        private static TextBlock MakeText(string text, TextBox from)
        {
            var tb = new TextBlock
            {
                Text = text,
                Tag = TextTag,
                FontSize = from.FontSize,
                FontFamily = from.FontFamily,
                FontWeight = from.FontWeight,
                Foreground = from.Foreground,
                Padding = new Thickness(6, 2, 6, 2),
            };
            InkCanvas.SetLeft(tb, InkCanvas.GetLeft(from));
            InkCanvas.SetTop(tb, InkCanvas.GetTop(from));
            return tb;
        }
    }
}
