# SHIELD Controller (2017) protocol notes

Working notes from live captures. "Confirmed" means seen in our own captures; anything else is a guess and says so.

## Device

- USB: VID `0x0955`, PID `0x7214`, product string "NVIDIA Controller v01.04". One HID interface, no audio interface.
- Bluetooth: **classic BR/EDR HID** (not BLE).
- Headphone jack: **standard A2DP sink**, SBC codec, 44.1 kHz stereo (confirmed: SHIELD TV's stock A2DP service streams to it). Only selectable codec is SBC. Windows' built-in A2DP support should handle it with no extra driver.
- Same HID reports over USB and Bluetooth (confirmed for reports 1, 3, 4, 0x0A, 0xFD).

## Report 1: gamepad input (confirmed, USB)

| Offset | Size | Meaning |
|---|---|---|
| 0 | 1 | Report ID `0x01` |
| 1 | 1 | Sequence counter |
| 2 | 1 | Hat: 0 = up, 2 = right, 4 = down, 6 = left (odd = diagonals), `0x80` = centred |
| 3 | 1 | Buttons, bit 0..7: A, B, X, Y, LB, RB, L3, R3 (HID buttons 1, 2, 4, 5, 7, 8, 14, 15) |
| 4 | 1 | bit 0: Start (HID button 12). Other bits: HID buttons 0x1C-0x1E declared, never seen. |
| 5-6 | u16 LE | Left trigger |
| 7-8 | u16 LE | Right trigger |
| 9-10 | u16 LE | Left stick X (`0x8000` = centre) |
| 11-12 | u16 LE | Left stick Y |
| 13-14 | u16 LE | Right stick X |
| 15-16 | u16 LE | Right stick Y |
| 17 | 1 | bit 0: AC Home (Home button), bit 1: AC Back (Back button), bit 2: AC Search (NVIDIA button) |
| 18 | 1 | bit 0: Volume Up, bit 1: Volume Down (sent as short ~10 ms taps) |
| 19-20 | u16 LE | Left trigger again (Brake usage) |
| 21-22 | u16 LE | Right trigger again (Accelerator usage) |

Play/Pause (`0x0C:0xCD`) is declared but never seen. There is no separate mic button.

## Reports 4 (out) / 3 (in): host command channel (confirmed, Bluetooth capture from SHIELD TV)

Command: `04 <cmd> <seq> <args...>` padded to 32 bytes. Reply: `03 <cmd> <seq> <data...>`.
Unsolicited notifications from the controller use seq `0xFE` (e.g. `03 35 FE ...`, `03 3A FE ...`).

| Cmd | Seen args | Reply / meaning (guesses marked ?) |
|---|---|---|
| `0x65` | `01 01 12 00 01 01 00 00 0a 00 01 01 00 00 0a 00 01 01 1a` | Sent twice on connect. Configuration? |
| `0x01` | - | `24 01 12 00 05 01 2c 44 f3 fa d5 0a 3f 57`. Firmware version / build info? |
| `0x07` | - | Battery: u16 LE average voltage (mV), reserved byte, u16 thermistor, u16 minimum voltage, u16 voltage at boot, u16 another voltage, **u8 capacity %**. Example `3c 0b 05 b0 03 43 0a 82 0a 13 0c 58` = 2876 mV, capacity 88 %. The first byte is the voltage's low byte and jumps around; don't use it as a percentage. Values refresh about every second. |
| `0x0E` | `01` / `00` | Toggled on/off while the Assistant mic is open. Mic stream control? |
| `0x10` | - | `00 02` + ASCII serial number `0324117016306` |
| `0x2E` | index | Reads statistic `index`. Reply: index, u32 value, next index. Used to walk a table. |
| `0x35` | - | Event log entries (32-bit timestamps + codes) |
| `0x42` | - | `00 04 4b 8a 7b d4`, looks like a Bluetooth address |
| `0x62` | `01 a0 05` (set) / `00` (get) | Gets or sets a 16-bit value, here `0x05A0` = 1440. Idle power-off timeout? |
| `0x3A 0x3B 0x46 0x48 0x49 0x52 0x54 0x63 0x98 0x9A 0x9B 0x12` | various | Unknown, queried at connect |

`0x39` haptics (confirmed on the controller, USB-independent, works over Windows Bluetooth):
`04 39 00 01 <left> <right>`, 0 = off, 0xFF = full. Left is the heavier motor, right the lighter one, matching
an Xbox controller's large/small motors. No reply is needed.

Command numbering matches the Linux driver `hid-nvidia-shield.c`: FW_VERSION 0x01, LED 0x06, BATTERY 0x07,
BOARD_INFO 0x10, USB_INIT 0x35, HAPTICS 0x39, BLUETOOTH_INIT 0x3A, CHARGER 0x46.

## Report 0x0A: debug text (confirmed)

ASCII log lines from the controller firmware, e.g. `0x0FD1B3A8 PsRet...`.

## Report 0xFD: microphone audio (confirmed)

Streams while the Assistant mic is open. Each frame starts with `AD 00 00`, which is the mSBC header (16 kHz wideband speech SBC).

## References

- Linux kernel `drivers/hid/hid-nvidia-shield.c` (controller codename "Thunderstrike") documents the host command channel.
  It is GPL: use it to learn the protocol, don't copy code.
