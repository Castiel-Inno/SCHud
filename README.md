# SC VR HUD

A VR HUD / OSD for **Star Citizen 5.x**, fed by the game's official local **Telemetry API** (gRPC).
It runs as a native **SteamVR overlay**: no OpenXR layer, no DLL injection, and it only *reads* telemetry.

> Work in progress. Tested so far on a Pimax Crystal Super through SteamVR; it should work on any SteamVR-compatible headset.

## Download
Grab the latest `ScHud.exe` from the [Releases page](https://github.com/Castiel-Inno/SCHud/releases) and run it. That is all: it is a single file, nothing to install.
The exe is unsigned, so Windows SmartScreen may warn: click *More info* then *Run anyway*.
See [CHANGELOG.md](CHANGELOG.md) for the version history.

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
- Windows 10/11 and SteamVR
- WebView2 runtime (included in Windows 11; the editor opens in your browser if it is missing)
- Game telemetry enabled in Star Citizen: *Options > Comms, FOIP, VR & Head Tracking > Game Telemetry*

## Using it
1. Start SteamVR, then run `ScHud.exe`.
2. On first launch it asks for your **telemetry passphrase**. You can change it later from the tray icon (*Telemetry passphrase...*).
   It can also be provided through the `SC_HUD_PASSPHRASE` environment variable.
3. Start Star Citizen. The editor window opens with the app; closing it keeps the HUD running in the tray.
   You can also open the editor in a browser at http://localhost:8080.

Keys in the editor: **A** anchors the selected panel where you are looking, **H** goes back to head anchoring,
**I** toggles an independent panel, **R** resets its position. Press **?** in the editor for the full list.

Your data lives in `%AppData%\ScHud` (`layout.json`, `passphrase.txt`, `schud.log`); the tray menu has a shortcut to it.
There is no console window; if something goes wrong, check `schud.log` or start with `ScHud.exe --debug` (or use *Debug console* in the tray menu).

## Building from source
You need the .NET 8 SDK and the Star Citizen SDK (the `.zip` that contains the telemetry `api.proto` and `types.proto`). It is not redistributed in this repository.

1. Download the Star Citizen SDK `.zip` and leave it in your Downloads folder (or in `C:\temp`). The version in the file name does not matter.
2. Run:

```powershell
.\setup.ps1                      # or: .\setup.ps1 -Sdk "D:\path\to\sdk.zip"   (a folder works too)
```

The script picks the newest `starcitizen…sdk` zip or folder it finds, copies the two `.proto` files to `proto\sc\game\telemetry\v1\`, downloads Valve's OpenVR API and builds a single `publish\ScHud.exe`.
Add `-- --debug` to `dotnet run` to get a console while developing.
## Notes
- The editor only listens on `localhost`, and the HUD never sends anything back to the game.
- The passphrase is stored in plain text in your user profile, like any local config file.
- No guarantee regarding anti-cheat (EAC). Use at your own risk.
- Parts of this code were written with the help of AI.

## License
MIT

Developed with the help of Claude (Anthropic).




