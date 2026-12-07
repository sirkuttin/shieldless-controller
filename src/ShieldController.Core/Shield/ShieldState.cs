namespace ShieldController.Core.Shield;

[Flags]
public enum ShieldButtons : uint
{
    None = 0,
    A = 1 << 0,
    B = 1 << 1,
    X = 1 << 2,
    Y = 1 << 3,
    LeftBumper = 1 << 4,
    RightBumper = 1 << 5,
    LeftStick = 1 << 6,
    RightStick = 1 << 7,
    Start = 1 << 8,
    Home = 1 << 9,
    Back = 1 << 10,
    Nvidia = 1 << 11,
    VolumeUp = 1 << 12,
    VolumeDown = 1 << 13,
}

public enum DPad : byte
{
    Up = 0,
    UpRight = 1,
    Right = 2,
    DownRight = 3,
    Down = 4,
    DownLeft = 5,
    Left = 6,
    UpLeft = 7,
    Centered = 0x80,
}

/// <summary>
/// One gamepad input report, in the controller's raw units.
/// Sticks: 0..65535 with 32768 centred; X grows to the right, Y grows downward.
/// Triggers: 0 (released) to 65535 (fully pressed).
/// </summary>
public readonly record struct ShieldState(
    ShieldButtons Buttons,
    DPad DPad,
    ushort LeftStickX,
    ushort LeftStickY,
    ushort RightStickX,
    ushort RightStickY,
    ushort LeftTrigger,
    ushort RightTrigger)
{
    public bool IsPressed(ShieldButtons button) => (Buttons & button) == button;
}
