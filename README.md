# SC VR HUD

A VR HUD / OSD for **Star Citizen 5.x**, fed by the game's official local **Telemetry API** (gRPC).
It runs as a native **SteamVR overlay**: no OpenXR layer, no DLL injection, and it only *reads* telemetry.

> Work in progress. Tested so far on a Pimax Crystal Super through SteamVR; it should work on any SteamVR-compatible headset.

## Features
- HUD **fixed in space** or **following your head**; any block can also get its own independent panel
- **Automatic switching** between SCM, NAV, on foot, salvage and mining
- A default layout, plus an optional separate layout **per ship**
- **Themes per manufacturer** (RSI, Drake, Aegis, Anvil, Origin, MISC, Crusader, Kruger, Greycat, Tumbril, Vanduul and more), fully editable
- **Any telemetry value in any mode** (speed, shields per face, hull, quantum, power, weapons, vitals...)
- Blocks can **hide automatically** (e.g. when health is full, or when a value is empty)
- **WYSIWYG editor** (English / French): drag and drop, resize, snapping, right-click menu, undo/redo,
  a top view and a 3D front view to place panels exactly where they appear in the headset

## Requirements
- Windows 10/11, SteamVR, .NET 8 SDK
- WebView2 runtime (included in Windows 11; the editor falls back to your browser if missing)
- Game telemetry enabled in Star Citizen: *Options > Comms, FOIP, VR & Head Tracking > Game Telemetry*
- Your telemetry passphrase saved in `C:\temp\sc_passphrase.txt`
- The `.proto` files from the Star Citizen SDK (not redistributed here)

## Getting started
1. Clone this repository.
2. Copy `layout.example.json` to `layout.json`.
3. Run `setup.ps1`: it copies the `.proto` files from your local SDK folder, downloads the OpenVR API and starts the app. Adjust the SDK path in the script if yours differs.
4. Start Star Citizen, then use the editor window (also reachable from the tray icon, or at http://localhost:8080) to build your layout.

Keys in the editor: **A** anchors the selected panel where you are looking, **H** goes back to head anchoring,
**I** toggles an independent panel, **R** resets its position. Press **?** in the editor for the full list.

## Notes
- The editor only listens on `localhost`, and the HUD never sends anything back to the game.
- No guarantee regarding anti-cheat (EAC). Use at your own risk.
- Parts of this code were written with the help of AI.

## License
MIT

## Download
Grab the latest build from the [Releases page](https://github.com/Castiel-Inno/sc-vr-hud/releases). Unzip it, put your telemetry passphrase in `C:\temp\sc_passphrase.txt`, run `ScHud.exe`. The exe is unsigned, so Windows SmartScreen may warn: click *More info* then *Run anyway*.
See [CHANGELOG.md](CHANGELOG.md) for the version history.

## Download
Grab the latest build from the [Releases page](https://github.com/Castiel-Inno/sc-vr-hud/releases). Unzip it, put your telemetry passphrase in `C:\temp\sc_passphrase.txt`, run `ScHud.exe`. The exe is unsigned, so Windows SmartScreen may warn: click *More info* then *Run anyway*.
See [CHANGELOG.md](CHANGELOG.md) for the version history.
