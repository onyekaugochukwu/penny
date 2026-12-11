using System;
using System.Collections.Generic;
using System.Windows.Media;

namespace Penny
{
    public enum Tool
    {
        Cursor,
        Pen,
        Highlighter,
        Eraser,
        Line,
        Arrow,
        Rectangle,
        Ellipse,
        Text,
    }

    public enum BoardMode { None, Whiteboard, Blackboard }

    public enum ScreenshotKind { Region, CurrentScreen, AllScreens }

    /// <summary>Which colour/size slot a tool uses.</summary>
    public enum BrushSlot { Pen, Highlighter, Text, Eraser }

    public static class ToolInfo
    {
        public static bool IsShape(this Tool t) => t is Tool.Line or Tool.Arrow or Tool.Rectangle or Tool.Ellipse;
        public static bool IsDrawing(this Tool t) => t != Tool.Cursor;

        public static BrushSlot Slot(this Tool t) => t switch
        {
            Tool.Highlighter => BrushSlot.Highlighter,
            Tool.Text => BrushSlot.Text,
            Tool.Eraser => BrushSlot.Eraser,
            _ => BrushSlot.Pen,
        };

        public static string DisplayName(this Tool t) => t switch
        {
            Tool.Cursor => "Cursor mode",
            Tool.Pen => "Pen",
            Tool.Highlighter => "Highlighter",
            Tool.Eraser => "Eraser",
            Tool.Line => "Line",
            Tool.Arrow => "Arrow",
            Tool.Rectangle => "Rectangle",
            Tool.Ellipse => "Ellipse",
            Tool.Text => "Text",
            _ => t.ToString(),
        };

        public static (double min, double max) SizeRange(this BrushSlot s) => s switch
        {
            BrushSlot.Highlighter => (6, 80),
            BrushSlot.Text => (10, 120),
            BrushSlot.Eraser => (6, 120),
            _ => (1, 60),
        };

        public static double[] Presets(this BrushSlot s) => s switch
        {
            BrushSlot.Highlighter => new double[] { 12, 20, 32, 48 },
            BrushSlot.Text => new double[] { 18, 28, 40, 64 },
            BrushSlot.Eraser => new double[] { 12, 24, 48, 80 },
            _ => new double[] { 2, 4, 8, 16 },
        };
    }

    public static class Palette
    {
        /// <summary>24 colours. The first 16 are the "basic" set.</summary>
        public static readonly string[] Colors =
        {
            "#FF000000", "#FFFFFFFF", "#FF9E9E9E", "#FFF44336", "#FFFF9800", "#FFFFEB3B", "#FF4CAF50", "#FF2196F3",
            "#FF9C27B0", "#FFE91E63", "#FF00BCD4", "#FF795548", "#FFCDDC39", "#FF009688", "#FF3F51B5", "#FFFFC107",
            "#FFFF5722", "#FF03A9F4", "#FF8BC34A", "#FF673AB7", "#FFB71C1C", "#FF0D47A1", "#FF1B5E20", "#FFE07B39",
        };

        public static readonly string[] Names =
        {
            "Black", "White", "Grey", "Red", "Orange", "Yellow", "Green", "Blue",
            "Purple", "Pink", "Cyan", "Brown", "Lime", "Teal", "Indigo", "Amber",
            "Deep orange", "Light blue", "Light green", "Deep purple", "Dark red", "Navy", "Dark green", "Copper",
        };

        public static Color Parse(string s, Color fallback)
        {
            try { return (Color)ColorConverter.ConvertFromString(s); }
            catch { return fallback; }
        }

        public static string ToHex(Color c) => $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";
        public static string ToRgbHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

        public static bool TryParseUserHex(string text, out Color c)
        {
            c = Colors0;
            if (string.IsNullOrWhiteSpace(text)) return false;
            text = text.Trim();
            if (!text.StartsWith("#")) text = "#" + text;
            if (text.Length == 4) text = $"#{text[1]}{text[1]}{text[2]}{text[2]}{text[3]}{text[3]}";
            if (text.Length != 7 && text.Length != 9) return false;
            try { c = (Color)ColorConverter.ConvertFromString(text); return true; }
            catch { return false; }
        }

        private static readonly Color Colors0 = System.Windows.Media.Colors.Black;

        /// <summary>A colour that contrasts with <paramref name="c"/> for outlines.</summary>
        public static Color Contrast(Color c)
        {
            double lum = 0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B;
            return lum > 150 ? System.Windows.Media.Color.FromRgb(30, 30, 30) : System.Windows.Media.Colors.White;
        }
    }

    public sealed class BrushSetting
    {
        public string Color { get; set; }
        public double Size { get; set; }
        public BrushSetting() { }
        public BrushSetting(string color, double size) { Color = color; Size = size; }
    }
}
