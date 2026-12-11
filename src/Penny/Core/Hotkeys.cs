using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows.Input;
using System.Windows.Interop;

namespace Penny
{
    public enum HotkeyAction
    {
        ToggleDraw,
        CursorMode,
        Pen,
        Highlighter,
        Eraser,
        Line,
        Arrow,
        Rectangle,
        Ellipse,
        Text,
        Undo,
        Redo,
        Clear,
        ToggleInk,
        Whiteboard,
        Blackboard,
        FadingInk,
        CursorHalo,
        ScreenshotRegion,
        ScreenshotScreen,
        ScreenshotAll,
        ToggleToolbar,
        SizeUp,
        SizeDown,
        NextColor,
        PrevColor,
    }

    public readonly struct Hotkey : IEquatable<Hotkey>
    {
        public ModifierKeys Modifiers { get; }
        public Key Key { get; }

        public Hotkey(ModifierKeys mods, Key key) { Modifiers = mods; Key = key; }

        public bool IsEmpty => Key == Key.None;
        public static readonly Hotkey None = new Hotkey(ModifierKeys.None, Key.None);

        public static Hotkey Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return None;
            var mods = ModifierKeys.None;
            Key key = Key.None;
            foreach (var raw in text.Split('+'))
            {
                var part = raw.Trim();
                if (part.Length == 0) continue;
                switch (part.ToLowerInvariant())
                {
                    case "ctrl": case "control": mods |= ModifierKeys.Control; break;
                    case "alt": mods |= ModifierKeys.Alt; break;
                    case "shift": mods |= ModifierKeys.Shift; break;
                    case "win": case "windows": mods |= ModifierKeys.Windows; break;
                    default:
                        key = ParseKey(part);
                        break;
                }
            }
            return new Hotkey(mods, key);
        }

        private static Key ParseKey(string s)
        {
            if (s.Length == 1 && char.IsDigit(s[0])) return Key.D0 + (s[0] - '0');
            switch (s)
            {
                case "=": return Key.OemPlus;
                case "-": return Key.OemMinus;
                case "[": return Key.OemOpenBrackets;
                case "]": return Key.OemCloseBrackets;
                case ",": return Key.OemComma;
                case ".": return Key.OemPeriod;
                case ";": return Key.OemSemicolon;
                case "'": return Key.OemQuotes;
                case "/": return Key.OemQuestion;
                case "\\": return Key.OemPipe;
                case "`": return Key.OemTilde;
            }
            return Enum.TryParse(s, true, out Key k) ? k : Key.None;
        }

        private static string KeyName(Key k)
        {
            if (k >= Key.D0 && k <= Key.D9) return ((char)('0' + (k - Key.D0))).ToString();
            if (k >= Key.NumPad0 && k <= Key.NumPad9) return "NumPad" + (k - Key.NumPad0);
            return k switch
            {
                Key.OemPlus => "=",
                Key.OemMinus => "-",
                Key.OemOpenBrackets => "[",
                Key.OemCloseBrackets => "]",
                Key.OemComma => ",",
                Key.OemPeriod => ".",
                Key.OemSemicolon => ";",
                Key.OemQuotes => "'",
                Key.OemQuestion => "/",
                Key.OemPipe => "\\",
                Key.OemTilde => "`",
                Key.Return => "Enter",
                Key.Next => "PageDown",
                Key.Prior => "PageUp",
                Key.Snapshot => "PrintScreen",
                _ => k.ToString(),
            };
        }

        public override string ToString()
        {
            if (IsEmpty) return "";
            var sb = new StringBuilder();
            if (Modifiers.HasFlag(ModifierKeys.Control)) sb.Append("Ctrl+");
            if (Modifiers.HasFlag(ModifierKeys.Alt)) sb.Append("Alt+");
            if (Modifiers.HasFlag(ModifierKeys.Shift)) sb.Append("Shift+");
            if (Modifiers.HasFlag(ModifierKeys.Windows)) sb.Append("Win+");
            sb.Append(KeyName(Key));
            return sb.ToString();
        }

        public bool Equals(Hotkey other) => Modifiers == other.Modifiers && Key == other.Key;
        public override bool Equals(object obj) => obj is Hotkey h && Equals(h);
        public override int GetHashCode() => ((int)Modifiers << 16) ^ (int)Key;
    }

    public static class HotkeyDefaults
    {
        public static readonly Dictionary<HotkeyAction, string> Map = new()
        {
            [HotkeyAction.ToggleDraw] = "Ctrl+Alt+D",
            [HotkeyAction.CursorMode] = "Ctrl+Shift+1",
            [HotkeyAction.Pen] = "Ctrl+Shift+2",
            [HotkeyAction.Highlighter] = "Ctrl+Shift+3",
            [HotkeyAction.Eraser] = "Ctrl+Shift+4",
            [HotkeyAction.Line] = "Ctrl+Shift+5",
            [HotkeyAction.Arrow] = "Ctrl+Shift+6",
            [HotkeyAction.Rectangle] = "Ctrl+Shift+7",
            [HotkeyAction.Ellipse] = "Ctrl+Shift+8",
            [HotkeyAction.Text] = "Ctrl+Shift+9",
            [HotkeyAction.Undo] = "Ctrl+Alt+Z",
            [HotkeyAction.Redo] = "Ctrl+Alt+Y",
            [HotkeyAction.Clear] = "Ctrl+Alt+C",
            [HotkeyAction.ToggleInk] = "Ctrl+Alt+H",
            [HotkeyAction.Whiteboard] = "Ctrl+Alt+W",
            [HotkeyAction.Blackboard] = "Ctrl+Alt+B",
            [HotkeyAction.FadingInk] = "Ctrl+Alt+F",
            [HotkeyAction.CursorHalo] = "Ctrl+Alt+M",
            [HotkeyAction.ScreenshotRegion] = "Ctrl+Alt+S",
            [HotkeyAction.ScreenshotScreen] = "Ctrl+Alt+P",
            [HotkeyAction.ScreenshotAll] = "Ctrl+Alt+Shift+P",
            [HotkeyAction.ToggleToolbar] = "Ctrl+Alt+G",
            [HotkeyAction.SizeUp] = "Ctrl+Alt+=",
            [HotkeyAction.SizeDown] = "Ctrl+Alt+-",
            [HotkeyAction.NextColor] = "Ctrl+Alt+]",
            [HotkeyAction.PrevColor] = "Ctrl+Alt+[",
        };

        public static string Label(HotkeyAction a) => a switch
        {
            HotkeyAction.ToggleDraw => "Toggle drawing on / off",
            HotkeyAction.CursorMode => "Cursor mode (click through)",
            HotkeyAction.Pen => "Pen",
            HotkeyAction.Highlighter => "Highlighter",
            HotkeyAction.Eraser => "Eraser",
            HotkeyAction.Line => "Line",
            HotkeyAction.Arrow => "Arrow",
            HotkeyAction.Rectangle => "Rectangle",
            HotkeyAction.Ellipse => "Ellipse",
            HotkeyAction.Text => "Text",
            HotkeyAction.Undo => "Undo",
            HotkeyAction.Redo => "Redo",
            HotkeyAction.Clear => "Clear all ink",
            HotkeyAction.ToggleInk => "Hide / show ink",
            HotkeyAction.Whiteboard => "Whiteboard",
            HotkeyAction.Blackboard => "Blackboard",
            HotkeyAction.FadingInk => "Fading ink on / off",
            HotkeyAction.CursorHalo => "Highlighted cursor on / off",
            HotkeyAction.ScreenshotRegion => "Screenshot: select area",
            HotkeyAction.ScreenshotScreen => "Screenshot: current screen",
            HotkeyAction.ScreenshotAll => "Screenshot: all screens",
            HotkeyAction.ToggleToolbar => "Ghost mode (hide / show toolbar)",
            HotkeyAction.SizeUp => "Bigger brush",
            HotkeyAction.SizeDown => "Smaller brush",
            HotkeyAction.NextColor => "Next colour",
            HotkeyAction.PrevColor => "Previous colour",
            _ => a.ToString(),
        };
    }

    /// <summary>Registers system-wide hotkeys on a hidden message window.</summary>
    public sealed class HotkeyManager : IDisposable
    {
        private readonly HwndSource _source;
        private readonly Dictionary<int, HotkeyAction> _ids = new();
        private int _nextId = 0xB000;

        public event Action<HotkeyAction> Pressed;

        public HotkeyManager()
        {
            var p = new HwndSourceParameters("PennyHotkeys")
            {
                ParentWindow = Native.HWND_MESSAGE,
                WindowStyle = 0,
                Width = 0,
                Height = 0,
            };
            _source = new HwndSource(p);
            _source.AddHook(WndProc);
        }

        /// <summary>Registers all bindings. Returns the actions whose keys could not be registered.</summary>
        public List<HotkeyAction> RegisterAll(IDictionary<HotkeyAction, Hotkey> bindings)
        {
            UnregisterAll();
            var failed = new List<HotkeyAction>();
            foreach (var kv in bindings)
            {
                if (kv.Value.IsEmpty) continue;
                uint mods = Native.MOD_NOREPEAT;
                if (kv.Value.Modifiers.HasFlag(ModifierKeys.Control)) mods |= Native.MOD_CONTROL;
                if (kv.Value.Modifiers.HasFlag(ModifierKeys.Alt)) mods |= Native.MOD_ALT;
                if (kv.Value.Modifiers.HasFlag(ModifierKeys.Shift)) mods |= Native.MOD_SHIFT;
                if (kv.Value.Modifiers.HasFlag(ModifierKeys.Windows)) mods |= Native.MOD_WIN;
                uint vk = (uint)KeyInterop.VirtualKeyFromKey(kv.Value.Key);
                int id = _nextId++;
                if (Native.RegisterHotKey(_source.Handle, id, mods, vk)) _ids[id] = kv.Key;
                else failed.Add(kv.Key);
            }
            return failed;
        }

        public void UnregisterAll()
        {
            foreach (var id in _ids.Keys.ToList()) Native.UnregisterHotKey(_source.Handle, id);
            _ids.Clear();
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == Native.WM_HOTKEY && _ids.TryGetValue(wParam.ToInt32(), out var action))
            {
                handled = true;
                Pressed?.Invoke(action);
            }
            return IntPtr.Zero;
        }

        public void Dispose()
        {
            UnregisterAll();
            _source.RemoveHook(WndProc);
            _source.Dispose();
        }
    }
}
