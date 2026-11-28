# Changelog

All notable changes to this project are documented here.

## [Unreleased]

### Added

- First cut: the Windows taskbar, coloured from the Greenlight running on the machine. Green while
  everything passes, amber while a pull request wants you, red when a pipeline breaks, and grey
  when there is no Greenlight to ask.
- Colouring through the accent colour and "Show accent colour on Start and taskbar", written to
  the registry and announced with the same `WM_SETTINGCHANGE` the Settings app sends. The palette
  is built with the chosen colour in slot 5, which is the slot the taskbar is drawn from.
- Giving the colour back. All six values it changes are written down on disk before anything is
  painted, absent ones included, and handed back on quit, on switching off, on request, and when
  Greenlight goes away with the grey turned off. If the note cannot be written, nothing is
  painted.
- "Pick an accent colour from my background" turned off while borrowing, so Windows and a
  changing wallpaper do not take turns at the taskbar.
- A two-second settle, and deliberately nothing for a build being under way.
- Four colours in `taskbar.json`, a mistyped one falling back to its own default only.
- A tray menu for the settle, the grey, restoring on exit, giving it back now, editing and
  reloading the file, and "Start with Windows".

### Changed

- .NET 11, Avalonia 12.2, Greenlight SDK 1.2.3 and MeddlingIdiot.Velopack 1.2.3.
- The tray icon is registered with the application, without which Avalonia 12.2 shows no icon at
  all. Here that matters more than anywhere: with no window, the tray's Quit is the only clean
  way out, and so the only way your own accent colour is handed back.
