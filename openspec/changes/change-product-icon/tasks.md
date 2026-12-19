# Tasks: change-product-icon

## 1. Manager
- [x] 1.1 Tray glyph as check-Y strokes in `TrayIcon.CreateIcon` (D1, D2). Verify: CI build; manual check on Windows of the four states at 100 % and 150 % scaling.
- [x] 1.2 `Assets/yade.ico` and `ApplicationIcon` (D1, D3). Verify: CI build; exe and taskbar entry show the check-Y (manual check on Windows).
- [x] 1.3 Window header as vector check-Y (D1). Verify: CI build; manual check light and dark.

## 2. Release
- [x] 2.1 `vpk pack --icon` (D3). Verify: next release; `Yade-win-Setup.exe` shows the check-Y in Explorer.

## 3. Docs
- [x] 3.1 Decision 62, manual chapter "The window". Verify: review in the pull request.
