using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.Xbox360;
using ShieldController.Core.Shield;

namespace ShieldController.Core.Bridge;

/// <summary>Copies a SHIELD controller state onto a virtual Xbox 360 controller.</summary>
public static class XboxMapper
{
    private static readonly (ShieldButtons Shield, Xbox360Button Xbox)[] ButtonMap =
    [
        (ShieldButtons.A, Xbox360Button.A),
        (ShieldButtons.B, Xbox360Button.B),
        (ShieldButtons.X, Xbox360Button.X),
        (ShieldButtons.Y, Xbox360Button.Y),
        (ShieldButtons.LeftBumper, Xbox360Button.LeftShoulder),
        (ShieldButtons.RightBumper, Xbox360Button.RightShoulder),
        (ShieldButtons.LeftStick, Xbox360Button.LeftThumb),
        (ShieldButtons.RightStick, Xbox360Button.RightThumb),
        (ShieldButtons.Start, Xbox360Button.Start),
        (ShieldButtons.Back, Xbox360Button.Back),
        (ShieldButtons.Home, Xbox360Button.Guide),
    ];

    /// <param name="nvidiaIsGuide">Also press Guide while the NVIDIA button is held.</param>
    public static void Apply(ShieldState state, IXbox360Controller xbox, bool nvidiaIsGuide = false)
    {
        foreach (var (shield, x) in ButtonMap)
            xbox.SetButtonState(x, state.IsPressed(shield));
        if (nvidiaIsGuide && state.IsPressed(ShieldButtons.Nvidia))
            xbox.SetButtonState(Xbox360Button.Guide, true);

        var d = state.DPad;
        xbox.SetButtonState(Xbox360Button.Up, d is DPad.Up or DPad.UpLeft or DPad.UpRight);
        xbox.SetButtonState(Xbox360Button.Down, d is DPad.Down or DPad.DownLeft or DPad.DownRight);
        xbox.SetButtonState(Xbox360Button.Left, d is DPad.Left or DPad.UpLeft or DPad.DownLeft);
        xbox.SetButtonState(Xbox360Button.Right, d is DPad.Right or DPad.UpRight or DPad.DownRight);

        xbox.SetAxisValue(Xbox360Axis.LeftThumbX, StickX(state.LeftStickX));
        xbox.SetAxisValue(Xbox360Axis.LeftThumbY, StickY(state.LeftStickY));
        xbox.SetAxisValue(Xbox360Axis.RightThumbX, StickX(state.RightStickX));
        xbox.SetAxisValue(Xbox360Axis.RightThumbY, StickY(state.RightStickY));

        xbox.SetSliderValue(Xbox360Slider.LeftTrigger, (byte)(state.LeftTrigger >> 8));
        xbox.SetSliderValue(Xbox360Slider.RightTrigger, (byte)(state.RightTrigger >> 8));
    }

    // SHIELD: 0..65535, centre 32768. Xbox: -32768..32767, centre 0.
    private static short StickX(ushort raw) => (short)(raw - 32768);

    // SHIELD Y grows downward; Xbox Y grows upward.
    private static short StickY(ushort raw) => (short)Math.Clamp(32768 - raw, short.MinValue, short.MaxValue);
}
