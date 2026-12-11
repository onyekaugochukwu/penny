using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Penny
{
    /// <summary>All user preferences. Saved as JSON in %AppData%\Penny\settings.json.</summary>
    public sealed class PennySettings
    {
        // Brushes
        public BrushSetting Pen { get; set; } = new("#FFF44336", 4);
        public BrushSetting Highlighter { get; set; } = new("#FFFFEB3B", 20);
        public BrushSetting Text { get; set; } = new("#FFF44336", 28);
        public double EraserSize { get; set; } = 24;
        public Tool LastShape { get; set; } = Tool.Arrow;
        public Tool LastDrawTool { get; set; } = Tool.Pen;
        public List<string> CustomColors { get; set; } = new();

        // Ink
        public bool PressureEnabled { get; set; } = true;
        public bool SmoothInk { get; set; } = true;
        public bool EraseWholeStrokes { get; set; } = true;
        public bool FadingInk { get; set; } = false;
        public double FadeDelaySeconds { get; set; } = 2.0;
        public double FadeDurationSeconds { get; set; } = 1.0;
        public string BlackboardColor { get; set; } = "#FF1E2622";
        public string WhiteboardColor { get; set; } = "#FFFFFFFF";
        public bool BoardOffInCursorMode { get; set; } = true;
        public bool ClearInkInCursorMode { get; set; } = false;
        public bool WheelChangesSize { get; set; } = true;

        // Highlighted cursor
        public bool CursorHalo { get; set; } = false;
        public string HaloColor { get; set; } = "#FFFFEB3B";
        public double HaloSize { get; set; } = 64;
        public double HaloOpacity { get; set; } = 0.45;
        public bool HaloShowClicks { get; set; } = true;

        // Screenshots
        public string ScreenshotFolder { get; set; } =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Penny");
        public bool ScreenshotToClipboard { get; set; } = true;
        public bool ScreenshotToFile { get; set; } = true;
        public bool ScreenshotNotify { get; set; } = true;

        // Toolbar & app
        public double ToolbarLeft { get; set; } = double.NaN;
        public double ToolbarTop { get; set; } = double.NaN;
        public bool ToolbarCollapsed { get; set; } = false;
        public bool ToolbarHorizontal { get; set; } = false;
        public double ToolbarScale { get; set; } = 1.0;
        public bool StartWithWindows { get; set; } = false;
        public bool StartHidden { get; set; } = false;
        public bool FirstRun { get; set; } = true;

        public Dictionary<string, string> Hotkeys { get; set; } = new();

        [JsonIgnore]
        public static string FilePath => Path.Combine(App.DataFolder, "settings.json");

        private static readonly JsonSerializerOptions Json = new()
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() },
            NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
        };

        public static PennySettings Load()
        {
            PennySettings s = null;
            try
            {
                if (File.Exists(FilePath))
                    s = JsonSerializer.Deserialize<PennySettings>(File.ReadAllText(FilePath), Json);
            }
            catch (Exception ex) { App.LogCrash(ex); }
            s ??= new PennySettings();
            s.Normalize();
            return s;
        }

        public void Save()
        {
            try
            {
                var tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(this, Json));
                File.Move(tmp, FilePath, true);
            }
            catch (Exception ex) { App.LogCrash(ex); }
        }

        private void Normalize()
        {
            Pen ??= new("#FFF44336", 4);
            Highlighter ??= new("#FFFFEB3B", 20);
            Text ??= new("#FFF44336", 28);
            CustomColors ??= new();
            Hotkeys ??= new();
            foreach (var kv in HotkeyDefaults.Map)
                if (!Hotkeys.ContainsKey(kv.Key.ToString())) Hotkeys[kv.Key.ToString()] = kv.Value;
            if (!LastShape.IsShape()) LastShape = Tool.Arrow;
            if (!LastDrawTool.IsDrawing()) LastDrawTool = Tool.Pen;
            if (ToolbarScale < 0.6 || ToolbarScale > 1.6) ToolbarScale = 1.0;
            FadeDelaySeconds = Math.Clamp(FadeDelaySeconds, 0, 30);
            FadeDurationSeconds = Math.Clamp(FadeDurationSeconds, 0.1, 10);
            HaloSize = Math.Clamp(HaloSize, 20, 200);
            HaloOpacity = Math.Clamp(HaloOpacity, 0.1, 1);
            if (string.IsNullOrWhiteSpace(ScreenshotFolder))
                ScreenshotFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Penny");
        }

        public BrushSetting Brush(BrushSlot slot) => slot switch
        {
            BrushSlot.Highlighter => Highlighter,
            BrushSlot.Text => Text,
            _ => Pen,
        };

        public Hotkey GetHotkey(HotkeyAction a) =>
            Hotkeys.TryGetValue(a.ToString(), out var s) ? Hotkey.Parse(s) : Hotkey.None;

        public void SetHotkey(HotkeyAction a, Hotkey h) => Hotkeys[a.ToString()] = h.ToString();

        public Dictionary<HotkeyAction, Hotkey> AllHotkeys() =>
            Enum.GetValues(typeof(HotkeyAction)).Cast<HotkeyAction>().ToDictionary(a => a, GetHotkey);

        public void ResetHotkeys()
        {
            Hotkeys.Clear();
            foreach (var kv in HotkeyDefaults.Map) Hotkeys[kv.Key.ToString()] = kv.Value;
        }
    }
}
