## MODIFIED Requirements

### Requirement: Tray icon
The manager SHALL show a tray icon following the owner's MCP tray standard: drawn in code as the white check-Y (a
"Y" whose right arm runs out into a check mark) on the tile colour `#3538CD`, states `Running`, `Attention`, `Error`
and `Stopped`, tooltip "YAAR – <status>" of at most 63 characters. The same check-Y SHALL be the icon of
`YaarManager.exe`, `yaar.exe`, every manager window (title bar, taskbar, Alt+Tab), the start menu shortcut, the
notifications and `Yaar-win-Setup.exe`; install and update SHALL make Explorer reload its icon cache. Closing the window SHALL keep the manager running in the
tray; only "Exit" ends it.

#### Scenario: Error state
- **WHEN** no model source works or no project exists
- **THEN** the icon shows the check-Y with the red dot and the tooltip names the reason

#### Scenario: Stopped state
- **WHEN** the automation is paused
- **THEN** the icon shows the check-Y on a grey tile

#### Scenario: After an update
- **WHEN** an installed manager that showed the default icon updates to this version
- **THEN** start menu shortcut and taskbar button show the check-Y

#### Scenario: Close the window
- **WHEN** the user closes the manager window
- **THEN** the manager keeps running in the tray
