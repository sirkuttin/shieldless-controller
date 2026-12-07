# Development setup

## Requirements

- .NET 10 SDK
- [ViGEmBus](https://github.com/nefarius/ViGEmBus): virtual Xbox 360 controller driver
- [HidHide](https://github.com/nefarius/HidHide) (`winget install Nefarius.HidHide`): hides the raw controller from games

## Projects

| Project | What it is |
|---|---|
| `src/ShieldController.Core` | HID access, report decoding, command channel, Xbox bridge, HidHide handling, Bluetooth pairing |
| `src/ShieldController.App` | Tray app (`ShieldController.exe`) |
| `src/ShieldController.Cli` | Console front end for testing (`--probe`, `--pair`) |

Don't run the tray app and the console tool at the same time: each would create its own virtual Xbox controller.

## HidHide

The app manages HidHide itself (`HidHideGuard`):

- On start it adds its own exe to HidHide's allow list and turns hiding on.
- Each controller it connects to is hidden from other apps; on exit those entries are removed again,
  so the raw controller works as a plain HID device while the app isn't running. After a crash they stay hidden until the next start.
- The allow list is per exe path, so every build folder registers itself the first time it runs.
- A device that was already connected when HidHide was installed only disappears after it restarts once (replug it).

Inspect the current state with:

```powershell
& 'C:\Program Files\Nefarius Software Solutions\HidHide\x64\HidHideCLI.exe' --app-list --dev-list --cloak-state
```

## Running

```powershell
dotnet run --project src\ShieldController.App            # tray app
dotnet run --project src\ShieldController.Cli            # console Xbox 360 emulation
dotnet run --project src\ShieldController.Cli -- --probe # query firmware and serial number
dotnet run --project src\ShieldController.Cli -- --pair  # pair over Bluetooth
```

The tray app logs to `%LOCALAPPDATA%\ShieldController\log.txt` and keeps its settings in `settings.json` next to it.
`ShieldController.exe --exit` asks a running instance to quit cleanly (the uninstaller uses it so controllers get unhidden).

## Installer

Requires [Inno Setup 6](https://jrsoftware.org/isinfo.php) (`winget install JRSoftware.InnoSetup`).

```powershell
.\installer\build.ps1
```

This publishes the tray app self-contained for win-x64 into `artifacts\publish`, downloads the ViGEmBus and
HidHide installers into `installer\redist` (checked against pinned SHA-256 hashes), and compiles
`installer\ShieldlessController.iss` into `artifacts\ShieldlessControllerSetup-<version>.exe`.
The version comes from `<Version>` in `ShieldController.App.csproj`.

The installer only runs the driver installers if their services aren't present, using Advanced Installer's
silent switches (`/exenoui /qn /norestart`); exit code 3010 makes setup ask for a restart at the end.

If the controller is also paired with a SHIELD TV and connects to it over Bluetooth, its input goes there instead of to the PC.
