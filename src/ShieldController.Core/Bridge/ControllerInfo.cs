namespace ShieldController.Core.Bridge;

public enum ControllerTransport
{
    Usb,
    Bluetooth,
}

/// <summary>A connected SHIELD controller as seen by <see cref="ControllerManager"/>.</summary>
public sealed class ControllerInfo(string path, string? instanceId)
{
    public string Path { get; } = path;

    /// <summary>Device instance ID used by HidHide; null if Windows didn't report one.</summary>
    public string? InstanceId { get; } = instanceId;

    // Bluetooth HID devices are enumerated under the HID service class UUID 0x1124.
    public ControllerTransport Transport { get; } =
        path.Contains("{00001124-", StringComparison.OrdinalIgnoreCase) ? ControllerTransport.Bluetooth : ControllerTransport.Usb;

    /// <summary>True once the virtual Xbox controller is up; false while opening and after disconnect.</summary>
    public bool IsConnected { get; internal set; }

    public string? SerialNumber { get; internal set; }

    /// <summary>Battery level in percent, refreshed every minute; null until the first reading.</summary>
    public int? BatteryPercent { get; internal set; }

    /// <summary>Xbox player slot (1-4) Windows assigned to the virtual controller, if known.</summary>
    public int? PlayerNumber { get; internal set; }

    public string DisplayName
    {
        get
        {
            string transport = Transport == ControllerTransport.Bluetooth ? "Bluetooth" : "USB";
            string player = PlayerNumber is { } p ? $"Player {p}" : "Controller";
            return $"{player} ({transport})";
        }
    }
}
