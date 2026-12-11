using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using D = System.Drawing;
using WF = System.Windows.Forms;

namespace Penny
{
    /// <summary>
    /// Shows a frozen copy of one monitor; drag to pick an area. Click without dragging to take the whole screen.
    /// </summary>
    public sealed class RegionSelectWindow : Window
    {
        private readonly D.Rectangle _bounds;
        private readonly Canvas _canvas;
        private readonly Path _dim;
        private readonly Rectangle _frame;
        private readonly Border _label;
        private readonly TextBlock _labelText;
        private IntPtr _hwnd;
        private Point? _start;

        /// <summary>Raised with the chosen rectangle in physical screen pixels, or null when cancelled.</summary>
        public event Action<RegionSelectWindow, D.Rectangle?> Finished;

        public D.Bitmap Frozen { get; }
        public D.Rectangle ScreenBounds => _bounds;

        public RegionSelectWindow(WF.Screen screen, D.Bitmap frozen)
        {
            _bounds = screen.Bounds;
            Frozen = frozen;

            Title = "Penny screenshot";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = _bounds.Left;
            Top = _bounds.Top;
            Width = 200;
            Height = 200;
            Cursor = Cursors.Cross;
            Background = Brushes.Black;

            var grid = new Grid();
            grid.Children.Add(new Image { Source = ScreenCapture.ToBitmapSource(frozen), Stretch = Stretch.Fill });
            _canvas = new Canvas { Background = Brushes.Transparent };
            _dim = new Path { Fill = new SolidColorBrush(Color.FromArgb(110, 0, 0, 0)), IsHitTestVisible = false };
            _frame = new Rectangle
            {
                Stroke = (Brush)Application.Current.FindResource("Penny.Accent"),
                StrokeThickness = 2,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
            };
            _labelText = new TextBlock { Foreground = Brushes.White, FontFamily = new FontFamily("Segoe UI"), FontSize = 12 };
            _label = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(220, 28, 29, 32)),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(7, 3, 7, 3),
                Child = _labelText,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
            };
            var hint = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(225, 28, 29, 32)),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14, 8, 14, 8),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 24, 0, 0),
                IsHitTestVisible = false,
                Child = new TextBlock
                {
                    Text = "Drag to capture an area  ·  Click to capture this screen  ·  Esc to cancel",
                    Foreground = Brushes.White,
                    FontFamily = new FontFamily("Segoe UI"),
                    FontSize = 13,
                },
            };
            _canvas.Children.Add(_dim);
            _canvas.Children.Add(_frame);
            _canvas.Children.Add(_label);
            grid.Children.Add(_canvas);
            grid.Children.Add(hint);
            Content = grid;

            Loaded += (s, e) => UpdateDim(null);
            SizeChanged += (s, e) => UpdateDim(CurrentRect);
            MouseLeftButtonDown += OnDown;
            MouseMove += OnMove;
            MouseLeftButtonUp += OnUp;
            MouseRightButtonUp += (s, e) => Finish(null);
            KeyDown += (s, e) => { if (e.Key == Key.Escape) Finish(null); };
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            _hwnd = new WindowInteropHelper(this).Handle;
            Native.AddExStyle(_hwnd, Native.WS_EX_TOOLWINDOW);
            Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, _bounds.Left, _bounds.Top, _bounds.Width, _bounds.Height, 0);
            DpiChanged += (s, a) => Dispatcher.BeginInvoke(new Action(() =>
                Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, _bounds.Left, _bounds.Top, _bounds.Width, _bounds.Height, 0)));
        }

        private Point _end;
        private Rect? CurrentRect => _start is Point s ? new Rect(s, _end) : (Rect?)null;

        private void OnDown(object sender, MouseButtonEventArgs e)
        {
            _start = e.GetPosition(_canvas);
            _end = _start.Value;
            CaptureMouse();
        }

        private void OnMove(object sender, MouseEventArgs e)
        {
            if (_start == null) return;
            _end = e.GetPosition(_canvas);
            UpdateDim(CurrentRect);
        }

        private void OnUp(object sender, MouseButtonEventArgs e)
        {
            if (_start == null) return;
            _end = e.GetPosition(_canvas);
            ReleaseMouseCapture();
            var r = CurrentRect.Value;
            _start = null;
            if (r.Width < 4 || r.Height < 4)
            {
                Finish(_bounds); // a click = this whole screen
                return;
            }
            Finish(ToPhysical(r));
        }

        private D.Rectangle ToPhysical(Rect r)
        {
            double sx = _bounds.Width / Math.Max(1, ActualWidth), sy = _bounds.Height / Math.Max(1, ActualHeight);
            int x = (int)Math.Round(r.X * sx), y = (int)Math.Round(r.Y * sy);
            int w = (int)Math.Round(r.Width * sx), h = (int)Math.Round(r.Height * sy);
            return new D.Rectangle(_bounds.Left + x, _bounds.Top + y, Math.Max(1, w), Math.Max(1, h));
        }

        private void UpdateDim(Rect? sel)
        {
            var all = new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight));
            if (sel is Rect r && r.Width > 0 && r.Height > 0)
            {
                _dim.Data = new CombinedGeometry(GeometryCombineMode.Exclude, all, new RectangleGeometry(r));
                _frame.Visibility = Visibility.Visible;
                Canvas.SetLeft(_frame, r.X - 1);
                Canvas.SetTop(_frame, r.Y - 1);
                _frame.Width = r.Width + 2;
                _frame.Height = r.Height + 2;
                var px = ToPhysical(r);
                _labelText.Text = $"{px.Width} × {px.Height}";
                _label.Visibility = Visibility.Visible;
                Canvas.SetLeft(_label, r.X);
                Canvas.SetTop(_label, r.Y > 30 ? r.Y - 28 : r.Bottom + 6);
            }
            else
            {
                _dim.Data = all;
                _frame.Visibility = Visibility.Collapsed;
                _label.Visibility = Visibility.Collapsed;
            }
        }

        private bool _done;
        private void Finish(D.Rectangle? result)
        {
            if (_done) return;
            _done = true;
            Finished?.Invoke(this, result);
        }
    }
}
