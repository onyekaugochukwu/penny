using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;

namespace Penny
{
    /// <summary>Turns a drag (start → end) into stylus points for lines, arrows, boxes and ellipses.</summary>
    public static class ShapeBuilder
    {
        /// <summary>Shift-constrain: 45° steps for lines/arrows, squares/circles for boxes/ellipses.</summary>
        public static Point Constrain(Tool shape, Point start, Point end)
        {
            double dx = end.X - start.X, dy = end.Y - start.Y;
            if (shape is Tool.Rectangle or Tool.Ellipse)
            {
                double s = Math.Max(Math.Abs(dx), Math.Abs(dy));
                return new Point(start.X + Math.Sign(dx == 0 ? 1 : dx) * s, start.Y + Math.Sign(dy == 0 ? 1 : dy) * s);
            }
            double len = Math.Sqrt(dx * dx + dy * dy);
            double ang = Math.Atan2(dy, dx);
            double step = Math.PI / 4;
            ang = Math.Round(ang / step) * step;
            return new Point(start.X + Math.Cos(ang) * len, start.Y + Math.Sin(ang) * len);
        }

        public static StylusPointCollection Build(Tool shape, Point a, Point b, double thickness, bool fromCenter)
        {
            var pts = new List<Point>();
            switch (shape)
            {
                case Tool.Line:
                    pts.Add(a); pts.Add(b);
                    break;

                case Tool.Arrow:
                {
                    pts.Add(a); pts.Add(b);
                    double dx = b.X - a.X, dy = b.Y - a.Y;
                    double len = Math.Sqrt(dx * dx + dy * dy);
                    if (len > 0.5)
                    {
                        double head = Math.Min(Math.Max(14, thickness * 4.5), len * 0.6);
                        double ang = Math.Atan2(dy, dx);
                        const double spread = Math.PI / 7.5;
                        var h1 = new Point(b.X - head * Math.Cos(ang - spread), b.Y - head * Math.Sin(ang - spread));
                        var h2 = new Point(b.X - head * Math.Cos(ang + spread), b.Y - head * Math.Sin(ang + spread));
                        pts.Add(h1); pts.Add(b); pts.Add(h2);
                    }
                    break;
                }

                case Tool.Rectangle:
                {
                    Rect r = fromCenter ? FromCenter(a, b) : new Rect(a, b);
                    pts.Add(r.TopLeft); pts.Add(r.TopRight); pts.Add(r.BottomRight); pts.Add(r.BottomLeft); pts.Add(r.TopLeft);
                    // Close the corner cleanly by overlapping the first edge a touch.
                    pts.Add(new Point(r.Left + Math.Min(r.Width, thickness), r.Top));
                    break;
                }

                case Tool.Ellipse:
                {
                    Rect r = fromCenter ? FromCenter(a, b) : new Rect(a, b);
                    double cx = r.Left + r.Width / 2, cy = r.Top + r.Height / 2, rx = r.Width / 2, ry = r.Height / 2;
                    int n = (int)Math.Clamp((rx + ry) * 0.6, 36, 180);
                    for (int i = 0; i <= n + 1; i++)
                    {
                        double t = 2 * Math.PI * i / n;
                        pts.Add(new Point(cx + rx * Math.Cos(t), cy + ry * Math.Sin(t)));
                    }
                    break;
                }
            }

            if (pts.Count == 0) pts.Add(a);
            var spc = new StylusPointCollection();
            foreach (var p in pts) spc.Add(new StylusPoint(p.X, p.Y, 0.5f));
            return spc;
        }

        private static Rect FromCenter(Point center, Point corner)
        {
            double w = Math.Abs(corner.X - center.X), h = Math.Abs(corner.Y - center.Y);
            return new Rect(center.X - w, center.Y - h, w * 2, h * 2);
        }
    }
}
