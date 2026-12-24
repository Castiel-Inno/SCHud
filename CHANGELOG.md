# Changelog

All notable changes to this project are documented here.
The format follows [Keep a Changelog](https://keepachangelog.com/) and the project uses [Semantic Versioning](https://semver.org/).

## [Unreleased]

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

[Unreleased]: https://github.com/Castiel-Inno/sc-vr-hud/compare/v0.1.0...HEAD
[0.1.0]: https://github.com/Castiel-Inno/sc-vr-hud/releases/tag/v0.1.0
