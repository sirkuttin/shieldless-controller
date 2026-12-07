using System.Runtime.InteropServices;

namespace ShieldController.Core.Bridge;

/// <summary>Sends key presses and shortcuts (volume keys, Win+G, ...) through SendInput.</summary>
internal static class KeyboardInput
{
    public const ushort VK_LWIN = 0x5B;
    public const ushort VK_VOLUME_DOWN = 0xAE;
    public const ushort VK_VOLUME_UP = 0xAF;
    public const ushort VK_G = 0x47;
    public const ushort VK_H = 0x48;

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

    /// <summary>Presses the keys in order and releases them in reverse, e.g. <c>Chord(VK_LWIN, VK_G)</c> for Win+G.</summary>
    public static void Chord(params ushort[] keys)
    {
        var inputs = new INPUT[keys.Length * 2];
        for (int i = 0; i < keys.Length; i++)
        {
            inputs[i] = new INPUT { type = INPUT_KEYBOARD, ki = new KEYBDINPUT { wVk = keys[i] } };
            inputs[^(i + 1)] = new INPUT { type = INPUT_KEYBOARD, ki = new KEYBDINPUT { wVk = keys[i], dwFlags = KEYEVENTF_KEYUP } };
        }
        SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
    }
}
