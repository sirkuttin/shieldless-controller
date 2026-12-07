# Development setup

## Requirements

- .NET 10 SDK
- [ViGEmBus](https://github.com/nefarius/ViGEmBus): virtual Xbox 360 controller driver
- [HidHide](https://github.com/nefarius/HidHide) (`winget install Nefarius.HidHide`): hides the raw controller from games

## HidHide configuration (until the app manages it itself)

```powershell
$cli = 'C:\Program Files\Nefarius Software Solutions\HidHide\x64\HidHideCLI.exe'
& $cli --app-reg "<repo>\src\ShieldController.Cli\bin\Debug\net10.0-windows10.0.19041.0\ShieldController.Cli.exe" `
       --dev-hide "HID\VID_0955&PID_7214\<instance>" --cloak-on
```

- Find the instance path with `HidHideCLI.exe --dev-gaming`. It differs per USB port and for Bluetooth.
- A newly hidden device only disappears after it restarts: replug it, or run
  `pnputil /restart-device "USB\VID_0955&PID_7214\<instance>"` as administrator.
- The allow list is per executable path, so a Release build or another output folder must be registered separately.
- While cloaking is on and the app isn't running, games see no SHIELD controller at all. `--cloak-off` undoes it.

## Running the prototype

```powershell
dotnet run --project src\ShieldController.Cli            # Xbox 360 emulation
dotnet run --project src\ShieldController.Cli -- --probe # query firmware and serial number
```

If the controller is also paired with a SHIELD TV and connects to it over Bluetooth, its input goes there instead of over USB.
