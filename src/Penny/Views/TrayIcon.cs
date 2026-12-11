using System;
using System.Windows;
using D = System.Drawing;
using WF = System.Windows.Forms;

namespace Penny
{
    /// <summary>Notification-area icon with quick actions. Keeps Penny reachable in ghost mode.</summary>
    public sealed class TrayIcon : IDisposable
    {
        private readonly PennyController _c;
        private readonly WF.NotifyIcon _icon;
        private readonly WF.ToolStripMenuItem _toolbar, _draw, _white, _black, _fade, _halo;

        public TrayIcon(PennyController controller)
        {
            _c = controller;

            D.Icon ico;
            try
            {
                var res = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/penny.ico"));
                ico = new D.Icon(res.Stream, WF.SystemInformation.SmallIconSize);
            }
            catch { ico = D.SystemIcons.Application; }

            var menu = new WF.ContextMenuStrip { ShowImageMargin = false, ShowCheckMargin = true };
            _toolbar = Item("Show toolbar", () => _c.ToggleToolbar());
            _draw = Item("Drawing on", () => _c.ToggleDraw());
            _white = Item("Whiteboard", () => _c.ToggleBoard(BoardMode.Whiteboard));
            _black = Item("Blackboard", () => _c.ToggleBoard(BoardMode.Blackboard));
            _fade = Item("Fading ink", () => _c.ToggleFading());
            _halo = Item("Highlighted cursor", () => _c.ToggleHalo());

            var shots = new WF.ToolStripMenuItem("Screenshot");
            shots.DropDownItems.Add(Item("Select an area", () => _c.TakeScreenshot(ScreenshotKind.Region)));
            shots.DropDownItems.Add(Item("This screen", () => _c.TakeScreenshot(ScreenshotKind.CurrentScreen)));
            shots.DropDownItems.Add(Item("All screens", () => _c.TakeScreenshot(ScreenshotKind.AllScreens)));
            shots.DropDownItems.Add(new WF.ToolStripSeparator());
            shots.DropDownItems.Add(Item("Open screenshots folder", () => _c.OpenScreenshotFolder()));

            menu.Items.Add(_toolbar);
            menu.Items.Add(_draw);
            menu.Items.Add(new WF.ToolStripSeparator());
            menu.Items.Add(Item("Undo", () => _c.PerformUndo()));
            menu.Items.Add(Item("Clear all ink", () => _c.ClearAll()));
            menu.Items.Add(new WF.ToolStripSeparator());
            menu.Items.Add(_white);
            menu.Items.Add(_black);
            menu.Items.Add(_fade);
            menu.Items.Add(_halo);
            menu.Items.Add(shots);
            menu.Items.Add(new WF.ToolStripSeparator());
            menu.Items.Add(Item("Settings…", () => _c.OpenSettings()));
            menu.Items.Add(Item("Exit Penny", () => _c.Exit()));
            menu.Opening += (s, e) => Update();

            _icon = new WF.NotifyIcon
            {
                Icon = ico,
                Text = "Penny — draw on your screen",
                ContextMenuStrip = menu,
                Visible = true,
            };
            _icon.MouseClick += (s, e) =>
            {
                if (e.Button == WF.MouseButtons.Left) _c.ShowToolbarFromOutside();
            };
            Update();
        }

        private WF.ToolStripMenuItem Item(string text, Action action)
        {
            var item = new WF.ToolStripMenuItem(text);
            // Run on the WPF dispatcher once the menu has closed.
            item.Click += (s, e) => Application.Current.Dispatcher.BeginInvoke(action);
            return item;
        }

        public void Update()
        {
            _toolbar.Checked = _c.ToolbarVisible;
            _draw.Checked = _c.State.Tool != Tool.Cursor;
            _white.Checked = _c.State.Board == BoardMode.Whiteboard;
            _black.Checked = _c.State.Board == BoardMode.Blackboard;
            _fade.Checked = _c.Settings.FadingInk;
            _halo.Checked = _c.Settings.CursorHalo;

            var draw = _c.Settings.GetHotkey(HotkeyAction.ToggleDraw);
            _draw.ShortcutKeyDisplayString = draw.IsEmpty ? "" : draw.ToString();
            var tb = _c.Settings.GetHotkey(HotkeyAction.ToggleToolbar);
            _toolbar.ShortcutKeyDisplayString = tb.IsEmpty ? "" : tb.ToString();
        }

        public void ShowBalloon(string title, string text)
        {
            try { _icon.ShowBalloonTip(5000, title, text, WF.ToolTipIcon.None); } catch { }
        }

        public void Dispose()
        {
            _icon.Visible = false;
            _icon.Dispose();
        }
    }
}
