# Proposal: change-product-icon

## Why
The owner wants a more distinctive icon than the plain "Y" in Segoe UI. From four drafts (merge-Y, check-Y, jade
stone, diff lens) he chose the **check-Y**: a "Y" whose right arm runs out into a check mark – it reads as the
letter and as "checked" at once. Besides, `YadeManager.exe` and the setup have no icon of their own yet; Windows
shows the default one.

## What Changes
- Tray icon: the glyph is the check-Y drawn as two strokes (no font), on the same tile, with the same state dots and
  the grey tile when stopped (decision 62).
- New `src/Yade.Manager/Assets/yade.ico` (16, 20, 24, 32, 40, 48, 64, 256 px) as `ApplicationIcon`: exe, window and
  taskbar entry.
- Window header: the check-Y as a vector instead of the "Y" text on a border.
- Setup: `vpk pack --icon` with the same file, so `Yade-win-Setup.exe` carries it.
- Owner feedback "use it consistently everywhere": every window sets the icon, `yade.exe` gets it too,
  notifications show it, and install and update make Explorer reload its icon cache, so start menu and taskbar no
  longer keep the default icon.
- Docs: decision 62, manual chapter "The window" (tray paragraph).

## Capabilities

### New Capabilities
_None._

### Modified Capabilities
- `manager-shell`: requirement "Tray icon" names the glyph and the product icon.

## Impact
- Code: `src/Yade.Manager/Tray/TrayIcon.cs`, `MainWindow.xaml`, `Yade.Manager.csproj`, `Assets/yade.ico`.
- Release: `.github/workflows/release.yml` (setup step).
- No change to `Yade.Application` or the command line.
