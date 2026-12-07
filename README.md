# SHIELD Controller for Windows

Full Windows support for the 2017 NVIDIA SHIELD controller, over USB and Bluetooth.

Windows sees the controller as a generic DirectInput gamepad that most games ignore or mis-map.
This tray app turns it into a virtual Xbox 360 controller and hides the raw device from games.

## Features

- Xbox 360 emulation: all buttons, sticks, triggers and D-pad; Home acts as the Guide button
- USB and Bluetooth, several controllers at once (one Xbox controller each)
- Rumble (game vibration is forwarded to both motors)
- Battery level in the tray, with a low-battery warning
- Volume control on the controller adjusts the Windows volume
- Headphone jack works over Bluetooth (Windows handles it as normal Bluetooth headphones)
- Bluetooth pairing from the tray menu
- Start with Windows

Not yet: microphone.

## Requirements

- Windows 10/11 x64
- [ViGEmBus](https://github.com/nefarius/ViGEmBus/releases)
- [HidHide](https://github.com/nefarius/HidHide/releases) (recommended)

See [docs/dev-setup.md](docs/dev-setup.md) for building and [docs/protocol-notes.md](docs/protocol-notes.md) for the controller's protocol.
