using System.Runtime.InteropServices;

namespace ShieldController.Core.Bridge;

/// <summary>Sends Windows media keys (volume up/down) through SendInput.</summary>
internal static class MediaKeys
{
    private const ushort VK_VOLUME_DOWN = 0xAE;
    private const ushort VK_VOLUME_UP = 0xAF;
    private const uint INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_KEYUP = 0x0002;

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public nint dwExtraInfo;
    }

    // INPUT is a union of MOUSEINPUT, KEYBDINPUT and HARDWAREINPUT; MOUSEINPUT is the largest, so pad to its size.
    [StructLayout(LayoutKind.Explicit)]
    private struct INPUT
    {
        [FieldOffset(0)] public uint type;
        [FieldOffset(8)] public KEYBDINPUT ki;
        [FieldOffset(8)] private unsafe fixed byte _mouseInputSize[32];
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, INPUT[] inputs, int size);

    public static void VolumeUp() => Tap(VK_VOLUME_UP);

    public static void VolumeDown() => Tap(VK_VOLUME_DOWN);

    private static void Tap(ushort key)
    {
        var inputs = new[]
        {
            new INPUT { type = INPUT_KEYBOARD, ki = new KEYBDINPUT { wVk = key } },
            new INPUT { type = INPUT_KEYBOARD, ki = new KEYBDINPUT { wVk = key, dwFlags = KEYEVENTF_KEYUP } },
        };
        SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
    }
}
