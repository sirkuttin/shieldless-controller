# Shieldless Controller

Full Windows support for the 2017 NVIDIA SHIELD controller, over USB and Bluetooth.

Windows sees the controller as a generic DirectInput gamepad that most games ignore or mis-map.
This tray app turns it into a virtual Xbox 360 controller and hides the raw device from games.

## Features

- Xbox 360 emulation: all buttons, sticks, triggers and D-pad; Home acts as the Guide button
- USB and Bluetooth, several controllers at once (one Xbox controller each)
- Rumble (game vibration is forwarded to both motors)
- Battery level in the tray, with a low-battery warning
- Volume control on the controller adjusts the Windows volume
- Headphone jack works over Bluetooth (Windows handles it as normal Bluetooth headphones),
  with a configurable starting volume so it never starts out loud
- Configurable NVIDIA button: Xbox Game Bar, Xbox Guide, voice typing, or nothing
- Bluetooth pairing from the tray menu
- Start with Windows

Not yet: microphone.

## Install

Run `ShieldlessControllerSetup-<version>.exe`. It installs the app, plus
[ViGEmBus](https://github.com/nefarius/ViGEmBus) (virtual Xbox controller driver) and
[HidHide](https://github.com/nefarius/HidHide) (hides the raw controller from games) if they're missing.
Requires Windows 10 2004 or later, x64.

To pair over Bluetooth: tray icon → *Pair a controller over Bluetooth...*, unplug the controller from USB,
and hold its NVIDIA button until the light blinks. If a SHIELD TV is nearby and knows the controller,
turn the SHIELD off or remove the controller there first, or it will grab the controller.

See [docs/dev-setup.md](docs/dev-setup.md) for building and [docs/protocol-notes.md](docs/protocol-notes.md) for the controller's protocol.
