# Cinnamon CCTV Tiler — Windows port

A native Windows desktop app with the same CCTV-style window tiling features as
the Cinnamon/Linux app: automatic tiling, **Fit into tiles**, the preset picker
and editor, the **Never tile** exclusion list, lone-window placement and a tray
toggle. It is a standalone tiler for Windows 7, 8, 8.1, 10 and 11 — no Python, GTK,
Cinnamon or greenTile installation is needed. A prebuilt `dist/CctvTiler.exe`
is included; `build.bat` rebuilds it from source.

> **Tested so far:** the pure layout/preset/settings/localisation logic builds and
> passes its test suite on Linux, and the Windows `net40` executable builds
> cleanly. The Win32 window placement and the WinForms UI have **not** been run on
> a real Windows desktop in this environment — they need a manual smoke test on
> Windows.

## Quick start

1. Copy the `windows` folder to the Windows PC (the included `dist\CctvTiler.exe`
   runs without building), or clone the repository to build from source.
2. Double-click **`install.bat`** (or run `build.bat` then `install.bat`).
   - `install.bat` uses the included `dist\CctvTiler.exe`; if it is missing it
     builds it with the .NET Framework 4.x compiler that ships with Windows
     8/8.1/10/11 and with .NET Framework 4.x on Windows 7.
   - It then copies the app to `%LOCALAPPDATA%\Programs\CCTV-Tiler\`.
   - It creates **CCTV Tiler** shortcuts in the Start Menu, Desktop and Startup
     and launches the app.
   - No administrator rights are needed.
3. Open the app from the tray icon, Start Menu or Desktop. Closing the window
   keeps it running in the notification area; use the tray menu's **Exit** to
   quit.

**Windows 7** does not include .NET Framework 4.x by default — install .NET
Framework 4.0 or newer (4.8 recommended) first. Windows 8/8.1 include 4.5, and
Windows 10/11 include 4.8, so the app runs out of the box there.

To uninstall, run **`uninstall.bat`**. It removes the installed app and its
shortcuts but keeps your settings in `%APPDATA%\CCTV-Tiler\settings.json`.

## Supported behaviour

| Feature | How it works on Windows |
| --- | --- |
| **Automatic tiling** | A 350 ms timer tracks normal top-level windows and places them into slots derived from the active preset. Turning it off stops moving windows but keeps the app and tray icon running. |
| **Fit into tiles** | With **Fit ON** and desktop composition (DWM) available, each unfocused window is shown as a live DWM thumbnail of the whole window scaled into its fitted slot. Click a preview to bring that real window forward in its fitted rectangle for normal interaction; when focus leaves it, it returns to preview. Drag a preview or an active tiled window onto another tile to swap. Without DWM composition (e.g. Windows 7 Basic theme) or if a thumbnail cannot be created, Fit ON falls back to resizing the native window to the largest work-area-aspect rectangle that fits inside its slot. With **Fit OFF**, each window fills its whole slot edge to edge. |
| **Layout presets** | Same rules and geometry as greenTile: column stacks, optional column span weights, last matching `min` rule wins, `FillStacks` extends the last column or drops cells from the highest/rightmost column. Ships with **CCTV auto: 1 master + slaves** (the live default) and **Equal grid (4/6/8)**; **New preset…** creates custom 2–9 window layouts. |
| **Never tile** | `Window class` matches a Win32 window class name or the process executable (with or without `.exe`); `Title contains` is a case-insensitive substring; `Application id` matches the process executable or Windows AUMID. |
| **Lone window** | The default `singleWindowMode` is `center`: a lone window sits at 55.62 % of the work-area width and 90 % of its height, centred. With Fit ON it is contained in that centred slot (55.62 % of the work area in both axes, centred), matching the Linux fit extension. `fill` and `leave` modes are honoured if set in `settings.json`. |
| **Drag to swap** | Drag a tiled window (or a preview over the overlay) onto another tile and release: the two windows exchange places in the layout. Dropping it back in its own tile (or outside every tile) returns it to its slot; a preview thumbnail snaps back while dragging. |
| **Multi-monitor** | Windows are grouped by monitor and tiled independently inside each monitor's work area (`rcWork`, excluding the taskbar). |
| **Tray** | Tray menu: Open CCTV Tiler, Fit into tiles (checked = ON), Automatic tiling (checked = ON), Exit. Closing the main window hides it to the tray. A single-instance mutex prevents duplicates. |
| **Language** | English source strings plus Russian and Uzbek catalogues parsed from the embedded `po/ru.po` and `po/uz.po` resources, selected from `LANGUAGE` / `LC_ALL` / `LANG` / UI culture. |

### What gets tiled and ignored

- Tiles visible, unowned top-level windows with a title and a normal resize
  frame (`WS_THICKFRAME`).
- Skips minimized, maximized (`IsZoomed`), fullscreen/covering-monitor, DWM
  cloaked, tool windows, owned dialogs/popups, shell/desktop windows and the
  tiler's own windows.
- Skips placement while the left mouse button is held down, so it does not fight
  a drag or resize. On release, a window dropped on another tile swaps its place
  in the order with that window.
- Window order is tracked per HWND with a stable sequence; a window already at
  its target rectangle (within 2 px) is not touched. Windows that refuse a size
  (minimum-size apps) are retried only after their frame/target changes or a
  short pause, not hammered every tick.
- Uses `DwmGetWindowAttribute(DWMWA_EXTENDED_FRAME_BOUNDS)` to compensate for
  Windows 10/11 invisible DWM resize borders, falling back to `GetWindowRect`
  when DWM is unavailable (e.g. basic theme or disabled composition).

### Live preview mode (Fit ON) and its limits

Cinnamon's fit extension scales the compositor actor, so the window's contents
shrink visually while the app keeps its original logical size. A normal Windows
app cannot scale another process's live window with full native input, so the
Windows port uses **live DWM thumbnail previews** instead:

- A borderless, never-activated overlay sits directly above the desktop on each
  monitor with previews. Each source window is parked at its full work-area size
  behind the overlay, and its DWM thumbnail is drawn scaled into its fitted slot.
  The whole window, including its title bar, is visible and updates live.
- The overlay does not take focus, so other apps, menus and dialogs stay above
  it. Clicking a preview raises that real source window into its fitted
  rectangle, resizes it natively and activates it for normal mouse/keyboard use.
  When focus leaves that window, it is parked behind the overlay and returns to
  preview. Menus and dialogs owned by the focused window keep it active.
- Thumbnails are read-only. Menus, dropdowns, tooltips, IME candidate windows,
  separate unowned popups and DRM/capture-excluded surfaces are not part of the
  thumbnail (they may appear over the overlay or render black). Applications that
  enforce a minimum window size may refuse the fitted size.
- With **Fit OFF**, or when DWM composition is unavailable (for example Windows 7
  Basic theme), Fit ON falls back to resizing the native window to the contained
  rectangle. In that fallback the whole frame fits its slot, but app contents
  render at 100 % scale rather than being zoomed down.
- Turning Fit off, disabling Automatic tiling, excluding a window or exiting the
  app restores parked windows to visible tiles; minimized or closed source
  windows are not left hidden.

**Manual Windows testing still required:** this Linux environment cannot run
Win32 overlays, DWM thumbnails or focus hand-off. On real hardware check Fit ON
preview rendering on Windows 7, 8.1, 10 and 11; clicking previews and typing;
clicking/dragging between previews and active windows; Alt+Tab and taskbar
activation; minimize/maximize/close of previewed windows; restore on Fit OFF,
auto off and Exit; Windows 7 Basic theme fallback; multi-monitor/mixed-DPI
placement; and popups/menus/DRM content.

## Settings file

Stored at:

```
%APPDATA%\CCTV-Tiler\settings.json
```

It is read before edits and written atomically (temporary file then replace) so
external changes are preserved where possible. Schema:

```json
{
  "version": 1,
  "enabled": true,
  "fit": true,
  "preset": "cctv_auto",
  "singleWindowMode": "center",
  "presets": [
    {
      "id": "cctv_auto",
      "name": "CCTV auto: 1 master + slaves",
      "rules": [{ "min": 2, "stacks": [1, 1], "spans": [10, 10] }]
    }
  ],
  "exclusions": [{ "match": "class", "text": "chrome.exe" }]
}
```

If the file is invalid JSON or has wrong field types, the app reports the error,
disables editing for that session and **never overwrites the corrupt file**. Fix
or delete it, then restart. A missing file is created with the defaults above.

## Build from source

### Windows without an SDK (built-in compiler)

Run `build.bat` from a repository checkout (it reads the `..\po` catalogues). It
uses `%WINDIR%\Microsoft.NET\Framework[64]\v4.0.30319\csc.exe` and writes
`dist\CctvTiler.exe`:

```bat
build.bat
```

### Cross-build with the .NET SDK (any OS)

The project targets `.NET Framework 4.0`, `AnyCPU`, C# 5 language level, so the
result runs on Windows 7 with .NET 4.x and out of the box on Windows 8/8.1/10/11:

```bash
dotnet build windows/CctvTiler.csproj -c Release
# output: windows/bin/Release/net40/CctvTiler.exe
```

It uses `Microsoft.NETFramework.ReferenceAssemblies.net40` (restored by NuGet)
when building on Linux/macOS; run it from a repository checkout so `..\po`
catalogues are present.

### Tests

The pure model and PO parser are covered by a console test harness that runs on
any OS with the .NET 8 SDK:

```bash
dotnet run --project windows/tests/CoreTests.csproj -c Release
```

## Source layout

| File | Role |
| --- | --- |
| `Program.cs` | `Main`, DPI awareness, single-instance mutex, settings path |
| `TilerCore.cs` | Pure layout math (`FillStacks`, split/spans, lone center, `FitRect`), presets, exclusions, JSON parser/writer, settings load/save |
| `Localization.cs` | Embedded PO parser and `L.T` / `L.F` lookup |
| `Win32.cs` | P/Invoke: enumerate windows, DWM visible frames, place windows, monitor work areas, process/AUMID |
| `TilingEngine.cs` | Timer tick: grouping per monitor, stable order, preview/active placement, drag swap and min-size retry guard |
| `PreviewManager.cs` | Per-monitor no-activate overlays, DWM thumbnail registration and preview click/drag handling |
| `Ui.cs` | Shared colours, fonts, flat buttons, app icon loader |
| `MainForm.cs` | Main card UI, tray icon/menu, settings persistence, actions |
| `NewPresetDialog.cs` | Preset name plus 2–9 window stack rows |
| `CctvTiler.csproj`, `app.manifest`, `cctv-tiler.ico` | net40 project, Win7–Win10 compatibility manifest, icon |
| `dist/CctvTiler.exe` | prebuilt AnyCPU net40 executable (same build as the project) |
| `build.bat`, `install.bat`, `uninstall.bat` | Windows build/install/uninstall helpers |
| `tests/` | Core model and localisation tests (net8 console harness) |

## Known limitations / not yet verified on Windows

- The Win32 placement loop, DWM border compensation, per-monitor work areas,
  tray behaviour, shortcut creation, the WinForms UI and the Fit ON live preview
  overlay/thumbnails/activation have not been exercised on a Windows machine in
  this repository's Linux environment. The executable compiles with .NET 4.0
  reference assemblies, but manual testing on Windows 7, 10 and 11 is still
  required.
- Fit ON previews are read-only thumbnails; only the clicked/focused window is
  interactive at native scale, and without DWM composition Fit ON resizes native
  windows rather than scaling contents (see above).
- The UI is system-DPI aware (not per-monitor DPI v2), so on mixed-DPI
  multi-monitor setups Windows may scale the UI; window coordinates themselves
  are physical pixels.
- Presets are stored in the Windows app's own `settings.json`; the app does not
  read or modify Cinnamon greenTile settings.
