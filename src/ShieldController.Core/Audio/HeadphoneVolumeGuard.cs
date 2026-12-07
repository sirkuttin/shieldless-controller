using NAudio.CoreAudioApi;

namespace ShieldController.Core.Audio;

/// <summary>
/// Sets the controller's headphone output to a starting volume whenever it becomes active
/// (headphones plugged in, or the controller reconnecting with headphones in), so it never starts out loud.
/// </summary>
public sealed class HeadphoneVolumeGuard : IDisposable
{
    private const string ControllerAudioName = "NVIDIA Controller";

    private readonly MMDeviceEnumerator _enumerator = new();
    private readonly MMDeviceNotificationClient _notifications;
    private readonly Action<string> _log;

    public HeadphoneVolumeGuard(Action<string> log)
    {
        _log = log;
        // Raised on the Windows audio thread, which must not be blocked; OnBecameActive hands off to the thread pool.
        _notifications = _enumerator.CreateNotificationClient(useSynchronizationContext: false);
        _notifications.DeviceStateChanged += (_, e) =>
        {
            if (e.NewState == DeviceState.Active)
                OnBecameActive(e.DeviceId);
        };
        _notifications.DeviceAdded += (_, e) => OnBecameActive(e.DeviceId);
    }

    /// <summary>Starting volume in percent (0-100), or null to leave the volume alone.</summary>
    public int? StartVolumePercent { get; set; } = 10;

    public void Dispose()
    {
        _notifications.Dispose();
        _enumerator.Dispose();
    }

    // Windows restores the endpoint's last volume shortly after it activates, so apply ours after a short delay.
    private void OnBecameActive(string deviceId)
    {
        if (StartVolumePercent is not { } percent)
            return;
        _ = Task.Run(async () =>
        {
            await Task.Delay(TimeSpan.FromSeconds(1));
            try
            {
                using var enumerator = new MMDeviceEnumerator();
                using var device = enumerator.GetDevice(deviceId);
                if (device.DataFlow != DataFlow.Render || device.State != DeviceState.Active ||
                    !device.DeviceFriendlyName.Contains(ControllerAudioName, StringComparison.OrdinalIgnoreCase))
                    return;
                device.AudioEndpointVolume.MasterVolumeLevelScalar = Math.Clamp(percent, 0, 100) / 100f;
                _log($"Set {device.FriendlyName} to {percent}% volume");
            }
            catch (Exception ex)
            {
                _log($"Could not set headphone volume: {ex.Message}");
            }
        });
    }
}
