using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32.SafeHandles;
using D = System.Drawing;
using DI = System.Drawing.Imaging;

namespace Penny
{
    /// <summary>Builds live "brush preview" cursors: a dot in the current colour and size.</summary>
    public static class CursorFactory
    {
        private sealed class SafeCursorHandle : SafeHandleZeroOrMinusOneIsInvalid
        {
            public SafeCursorHandle(IntPtr h) : base(true) { SetHandle(h); }
            protected override bool ReleaseHandle() => Native.DestroyIcon(handle);
        }

        private static readonly Dictionary<string, Cursor> Cache = new();

        public static Cursor For(Tool tool, Color color, double size, double eraserSize, bool eraseWholeStrokes, double dpiScale)
        {
            switch (tool)
            {
                case Tool.Text: return Cursors.IBeam;
                case Tool.Line:
                case Tool.Arrow:
                case Tool.Rectangle:
                case Tool.Ellipse: return Crosshair(color, dpiScale);
                case Tool.Cursor: return Cursors.Arrow;
            }

            string key = $"{tool}|{color}|{size:0.#}|{eraserSize:0.#}|{eraseWholeStrokes}|{dpiScale:0.##}";
            if (Cache.TryGetValue(key, out var cached)) return cached;
            if (Cache.Count > 64) Cache.Clear();

            Cursor cur;
            try
            {
                cur = tool switch
                {
                    Tool.Pen => Make(DrawDot(color, size, dpiScale)),
                    Tool.Highlighter => Make(DrawChisel(color, size, dpiScale)),
                    Tool.Eraser => Make(DrawEraser(eraseWholeStrokes ? 14 : eraserSize, dpiScale)),
                    _ => Cursors.Pen,
                };
            }
            catch (Exception ex)
            {
                App.LogCrash(ex);
                cur = Cursors.Pen;
            }
            Cache[key] = cur;
            return cur;
        }

        private static Cursor Crosshair(Color color, double scale)
        {
            string key = $"cross|{color}|{scale:0.##}";
            if (Cache.TryGetValue(key, out var c)) return c;
            try
            {
                int px = Even(24 * scale);
                var dv = new DrawingVisual();
                using (var g = dv.RenderOpen())
                {
                    double m = px / 2.0, r = px / 2.0 - 1;
                    var outer = new Pen(new SolidColorBrush(Color.FromArgb(200, 0, 0, 0)), 3 * scale) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                    var inner = new Pen(Brushes.White, 1.2 * scale);
                    foreach (var p in new[] { outer, inner })
                    {
                        g.DrawLine(p, new Point(m, m - r), new Point(m, m - 3 * scale));
                        g.DrawLine(p, new Point(m, m + 3 * scale), new Point(m, m + r));
                        g.DrawLine(p, new Point(m - r, m), new Point(m - 3 * scale, m));
                        g.DrawLine(p, new Point(m + 3 * scale, m), new Point(m + r, m));
                    }
                    g.DrawEllipse(new SolidColorBrush(color), new Pen(Brushes.White, 1), new Point(m, m), 1.8 * scale, 1.8 * scale);
                }
                c = Make((dv, px, px / 2, px / 2));
            }
            catch (Exception ex) { App.LogCrash(ex); c = Cursors.Cross; }
            Cache[key] = c;
            return c;
        }

        private static int Even(double v) => Math.Max(8, (int)Math.Ceiling(v / 2) * 2);

        private static (DrawingVisual, int, int, int) DrawDot(Color color, double size, double scale)
        {
            double d = Math.Max(4, size * scale);
            int px = Even(d + 6);
            var dv = new DrawingVisual();
            using (var g = dv.RenderOpen())
            {
                var c = new Point(px / 2.0, px / 2.0);
                g.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)), 1), c, d / 2 + 1.5, d / 2 + 1.5);
                g.DrawEllipse(new SolidColorBrush(Color.FromArgb(255, color.R, color.G, color.B)),
                              new Pen(Brushes.White, 1), c, d / 2, d / 2);
            }
            return (dv, px, px / 2, px / 2);
        }

        private static (DrawingVisual, int, int, int) DrawChisel(Color color, double size, double scale)
        {
            double h = Math.Max(6, size * scale), w = Math.Max(3, h * 0.35);
            int px = Even(Math.Max(h, w) + 6);
            var dv = new DrawingVisual();
            using (var g = dv.RenderOpen())
            {
                var r = new Rect(px / 2.0 - w / 2, px / 2.0 - h / 2, w, h);
                g.DrawRectangle(new SolidColorBrush(Color.FromArgb(150, color.R, color.G, color.B)), new Pen(new SolidColorBrush(Color.FromArgb(170, 0, 0, 0)), 1), r);
            }
            return (dv, px, px / 2, px / 2);
        }

        private static (DrawingVisual, int, int, int) DrawEraser(double size, double scale)
        {
            double d = Math.Max(8, size * scale);
            int px = Even(d + 4);
            var dv = new DrawingVisual();
            using (var g = dv.RenderOpen())
            {
                var c = new Point(px / 2.0, px / 2.0);
                g.DrawEllipse(new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)), new Pen(new SolidColorBrush(Color.FromArgb(200, 0, 0, 0)), 2.2), c, d / 2, d / 2);
                g.DrawEllipse(null, new Pen(Brushes.White, 1), c, d / 2, d / 2);
            }
            return (dv, px, px / 2, px / 2);
        }

        private static Cursor Make((DrawingVisual visual, int size, int hotX, int hotY) spec)
        {
            int size = Math.Min(spec.size, 256);
            var rtb = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(spec.visual);
            var straight = new FormatConvertedBitmap(rtb, PixelFormats.Bgra32, null, 0);
            int stride = size * 4;
            var pixels = new byte[stride * size];
            straight.CopyPixels(pixels, stride, 0);

            using var bmp = new D.Bitmap(size, size, DI.PixelFormat.Format32bppArgb);
            var data = bmp.LockBits(new D.Rectangle(0, 0, size, size), DI.ImageLockMode.WriteOnly, DI.PixelFormat.Format32bppArgb);
            try
            {
                for (int y = 0; y < size; y++)
                    Marshal.Copy(pixels, y * stride, data.Scan0 + y * data.Stride, stride);
            }
            finally { bmp.UnlockBits(data); }

            IntPtr hIcon = bmp.GetHicon();
            try
            {
                Native.GetIconInfo(hIcon, out var info);
                info.fIcon = false;
                info.xHotspot = Math.Min(spec.hotX, size - 1);
                info.yHotspot = Math.Min(spec.hotY, size - 1);
                IntPtr hCur = Native.CreateIconIndirect(ref info);
                if (info.hbmColor != IntPtr.Zero) Native.DeleteObject(info.hbmColor);
                if (info.hbmMask != IntPtr.Zero) Native.DeleteObject(info.hbmMask);
                if (hCur == IntPtr.Zero) return Cursors.Pen;
                return CursorInteropHelper.Create(new SafeCursorHandle(hCur));
            }
            finally { Native.DestroyIcon(hIcon); }
        }
    }
}
