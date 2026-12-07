namespace ShieldController.Core.Bridge;

/// <summary>What the controller's NVIDIA button does on Windows.</summary>
public enum NvidiaButtonAction
{
    Nothing,

    /// <summary>Opens the Xbox Game Bar (Win+G).</summary>
    GameBar,

    /// <summary>Acts as the Xbox Guide button, like Home.</summary>
    XboxGuide,

    /// <summary>Starts Windows voice typing (Win+H).</summary>
    VoiceTyping,
}
