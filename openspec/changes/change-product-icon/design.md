# Design: change-product-icon

## D1 One geometry, three places
The glyph lives in a 24 × 24 frame on the tile `x 1, y 1, 22 × 22, radius 5`, colour `#3538CD`:
- left arm and check: `5.8,9.6 → 10.6,14.2 → 18.8,4.8`
- stem: `10.6,14.2 → 10.6,19.6`
- white stroke 2.7, round caps and joins.

`TrayIcon.CreateIcon` scales it with `size / 24` (GDI+ `DrawLines`, no font, so it no longer depends on Segoe UI);
`MainWindow.xaml` uses the same path data in a `Viewbox`; `Assets/yade.ico` is rendered from the same numbers
(PNG-compressed entries, 16 to 256 px).

## D2 Status marks unchanged
Dot top right (yellow attention, red error, white ring) and grey tile for stopped stay as in the tray standard. The
dot sits over the end of the long arm; the glyph stays readable because the stem and the left arm are free.

## D3 Everywhere, set explicitly
Owner feedback: taskbar and start menu kept showing the default icon. So the icon is set at every place instead of
relying on defaults:
- `ApplicationIcon` on `YadeManager.exe` and `yade.exe`: Explorer, start menu shortcut (Velopack points it to the
  exe), task manager, terminal.
- `Icon` as a WPF resource with the full pack URI (`pack://application:,,,/YadeManager;component/Assets/yade.ico`, so it also resolves when another assembly loads the window, as the screenshot renderer does) on every window: title bar, taskbar button, Alt+Tab.
- Notifications without a stock icon (`ToolTipIcon.None`), so Windows shows the tray icon in them.
- Velopack `--icon` for `Setup.exe`, `Update.exe` and the entry under "Installed apps".
- Explorer caches icons per path, and the start menu shortcut keeps its path across updates. After install and
  update the hook runs `ie4uinit.exe -show` so Explorer reloads them (best effort, logged).
