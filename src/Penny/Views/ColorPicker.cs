using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Penny
{
    /// <summary>Compact HSV colour picker: saturation/value square, hue bar, hex box.</summary>
    public sealed class ColorPicker : UserControl
    {
        private const double W = 248, H = 124, HueH = 14;

        private readonly Border _svBase;
        private readonly Canvas _svCanvas;
        private readonly Ellipse _svThumb;
        private readonly Canvas _hueCanvas;
        private readonly Border _hueThumb;
        private readonly Border _preview;
        private readonly TextBox _hex;
        private bool _updating;

        private double _h, _s = 1, _v = 1;

        public event Action<Color> ColorChanged;
        public event Action<Color> SaveRequested;
        public event Action HexFocusRequested;

        public Color Color => FromHsv(_h, _s, _v);

        public ColorPicker()
        {
            var root = new StackPanel();

            // Saturation / value square
            _svBase = new Border { Width = W, Height = H, CornerRadius = new CornerRadius(8), ClipToBounds = true };
            var svGrid = new Grid();
            var white = new LinearGradientBrush(Colors.White, Color.FromArgb(0, 255, 255, 255), 0);
            var black = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Colors.Black, 90);
            svGrid.Children.Add(new Rectangle { Fill = white, RadiusX = 8, RadiusY = 8 });
            svGrid.Children.Add(new Rectangle { Fill = black, RadiusX = 8, RadiusY = 8 });
            _svCanvas = new Canvas { Background = Brushes.Transparent, Cursor = Cursors.Cross };
            _svThumb = new Ellipse { Width = 14, Height = 14, Stroke = Brushes.White, StrokeThickness = 2.5, IsHitTestVisible = false };
            _svThumb.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 3, ShadowDepth = 0, Opacity = 0.8 };
            _svCanvas.Children.Add(_svThumb);
            svGrid.Children.Add(_svCanvas);
            _svBase.Child = svGrid;
            root.Children.Add(_svBase);

            // Hue bar
            var hue = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            for (int i = 0; i <= 6; i++) hue.GradientStops.Add(new GradientStop(FromHsv(i * 60 % 360, 1, 1), i / 6.0));
            var hueHost = new Grid { Width = W, Height = HueH, Margin = new Thickness(0, 10, 0, 0) };
            hueHost.Children.Add(new Rectangle { Fill = hue, RadiusX = 7, RadiusY = 7 });
            _hueCanvas = new Canvas { Background = Brushes.Transparent, Cursor = Cursors.Hand };
            _hueThumb = new Border
            {
                Width = 8, Height = HueH + 6, CornerRadius = new CornerRadius(4), BorderBrush = Brushes.White,
                BorderThickness = new Thickness(2.5), IsHitTestVisible = false,
                Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 3, ShadowDepth = 0, Opacity = 0.8 },
            };
            Canvas.SetTop(_hueThumb, -3);
            _hueCanvas.Children.Add(_hueThumb);
            hueHost.Children.Add(_hueCanvas);
            root.Children.Add(hueHost);

            // Preview + hex + save
            var row = new DockPanel { Margin = new Thickness(0, 10, 0, 0), LastChildFill = false };
            _preview = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), BorderBrush = new SolidColorBrush(Color.FromArgb(0x40, 255, 255, 255)), BorderThickness = new Thickness(1) };
            row.Children.Add(_preview);
            _hex = new TextBox { Width = 92, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, MaxLength = 7 };
            _hex.SetResourceReference(StyleProperty, "Penny.TextBox");
            row.Children.Add(_hex);
            var save = new Button { Content = "+ Save colour", VerticalAlignment = VerticalAlignment.Center };
            save.SetResourceReference(StyleProperty, "Penny.SmallButton");
            DockPanel.SetDock(save, Dock.Right);
            row.Children.Add(save);
            root.Children.Add(row);

            Content = root;

            _svCanvas.MouseLeftButtonDown += (s, e) => { _svCanvas.CaptureMouse(); PickSv(e.GetPosition(_svCanvas)); e.Handled = true; };
            _svCanvas.MouseMove += (s, e) => { if (_svCanvas.IsMouseCaptured) PickSv(e.GetPosition(_svCanvas)); };
            _svCanvas.MouseLeftButtonUp += (s, e) => _svCanvas.ReleaseMouseCapture();
            _hueCanvas.MouseLeftButtonDown += (s, e) => { _hueCanvas.CaptureMouse(); PickHue(e.GetPosition(_hueCanvas)); e.Handled = true; };
            _hueCanvas.MouseMove += (s, e) => { if (_hueCanvas.IsMouseCaptured) PickHue(e.GetPosition(_hueCanvas)); };
            _hueCanvas.MouseLeftButtonUp += (s, e) => _hueCanvas.ReleaseMouseCapture();
            _hex.PreviewMouseDown += (s, e) => HexFocusRequested?.Invoke();
            _hex.TextChanged += (s, e) =>
            {
                if (_updating) return;
                if (_hex.Text.Trim().TrimStart('#').Length is 3 or 6 && Palette.TryParseUserHex(_hex.Text, out var c))
                {
                    SetColor(c, updateHex: false);
                    ColorChanged?.Invoke(Color);
                }
            };
            _hex.KeyDown += (s, e) => { if (e.Key == Key.Return) SaveRequested?.Invoke(Color); };
            save.Click += (s, e) => SaveRequested?.Invoke(Color);

            SetColor(Colors.Red);
        }

        public void SetColor(Color c, bool updateHex = true)
        {
            ToHsv(c, out double h, out double s, out double v);
            // Keep hue when the colour is grey so the square doesn't jump.
            if (s > 0.001 && v > 0.001) _h = h;
            _s = s;
            _v = v;
            Refresh(updateHex);
        }

        private void PickSv(Point p)
        {
            _s = Math.Clamp(p.X / W, 0, 1);
            _v = 1 - Math.Clamp(p.Y / H, 0, 1);
            Refresh(true);
            ColorChanged?.Invoke(Color);
        }

        private void PickHue(Point p)
        {
            _h = Math.Clamp(p.X / W, 0, 0.9999) * 360;
            Refresh(true);
            ColorChanged?.Invoke(Color);
        }

        private void Refresh(bool updateHex)
        {
            _svBase.Background = new SolidColorBrush(FromHsv(_h, 1, 1));
            Canvas.SetLeft(_svThumb, _s * W - 7);
            Canvas.SetTop(_svThumb, (1 - _v) * H - 7);
            Canvas.SetLeft(_hueThumb, _h / 360 * W - 4);
            var c = Color;
            _preview.Background = new SolidColorBrush(c);
            if (updateHex)
            {
                _updating = true;
                _hex.Text = Palette.ToRgbHex(c);
                _updating = false;
            }
        }

        public static Color FromHsv(double h, double s, double v)
        {
            h = ((h % 360) + 360) % 360;
            double c = v * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = v - c;
            double r, g, b;
            if (h < 60) (r, g, b) = (c, x, 0);
            else if (h < 120) (r, g, b) = (x, c, 0);
            else if (h < 180) (r, g, b) = (0, c, x);
            else if (h < 240) (r, g, b) = (0, x, c);
            else if (h < 300) (r, g, b) = (x, 0, c);
            else (r, g, b) = (c, 0, x);
            return Color.FromRgb((byte)Math.Round((r + m) * 255), (byte)Math.Round((g + m) * 255), (byte)Math.Round((b + m) * 255));
        }

        public static void ToHsv(Color col, out double h, out double s, out double v)
        {
            double r = col.R / 255.0, g = col.G / 255.0, b = col.B / 255.0;
            double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min;
            h = 0;
            if (d > 0)
            {
                if (max == r) h = 60 * (((g - b) / d) % 6);
                else if (max == g) h = 60 * ((b - r) / d + 2);
                else h = 60 * ((r - g) / d + 4);
            }
            if (h < 0) h += 360;
            s = max == 0 ? 0 : d / max;
            v = max;
        }
    }
}
