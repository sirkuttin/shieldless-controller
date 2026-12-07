using System.Buffers.Binary;

namespace ShieldController.Core.Shield;

/// <summary>Decodes the controller's HID reports. Layout is documented in docs/protocol-notes.md.</summary>
public static class ShieldReports
{
    public const ushort VendorId = 0x0955;
    public const ushort ProductId = 0x7214;

    public const byte GamepadReportId = 0x01;
    public const byte CommandReplyReportId = 0x03;
    public const byte CommandReportId = 0x04;
    public const byte DebugTextReportId = 0x0A;
    public const byte MicAudioReportId = 0xFD;

    // Report 1 is shorter than the 233-byte maximum; offsets past the end read as zero.
    private const int GamepadReportMinLength = 19;

    public static bool TryParseGamepad(ReadOnlySpan<byte> report, out ShieldState state)
    {
        state = default;
        if (report.Length < GamepadReportMinLength || report[0] != GamepadReportId)
            return false;

        byte main = report[3];
        byte extra = report[4];
        byte system = report[17];
        byte volume = report[18];

        var buttons = ShieldButtons.None;
        if ((main & 0x01) != 0) buttons |= ShieldButtons.A;
        if ((main & 0x02) != 0) buttons |= ShieldButtons.B;
        if ((main & 0x04) != 0) buttons |= ShieldButtons.X;
        if ((main & 0x08) != 0) buttons |= ShieldButtons.Y;
        if ((main & 0x10) != 0) buttons |= ShieldButtons.LeftBumper;
        if ((main & 0x20) != 0) buttons |= ShieldButtons.RightBumper;
        if ((main & 0x40) != 0) buttons |= ShieldButtons.LeftStick;
        if ((main & 0x80) != 0) buttons |= ShieldButtons.RightStick;
        if ((extra & 0x01) != 0) buttons |= ShieldButtons.Start;
        if ((system & 0x01) != 0) buttons |= ShieldButtons.Home;
        if ((system & 0x02) != 0) buttons |= ShieldButtons.Back;
        if ((system & 0x04) != 0) buttons |= ShieldButtons.Nvidia;
        if ((volume & 0x01) != 0) buttons |= ShieldButtons.VolumeUp;
        if ((volume & 0x02) != 0) buttons |= ShieldButtons.VolumeDown;

        byte hat = report[2];
        var dpad = hat <= 7 ? (DPad)hat : DPad.Centered;

        state = new ShieldState(
            buttons,
            dpad,
            LeftStickX: ReadU16(report, 9),
            LeftStickY: ReadU16(report, 11),
            RightStickX: ReadU16(report, 13),
            RightStickY: ReadU16(report, 15),
            LeftTrigger: ReadU16(report, 5),
            RightTrigger: ReadU16(report, 7));
        return true;
    }

    private static ushort ReadU16(ReadOnlySpan<byte> report, int offset) =>
        BinaryPrimitives.ReadUInt16LittleEndian(report.Slice(offset, 2));
}
