using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using D = System.Drawing;
using WF = System.Windows.Forms;

namespace Penny
{
    public sealed class PennyState
    {
        public Tool Tool { get; set; } = Tool.Cursor;
        public BoardMode Board { get; set; } = BoardMode.None;
        public bool InkHidden { get; set; }
    }

    /// <summary>The brain of Penny: owns the overlays, toolbar, hotkeys, tray icon and all actions.</summary>
    public sealed class PennyController : IDisposable
    {
        private readonly List<OverlayWindow> _overlays = new();
        private readonly DispatcherTimer _saveTimer;
        private ToolbarWindow _toolbar;
        private HaloWindow _halo;
        private HotkeyManager _hotkeys;
        private TrayIcon _tray;
        private SettingsWindow _settingsWindow;
        private bool _capturing;
        private bool _disposed;

        public PennySettings Settings { get; }
        public PennyState State { get; } = new();
        public UndoManager Undo { get; } = new();
        public InkFader Fader { get; }
        public List<HotkeyAction> FailedHotkeys { get; private set; } = new();

        public PennyController()
        {
            Settings = PennySettings.Load();
            Fader = new InkFader(Undo, () => Settings.FadeDelaySeconds, () => Settings.FadeDurationSeconds);
            Undo.Changed += () => _toolbar?.UpdateState();
            _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
            _saveTimer.Tick += (s, e) => { _saveTimer.Stop(); Settings.Save(); };
        }

        // ================================================================== lifecycle

        public void Start(bool launchedAtLogin)
        {
            CreateOverlays();

            _halo = new HaloWindow();
            ApplyHaloSettings();

            _toolbar = new ToolbarWindow(this);
            _toolbar.ApplyLayout();
            _toolbar.UpdateTooltips();
            _toolbar.UpdateState();
            _toolbar.Show();
            _toolbar.RestorePosition();
            if (Settings.StartHidden) _toolbar.Hide();

            _hotkeys = new HotkeyManager();
            _hotkeys.Pressed += OnHotkey;
            RegisterHotkeys();

            _tray = new TrayIcon(this);

            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;

            SetTool(Tool.Cursor);
            StartupManager.Apply(Settings.StartWithWindows);

            if (Settings.FirstRun)
            {
                Settings.FirstRun = false;
                SaveSettings();
                var draw = Settings.GetHotkey(HotkeyAction.ToggleDraw);
                _tray.ShowBalloon("Penny is ready",
                    $"Pick the pen to draw anywhere. Press {draw} to start or stop drawing from any app.");
            }
            if (FailedHotkeys.Count > 0 && !launchedAtLogin)
            {
                _tray.ShowBalloon("Some shortcuts are taken",
                    $"{FailedHotkeys.Count} Penny shortcut(s) are used by another app. You can change them in Settings → Shortcuts.");
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            try { Settings.Save(); } catch { }
            _hotkeys?.Dispose();
            _tray?.Dispose();
        }

        public void Exit()
        {
            SaveSettings();
            foreach (var o in _overlays.ToList()) { try { o.Close(); } catch { } }
            Application.Current.Shutdown();
        }

        public void SaveSettings()
        {
            _saveTimer.Stop();
            Settings.Save();
        }

        private void SaveSoon()
        {
            _saveTimer.Stop();
            _saveTimer.Start();
        }

        // ================================================================== overlays & screens

        private void CreateOverlays()
        {
            foreach (var screen in WF.Screen.AllScreens) AddOverlay(screen);
        }

        private void AddOverlay(WF.Screen screen)
        {
            var o = new OverlayWindow(this, screen);
            o.Show();
            o.SetClickThrough(State.Tool == Tool.Cursor);
            o.SetBoard(State.Board);
            o.SetInkVisible(!State.InkHidden);
            o.ApplyTool(State.Tool);
            _overlays.Add(o);
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            Application.Current?.Dispatcher.BeginInvoke(new Action(RebuildOverlays), DispatcherPriority.Background);
        }

        private void RebuildOverlays()
        {
            var screens = WF.Screen.AllScreens;
            foreach (var o in _overlays.ToList())
            {
                var match = screens.FirstOrDefault(s => s.DeviceName == o.Screen.DeviceName);
                if (match != null) o.MoveTo(match);
                else
                {
                    Undo.ForgetCanvas(o.Ink);
                    _overlays.Remove(o);
                    o.Close();
                }
            }
            foreach (var s in screens)
                if (_overlays.All(o => o.Screen.DeviceName != s.DeviceName)) AddOverlay(s);
            RaiseFloatingWindows();
            _toolbar?.UpdateState();
        }

        /// <summary>Keep the toolbar (and cursor halo) above the ink.</summary>
        public void RaiseFloatingWindows()
        {
            if (_toolbar != null && _toolbar.IsVisible) Native.BringToTop(_toolbar.Handle);
            if (_halo != null && _halo.IsVisible) Native.BringToTop(new System.Windows.Interop.WindowInteropHelper(_halo).Handle);
        }

        private void CommitAllText()
        {
            foreach (var o in _overlays) o.CommitText();
        }

        // ================================================================== tools

        public void SetTool(Tool tool)
        {
            if (tool == Tool.Cursor)
            {
                if (Settings.BoardOffInCursorMode && State.Board != BoardMode.None) SetBoard(BoardMode.None);
                if (Settings.ClearInkInCursorMode && State.Tool != Tool.Cursor) ClearAll();
            }
            else
            {
                Settings.LastDrawTool = tool;
                if (tool.IsShape()) Settings.LastShape = tool;
                if (State.InkHidden) SetInkHidden(false);
            }

            State.Tool = tool;
            foreach (var o in _overlays)
            {
                o.ApplyTool(tool);
                o.SetClickThrough(tool == Tool.Cursor);
            }
            RaiseFloatingWindows();
            _toolbar?.UpdateState();
            _tray?.Update();
            SaveSoon();
        }

        public void ToggleDraw() => SetTool(State.Tool == Tool.Cursor ? Settings.LastDrawTool : Tool.Cursor);

        private BrushSlot ColorSlot => State.Tool is Tool.Cursor or Tool.Eraser ? BrushSlot.Pen : State.Tool.Slot();
        private BrushSlot SizeSlot => State.Tool == Tool.Cursor ? BrushSlot.Pen : State.Tool.Slot();

        public void SetColor(Color c)
        {
            if (State.Tool is Tool.Cursor or Tool.Eraser)
            {
                // Choosing a colour means you want to draw with it.
                var next = Settings.LastDrawTool.Slot() == BrushSlot.Pen ? Settings.LastDrawTool : Tool.Pen;
                Settings.Brush(BrushSlot.Pen).Color = Palette.ToHex(Color.FromArgb(255, c.R, c.G, c.B));
                SetTool(next);
                return;
            }
            Settings.Brush(ColorSlot).Color = Palette.ToHex(Color.FromArgb(255, c.R, c.G, c.B));
            RefreshTool();
        }

        public void SetSize(double size)
        {
            var slot = SizeSlot;
            var (min, max) = slot.SizeRange();
            size = Math.Clamp(Math.Round(size), min, max);
            if (slot == BrushSlot.Eraser) Settings.EraserSize = size;
            else Settings.Brush(slot).Size = size;
            RefreshTool();
        }

        public void AdjustSize(int direction)
        {
            var slot = SizeSlot;
            double cur = slot == BrushSlot.Eraser ? Settings.EraserSize : Settings.Brush(slot).Size;
            double next = direction > 0 ? Math.Max(cur + 1, cur * 1.2) : Math.Min(cur - 1, cur / 1.2);
            SetSize(next);
        }

        public void CycleColor(int direction)
        {
            var colors = Palette.Colors.Concat(Settings.CustomColors).Select(h => Palette.Parse(h, Colors.Black)).ToList();
            var cur = Palette.Parse(Settings.Brush(ColorSlot).Color, Colors.Red);
            int i = colors.FindIndex(c => c.R == cur.R && c.G == cur.G && c.B == cur.B);
            i = i < 0 ? 0 : (i + direction + colors.Count) % colors.Count;
            SetColor(colors[i]);
        }

        public void AddCustomColor(Color c)
        {
            string hex = Palette.ToHex(Color.FromArgb(255, c.R, c.G, c.B));
            Settings.CustomColors.RemoveAll(h => string.Equals(h, hex, StringComparison.OrdinalIgnoreCase));
            Settings.CustomColors.Insert(0, hex);
            while (Settings.CustomColors.Count > 15) Settings.CustomColors.RemoveAt(Settings.CustomColors.Count - 1);
            SetColor(c);
            SaveSoon();
        }

        private void RefreshTool()
        {
            foreach (var o in _overlays)
            {
                o.ApplyTool(State.Tool);
                o.RestyleEditor();
            }
            _toolbar?.UpdateState();
            SaveSoon();
        }

        // ================================================================== history & ink

        public void PerformUndo()
        {
            CommitAllText();
            Undo.Undo();
        }

        public void PerformRedo()
        {
            CommitAllText();
            Undo.Redo();
        }

        public void ClearAll()
        {
            CommitAllText();
            if (!_overlays.Any(o => o.HasInk)) return;
            Undo.BeginGroup();
            try { foreach (var o in _overlays) o.ClearInk(); }
            finally { Undo.EndGroup(); }
            Fader.Reset();
        }

        public void ToggleInkHidden()
        {
            bool hide = !State.InkHidden;
            SetInkHidden(hide);
            if (hide && State.Tool != Tool.Cursor) SetTool(Tool.Cursor);
            _toolbar?.UpdateState();
        }

        private void SetInkHidden(bool hidden)
        {
            State.InkHidden = hidden;
            foreach (var o in _overlays) o.SetInkVisible(!hidden);
        }

        public void ToggleBoard(BoardMode mode)
        {
            if (State.Board == mode) SetBoard(BoardMode.None);
            else
            {
                SetBoard(mode);
                if (State.Tool == Tool.Cursor) SetTool(Settings.LastDrawTool);
            }
            _toolbar?.UpdateState();
            _tray?.Update();
        }

        private void SetBoard(BoardMode mode)
        {
            State.Board = mode;
            foreach (var o in _overlays) o.SetBoard(mode);
        }

        public void ToggleFading()
        {
            Settings.FadingInk = !Settings.FadingInk;
            if (!Settings.FadingInk) Fader.ReleaseAll();
            _toolbar?.UpdateState();
            _tray?.Update();
            SaveSoon();
        }

        public void ToggleHalo()
        {
            Settings.CursorHalo = !Settings.CursorHalo;
            ApplyHaloSettings();
            _toolbar?.UpdateState();
            _tray?.Update();
            SaveSoon();
        }

        private void ApplyHaloSettings()
        {
            if (_halo == null) return;
            _halo.Diameter = Settings.HaloSize;
            _halo.ShowClicks = Settings.HaloShowClicks;
            _halo.SetColor(Palette.Parse(Settings.HaloColor, Colors.Yellow), Settings.HaloOpacity);
            if (Settings.CursorHalo) _halo.Start(); else _halo.Stop();
        }

        // ================================================================== toolbar

        public bool ToolbarVisible => _toolbar != null && _toolbar.IsVisible;

        public void ToggleToolbar()
        {
            if (_toolbar == null) return;
            if (_toolbar.IsVisible)
            {
                _toolbar.CloseFlyouts();
                _toolbar.Hide();
            }
            else
            {
                _toolbar.Show();
                RaiseFloatingWindows();
            }
            _tray?.Update();
        }

        public void ShowToolbarFromOutside()
        {
            if (_toolbar == null) return;
            if (!_toolbar.IsVisible) _toolbar.Show();
            if (Settings.ToolbarCollapsed) ToggleCollapsed();
            RaiseFloatingWindows();
            _tray?.Update();
        }

        public void ToggleCollapsed()
        {
            Settings.ToolbarCollapsed = !Settings.ToolbarCollapsed;
            _toolbar?.CloseFlyouts();
            _toolbar?.UpdateState();
            SaveSoon();
        }

        // ================================================================== screenshots

        public async void TakeScreenshot(ScreenshotKind kind)
        {
            if (_capturing) return;
            _capturing = true;
            bool toolbarWasVisible = _toolbar?.IsVisible == true;
            bool haloWasOn = Settings.CursorHalo;
            var regionWindows = new List<RegionSelectWindow>();
            D.Bitmap result = null;
            try
            {
                _toolbar?.CloseFlyouts();
                CommitAllText();
                if (toolbarWasVisible) _toolbar.Hide();
                if (haloWasOn) _halo.Stop();
                await Task.Delay(200); // let the floating UI disappear from the screen

                if (kind == ScreenshotKind.Region)
                {
                    var tcs = new TaskCompletionSource<(RegionSelectWindow win, D.Rectangle? rect)>();
                    var under = ScreenCapture.ScreenUnderCursor();
                    RegionSelectWindow active = null;
                    foreach (var screen in WF.Screen.AllScreens)
                    {
                        var frozen = ScreenCapture.Grab(screen.Bounds);
                        var w = new RegionSelectWindow(screen, frozen);
                        w.Finished += (win, rect) => tcs.TrySetResult((win, rect));
                        regionWindows.Add(w);
                        if (screen.DeviceName == under.DeviceName) active = w;
                    }
                    foreach (var w in regionWindows) w.Show();
                    (active ?? regionWindows.FirstOrDefault())?.Activate();

                    var (chosenWin, chosen) = await tcs.Task;
                    if (chosen is D.Rectangle r && chosenWin != null)
                    {
                        var origin = chosenWin.ScreenBounds;
                        var local = new D.Rectangle(r.Left - origin.Left, r.Top - origin.Top, r.Width, r.Height);
                        local.Intersect(new D.Rectangle(0, 0, chosenWin.Frozen.Width, chosenWin.Frozen.Height));
                        if (local.Width > 0 && local.Height > 0)
                            result = chosenWin.Frozen.Clone(local, D.Imaging.PixelFormat.Format32bppArgb);
                    }
                }
                else
                {
                    var rect = kind == ScreenshotKind.AllScreens ? ScreenCapture.VirtualScreen() : ScreenCapture.ScreenUnderCursor().Bounds;
                    result = ScreenCapture.Grab(rect);
                }
            }
            catch (Exception ex)
            {
                App.LogCrash(ex);
                _tray?.ShowBalloon("Screenshot failed", ex.Message);
            }
            finally
            {
                foreach (var w in regionWindows)
                {
                    try { w.Close(); } catch { }
                    w.Frozen.Dispose();
                }
                if (toolbarWasVisible) _toolbar.Show();
                if (haloWasOn) _halo.Start();
                RaiseFloatingWindows();
                _capturing = false;
            }

            if (result != null) Deliver(result);
        }

        private void Deliver(D.Bitmap bmp)
        {
            try
            {
                var src = ScreenCapture.ToBitmapSource(bmp);
                string path = null, error = null;
                if (Settings.ScreenshotToClipboard) ScreenCapture.CopyToClipboard(src);
                if (Settings.ScreenshotToFile)
                {
                    try { path = ScreenCapture.Save(bmp, Settings.ScreenshotFolder); }
                    catch (Exception ex) { App.LogCrash(ex); error = "Couldn't save: " + ex.Message; }
                }

                if (Settings.ScreenshotNotify)
                {
                    string title = Settings.ScreenshotToClipboard && path != null ? "Screenshot copied and saved"
                                 : path != null ? "Screenshot saved"
                                 : Settings.ScreenshotToClipboard ? "Screenshot copied to clipboard"
                                 : "Screenshot taken";
                    string detail = error ?? (path != null ? Path.GetFileName(path) : "Paste it anywhere with Ctrl+V");
                    new ToastWindow(src, title, detail, path).Show();
                }
            }
            finally { bmp.Dispose(); }
        }

        public void OpenScreenshotFolder()
        {
            try
            {
                Directory.CreateDirectory(Settings.ScreenshotFolder);
                Process.Start(new ProcessStartInfo(Settings.ScreenshotFolder) { UseShellExecute = true });
            }
            catch (Exception ex) { App.LogCrash(ex); }
        }

        // ================================================================== settings & hotkeys

        public void OpenSettings()
        {
            if (_settingsWindow != null)
            {
                _settingsWindow.Activate();
                return;
            }
            _settingsWindow = new SettingsWindow(this);
            _settingsWindow.Closed += (s, e) => _settingsWindow = null;
            _settingsWindow.Show();
            _settingsWindow.Activate();
        }

        /// <summary>Re-apply everything after the settings window changed something.</summary>
        public void ApplySettings()
        {
            foreach (var o in _overlays)
            {
                o.ApplyTool(State.Tool);
                o.SetBoard(State.Board);
            }
            if (!Settings.FadingInk) Fader.ReleaseAll();
            ApplyHaloSettings();
            _toolbar?.ApplyLayout();
            _toolbar?.UpdateTooltips();
            _toolbar?.UpdateState();
            _tray?.Update();
            StartupManager.Apply(Settings.StartWithWindows);
            SaveSoon();
        }

        public void RegisterHotkeys()
        {
            if (_hotkeys == null) return;
            FailedHotkeys = _hotkeys.RegisterAll(Settings.AllHotkeys());
            _toolbar?.UpdateTooltips();
        }

        /// <summary>While the user is typing a new shortcut, stop Penny's own hotkeys from firing.</summary>
        public void SuspendHotkeys() => _hotkeys?.UnregisterAll();

        private void OnHotkey(HotkeyAction a)
        {
            if (_capturing) return;
            switch (a)
            {
                case HotkeyAction.ToggleDraw: ToggleDraw(); break;
                case HotkeyAction.CursorMode: SetTool(Tool.Cursor); break;
                case HotkeyAction.Pen: SetTool(Tool.Pen); break;
                case HotkeyAction.Highlighter: SetTool(Tool.Highlighter); break;
                case HotkeyAction.Eraser: SetTool(Tool.Eraser); break;
                case HotkeyAction.Line: SetTool(Tool.Line); break;
                case HotkeyAction.Arrow: SetTool(Tool.Arrow); break;
                case HotkeyAction.Rectangle: SetTool(Tool.Rectangle); break;
                case HotkeyAction.Ellipse: SetTool(Tool.Ellipse); break;
                case HotkeyAction.Text: SetTool(Tool.Text); break;
                case HotkeyAction.Undo: PerformUndo(); break;
                case HotkeyAction.Redo: PerformRedo(); break;
                case HotkeyAction.Clear: ClearAll(); break;
                case HotkeyAction.ToggleInk: ToggleInkHidden(); break;
                case HotkeyAction.Whiteboard: ToggleBoard(BoardMode.Whiteboard); break;
                case HotkeyAction.Blackboard: ToggleBoard(BoardMode.Blackboard); break;
                case HotkeyAction.FadingInk: ToggleFading(); break;
                case HotkeyAction.CursorHalo: ToggleHalo(); break;
                case HotkeyAction.ScreenshotRegion: TakeScreenshot(ScreenshotKind.Region); break;
                case HotkeyAction.ScreenshotScreen: TakeScreenshot(ScreenshotKind.CurrentScreen); break;
                case HotkeyAction.ScreenshotAll: TakeScreenshot(ScreenshotKind.AllScreens); break;
                case HotkeyAction.ToggleToolbar: ToggleToolbar(); break;
                case HotkeyAction.SizeUp: AdjustSize(+1); break;
                case HotkeyAction.SizeDown: AdjustSize(-1); break;
                case HotkeyAction.NextColor: CycleColor(+1); break;
                case HotkeyAction.PrevColor: CycleColor(-1); break;
            }
        }
    }
}
