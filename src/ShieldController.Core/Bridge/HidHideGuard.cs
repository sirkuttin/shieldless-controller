using Nefarius.Drivers.HidHide;

namespace ShieldController.Core.Bridge;

/// <summary>
/// Hides the raw SHIELD controllers from other applications through HidHide while we're running,
/// so games only see the virtual Xbox controller. Everything degrades to "no hiding" if HidHide isn't installed.
/// </summary>
internal sealed class HidHideGuard(Action<string> log)
{
    private readonly HashSet<string> _hiddenByUs = new(StringComparer.OrdinalIgnoreCase);
    private HidHideControlService? _service;

    public bool IsAvailable => _service is not null;

    /// <summary>Allows this executable to see hidden devices and turns hiding on.</summary>
    public void Initialize()
    {
        try
        {
            var service = new HidHideControlService();
            if (!service.IsInstalled)
            {
                log("HidHide is not installed; games will also see the raw SHIELD controller.");
                return;
            }
            string? exe = Environment.ProcessPath;
            if (exe is not null && !service.ApplicationPaths.Contains(exe, StringComparer.OrdinalIgnoreCase))
                service.AddApplicationPath(exe, true);
            if (!service.IsActive)
                service.IsActive = true;
            _service = service;
        }
        catch (Exception ex)
        {
            log($"HidHide unavailable: {ex.Message}");
        }
    }

    public void Hide(string? instanceId)
    {
        if (_service is null || string.IsNullOrEmpty(instanceId))
            return;
        try
        {
            // Reuse an existing entry's exact spelling so Restore() removes the right string.
            string? existing = _service.BlockedInstanceIds.FirstOrDefault(id => string.Equals(id, instanceId, StringComparison.OrdinalIgnoreCase));
            if (existing is null)
            {
                _service.AddBlockedInstanceId(instanceId);
                existing = instanceId;
            }
            lock (_hiddenByUs)
                _hiddenByUs.Add(existing);
        }
        catch (Exception ex)
        {
            log($"Could not hide {instanceId}: {ex.Message}");
        }
    }

    /// <summary>Unhides the controllers we hid, so they work as plain HID devices while we're not running.</summary>
    public void Restore()
    {
        if (_service is null)
            return;
        string[] ids;
        lock (_hiddenByUs)
        {
            ids = [.. _hiddenByUs];
            _hiddenByUs.Clear();
        }
        foreach (string id in ids)
        {
            try
            {
                _service.RemoveBlockedInstanceId(id);
            }
            catch (Exception ex)
            {
                log($"Could not unhide {id}: {ex.Message}");
            }
        }
    }
}
