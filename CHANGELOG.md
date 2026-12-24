# Changelog

All notable changes to this project are documented here.
The format follows [Keep a Changelog](https://keepachangelog.com/) and the project uses [Semantic Versioning](https://semver.org/).

## [Unreleased]
### Fixed
- The "&" in the passphrase dialog text was swallowed ("VR  Head Tracking")

## [0.2.1] - 2026-12-24
### Fixed
- Restarting right after closing a previous instance could leave the HUD invisible in the headset (SteamVR still held the overlay keys, and the error was silent). Overlay creation is now retried for up to 15 seconds, logged, and reported if it fails

## [0.2.0] - 2026-12-24
### Added
- Single self-contained `ScHud.exe`: the editor, the OpenVR library and the default layout are embedded
- No console window by default; `--debug` (or tray menu > Debug console) opens one, and everything is logged to `schud.log`
- Telemetry passphrase prompt on first launch, editable later from the tray menu (also read from the `SC_HUD_PASSPHRASE` environment variable)
- Single instance: launching the exe again just opens the editor in your browser
- Clear message when SteamVR is not running
- Tray menu: version, telemetry passphrase, open data folder, debug console

### Changed
- All user data now lives in `%AppData%\ScHud` (`layout.json`, `passphrase.txt`, `schud.log`); an existing `layout.json` next to the exe is migrated on first launch
- Tray menu and window title are in English
- Editor: the 3D front view is closed by default (and remembers its state), and stops refreshing while the window is hidden
- Editor: English is the default language
- Removed the Stealth mode (not present in the game)

### Fixed
- The passphrase no longer has to be in `C:\temp\sc_passphrase.txt` (that file is still read if present)

## [0.1.0] - 2026-12-24
First public pre-release.

### Added
- Native SteamVR overlay fed by the Star Citizen Telemetry API (gRPC, read-only)
- HUD fixed in space or following the head, with independent panels per block
- Default layout plus optional per-ship layout, automatic SCM / NAV / on foot / salvage / mining switching
- Manufacturer themes (RSI, Drake, Aegis, Anvil, Origin, MISC, Crusader, Kruger, Greycat, Tumbril, Vanduul and more)
- Any telemetry value usable in any mode, values scaled x100 where needed, shield faces above 100% supported
- Blocks that hide automatically (threshold, maximum value, or empty value)
- WYSIWYG editor in a WebView2 window with tray icon, French and English: drag and drop, resize, snapping,
  right-click menu, undo/redo, keyboard shortcuts, top view with zoom, 3D front view
- Supersampled rendering for crisp text in the headset

### Known limitations
- The passphrase is read from `C:\temp\sc_passphrase.txt`
- Several files must stay in the same folder (exe, `editor.html`, `openvr_api.dll`, `layout.json`)
- Panels follow the SteamVR space, not Star Citizen's internal recenter
- Theme colours other than RSI are approximations
- No anti-cheat guarantee. Use at your own risk

[Unreleased]: https://github.com/Castiel-Inno/sc-vr-hud/compare/v0.2.1...HEAD
[0.2.1]: https://github.com/Castiel-Inno/sc-vr-hud/compare/v0.2.0...v0.2.1
[0.2.0]: https://github.com/Castiel-Inno/sc-vr-hud/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/Castiel-Inno/sc-vr-hud/releases/tag/v0.1.0
