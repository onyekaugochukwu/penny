# Penny

**Draw, highlight, type and point anywhere on your screen.** Penny puts a sheet of glass over all your monitors. Mark up slides, videos, websites and apps while you teach, present or record, then flip back to your apps with one click and keep the ink.

Penny is a native Windows app (C# / WPF on .NET 8). Ink is drawn on Windows' real-time stylus thread, so strokes stay right under the pen tip.

## Download

Every push to `main` builds Penny on GitHub's Windows machines:

1. Open the **Actions** tab → the latest **Build Penny** run.
2. Download **Penny-win-x64** (or **Penny-win-arm64** for Snapdragon/ARM PCs).
3. Unzip and run `Penny.exe`. You don't need to install .NET.

Push a tag such as `v1.0.0` and the workflow also publishes a GitHub Release with zipped downloads.

> Windows SmartScreen may warn about an unsigned app the first time. Click **More info → Run anyway**, or sign the exe with your own code-signing certificate.

## Features

### Drawing
| | |
|---|---|
| **Pen** | Pressure-sensitive on pens and tablets, with smoothing. Multi-touch works too. |
| **Highlighter** | Chisel tip, see-through, and always drawn under pen ink. |
| **Eraser** | Whole-stroke or partial erasing. The back of a stylus erases. It also removes text. |
| **Shapes and arrows** | Line, arrow, rectangle and ellipse. Hold **Shift** to snap angles or draw squares and circles. Hold **Ctrl** to draw from the centre. |
| **Text** | Click anywhere and type, in any colour and size. Click existing text to edit it. **Enter** finishes and **Shift+Enter** adds a new line. |
| **Colours** | 24 colours, a custom colour picker (HSV square, hue bar, hex input) and up to 15 saved colours. The pen, highlighter and text each remember their own colour and size. |
| **Brush size** | Slider, presets, mouse wheel or hotkeys. The cursor previews the real brush size and colour. |

### Presenting
- **Cursor mode**: click through to your apps while the ink stays on screen.
- **Whiteboard and blackboard**: one click each. The blackboard colour can be changed.
- **Fading ink**: marks fade away a moment after you draw them. You set the delay and fade time.
- **Highlighted cursor**: a soft halo follows the mouse, with optional click rings (left and right clicks in different colours).
- **Hide/show ink** without losing it.
- **Undo/redo** across every screen. **Clear all** can be undone too.
- **Multiple monitors**, including mixed DPI scaling. Plugging monitors in or out is handled while Penny runs.

### Screenshots
- Capture a selected area, the current screen, or all screens. Your ink is included; the toolbar and cursor halo are not.
- Copy to the clipboard and/or save as PNG (default folder: `Pictures\Penny`). A preview card offers **Open** and **Show in folder**.

### Toolbar and app
- Floating dark toolbar that never steals focus from the app you're presenting. Drag it by the Penny logo and it snaps to screen edges.
- Vertical or horizontal layout, adjustable size, and it shrinks automatically on small screens.
- **Collapse** it to a small Penny coin. Double-click the logo or use the collapse button.
- **Ghost mode** hides the toolbar completely while hotkeys keep working.
- Tray icon with quick actions. Optional start with Windows. Only one copy of Penny runs at a time.
- Settings are saved to `%AppData%\Penny\settings.json`.

## Default shortcuts (work from any app)

| Action | Keys |
|---|---|
| Toggle drawing on/off | `Ctrl+Alt+D` |
| Cursor · Pen · Highlighter · Eraser | `Ctrl+Shift+1` · `2` · `3` · `4` |
| Line · Arrow · Rectangle · Ellipse · Text | `Ctrl+Shift+5` · `6` · `7` · `8` · `9` |
| Undo · Redo | `Ctrl+Alt+Z` · `Ctrl+Alt+Y` |
| Clear all ink | `Ctrl+Alt+C` |
| Hide/show ink | `Ctrl+Alt+H` |
| Whiteboard · Blackboard | `Ctrl+Alt+W` · `Ctrl+Alt+B` |
| Fading ink | `Ctrl+Alt+F` |
| Highlighted cursor | `Ctrl+Alt+M` |
| Screenshot: area · screen · all screens | `Ctrl+Alt+S` · `Ctrl+Alt+P` · `Ctrl+Alt+Shift+P` |
| Ghost mode (hide toolbar) | `Ctrl+Alt+G` |
| Bigger · smaller brush | `Ctrl+Alt+=` · `Ctrl+Alt+-` |
| Next · previous colour | `Ctrl+Alt+]` · `Ctrl+Alt+[` |

While drawing: **Esc** returns to cursor mode, **Ctrl+Z / Ctrl+Y** undo and redo, and the **mouse wheel** changes the brush size. Every global shortcut can be changed in **Settings → Shortcuts**. Penny warns you if another app already uses one.

## Building it yourself

You need Windows 10/11 and the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
dotnet run --project src/Penny            # run in debug
dotnet publish src/Penny -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:PublishReadyToRun=true -o publish
```

Open `src/Penny/Penny.csproj` in Visual Studio 2022 or JetBrains Rider for a full IDE.

### Project layout
```
src/Penny/
  App.xaml(.cs)            startup, single instance, error logging
  PennyController.cs       all actions: tools, undo, boards, screenshots, hotkeys
  Core/                    settings, hotkeys, undo manager, fading ink, shapes, cursors, capture, Win32
  Views/OverlayWindow.cs   transparent per-monitor ink layer (InkCanvas)
  Views/ToolbarWindow.*    the floating toolbar and its flyouts
  Views/…                  colour picker, cursor halo, screenshot selector, toast, settings, tray
  Themes/                  styles and the icon set (generated from tools/icons.py)
tools/                     icon and logo sources (Python, render with cairosvg)
```

If something goes wrong, Penny keeps running and writes details to `%AppData%\Penny\penny-errors.log`.
