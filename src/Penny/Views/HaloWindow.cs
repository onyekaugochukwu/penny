using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace Penny
{
    /// <summary>Highlighted cursor: a soft glowing halo that follows the mouse, with optional click rings.</summary>
    public sealed class HaloWindow : Window
    {
        private const double Pad = 1.6; // window is larger than the halo so click rings can grow

        private readonly Ellipse _halo;
        private readonly Ellipse _ring;
        private readonly ScaleTransform _ringScale = new ScaleTransform(1, 1);
        private IntPtr _hwnd;
        private int _lastX = int.MinValue, _lastY = int.MinValue, _lastSize;
        private bool _leftWasDown, _rightWasDown;
        private bool _running;

        public double Diameter { get; set; } = 64;
        public bool ShowClicks { get; set; } = true;
        public Color HaloColor { get; private set; } = Colors.Yellow;
        public double HaloOpacity { get; private set; } = 0.45;

        public HaloWindow()
        {
            Title = "Penny cursor halo";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            ShowActivated = false;
            Focusable = false;
            IsHitTestVisible = false;
            Width = 100;
            Height = 100;
            Left = -10000;
            Top = -10000;

            var grid = new Grid();
            _halo = new Ellipse { Stretch = Stretch.Fill };
            _ring = new Ellipse
            {
                Stretch = Stretch.Fill,
                StrokeThickness = 3,
                Opacity = 0,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = _ringScale,
            };
            // Halo occupies the middle 1/Pad of the window.
            grid.Children.Add(new Viewbox
            {
                Stretch = Stretch.Uniform,
                Child = new Grid
                {
                    Width = 100 * Pad,
                    Height = 100 * Pad,
                    Children =
                    {
                        new Grid { Width = 100, Height = 100, Children = { _halo } },
                        new Grid { Width = 100, Height = 100, Children = { _ring } },
                    },
                },
            });
            Content = grid;
            SetColor(HaloColor, HaloOpacity);
        }

        public void SetColor(Color c, double opacity)
        {
            HaloColor = c;
            HaloOpacity = opacity;
            var center = Color.FromArgb((byte)(255 * opacity), c.R, c.G, c.B);
            var edge = Color.FromArgb(0, c.R, c.G, c.B);
            var brush = new RadialGradientBrush();
            brush.GradientStops.Add(new GradientStop(center, 0));
            brush.GradientStops.Add(new GradientStop(center, 0.62));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(255 * opacity * 0.5), c.R, c.G, c.B), 0.82));
            brush.GradientStops.Add(new GradientStop(edge, 1));
            brush.Freeze();
            _halo.Fill = brush;
            _ring.Stroke = new SolidColorBrush(Color.FromArgb(230, c.R, c.G, c.B));
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            _hwnd = new WindowInteropHelper(this).Handle;
            Native.AddExStyle(_hwnd, Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | Native.WS_EX_LAYERED);
        }

        public void Start()
        {
            if (_running) return;
            if (!IsVisible) Show();
            _running = true;
            _lastX = int.MinValue;
            CompositionTarget.Rendering += OnFrame;
        }

        public void Stop()
        {
            if (!_running) return;
            _running = false;
            CompositionTarget.Rendering -= OnFrame;
            Hide();
        }

        private void OnFrame(object sender, EventArgs e)
        {
            if (_hwnd == IntPtr.Zero || !Native.GetCursorPos(out var p)) return;
            double scale = Native.ScaleAt(p.X, p.Y);
            int size = (int)Math.Round(Diameter * Pad * scale);
            if (p.X != _lastX || p.Y != _lastY || size != _lastSize)
            {
                _lastX = p.X; _lastY = p.Y; _lastSize = size;
                Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, p.X - size / 2, p.Y - size / 2, size, size, Native.SWP_NOACTIVATE);
            }

            if (!ShowClicks) return;
            bool left = (Native.GetAsyncKeyState(Native.VK_LBUTTON) & 0x8000) != 0;
            bool right = (Native.GetAsyncKeyState(Native.VK_RBUTTON) & 0x8000) != 0;
            if (left && !_leftWasDown) Pulse(HaloColor);
            if (right && !_rightWasDown) Pulse(Color.FromRgb(0x42, 0xA5, 0xF5));
            _leftWasDown = left;
            _rightWasDown = right;
        }

        private void Pulse(Color c)
        {
            _ring.Stroke = new SolidColorBrush(Color.FromArgb(235, c.R, c.G, c.B));
            var dur = new Duration(TimeSpan.FromMilliseconds(420));
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            _ringScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.55, Pad * 0.98, dur) { EasingFunction = ease });
            _ringScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.55, Pad * 0.98, dur) { EasingFunction = ease });
            _ring.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0, dur));
        }
    }
}
