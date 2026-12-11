using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using D = System.Drawing;
using WF = System.Windows.Forms;

namespace Penny
{
    public static class ScreenCapture
    {
        /// <summary>Grabs a rectangle of the desktop in physical pixels (ink overlays included).</summary>
        public static D.Bitmap Grab(D.Rectangle r)
        {
            var bmp = new D.Bitmap(Math.Max(1, r.Width), Math.Max(1, r.Height), D.Imaging.PixelFormat.Format32bppArgb);
            using var g = D.Graphics.FromImage(bmp);
            g.CopyFromScreen(r.Left, r.Top, 0, 0, new D.Size(r.Width, r.Height),
                D.CopyPixelOperation.SourceCopy | D.CopyPixelOperation.CaptureBlt);
            return bmp;
        }

        public static D.Rectangle VirtualScreen()
        {
            var all = WF.Screen.AllScreens;
            int l = all.Min(s => s.Bounds.Left), t = all.Min(s => s.Bounds.Top);
            int r = all.Max(s => s.Bounds.Right), b = all.Max(s => s.Bounds.Bottom);
            return new D.Rectangle(l, t, r - l, b - t);
        }

        public static WF.Screen ScreenUnderCursor()
        {
            Native.GetCursorPos(out var p);
            return WF.Screen.FromPoint(new D.Point(p.X, p.Y));
        }

        public static BitmapSource ToBitmapSource(D.Bitmap bmp)
        {
            IntPtr h = bmp.GetHbitmap();
            try
            {
                var src = Imaging.CreateBitmapSourceFromHBitmap(h, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                src.Freeze();
                return src;
            }
            finally { Native.DeleteObject(h); }
        }

        public static string Save(D.Bitmap bmp, string folder)
        {
            Directory.CreateDirectory(folder);
            string name = $"Penny {DateTime.Now:yyyy-MM-dd HH-mm-ss}";
            string path = Path.Combine(folder, name + ".png");
            int n = 2;
            while (File.Exists(path)) path = Path.Combine(folder, $"{name} ({n++}).png");
            bmp.Save(path, D.Imaging.ImageFormat.Png);
            return path;
        }

        public static void CopyToClipboard(BitmapSource src)
        {
            for (int i = 0; i < 5; i++)
            {
                try { Clipboard.SetImage(src); return; }
                catch (System.Runtime.InteropServices.COMException) { System.Threading.Thread.Sleep(60); }
            }
        }
    }
}
