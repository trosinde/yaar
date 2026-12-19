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

## D3 Exe and setup icon
`ApplicationIcon` gives the exe its icon; WPF windows take the exe icon when they set none, so the taskbar entry
follows. Velopack takes the same file with `--icon` for `Setup.exe` and `Update.exe`.
