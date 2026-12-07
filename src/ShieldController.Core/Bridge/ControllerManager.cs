using Nefarius.ViGEm.Client;
using ShieldController.Core.Hid;
using ShieldController.Core.Shield;

namespace ShieldController.Core.Bridge;

/// <summary>
/// Watches for SHIELD controllers on USB and Bluetooth and gives each one its own virtual Xbox 360 controller.
/// Events are raised on background threads.
/// </summary>
public sealed class ControllerManager : IDisposable
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);

    private readonly Dictionary<string, (ControllerSession Session, Task Task)> _sessions = new(StringComparer.OrdinalIgnoreCase);
    private readonly CancellationTokenSource _cts = new();
    private readonly HidHideGuard _hidHide;
    private ViGEmClient? _client;
    private Task? _watcher;

    public ControllerManager()
    {
        _hidHide = new HidHideGuard(WriteLog);
    }

    public event Action<ControllerInfo>? ControllerConnected;
    public event Action<ControllerInfo>? ControllerDisconnected;
    public event Action<ControllerInfo>? ControllerUpdated;
    public event Action<string>? Log;

    public bool IsHidHideAvailable => _hidHide.IsAvailable;

    /// <summary>What the NVIDIA button does; can be changed while running.</summary>
    public NvidiaButtonAction NvidiaButtonAction { get; set; } = NvidiaButtonAction.GameBar;

    public IReadOnlyList<ControllerInfo> Controllers
    {
        get
        {
            lock (_sessions)
                return [.. _sessions.Values.Select(s => s.Session.Info)];
        }
    }

    /// <summary>Starts watching. Throws if the ViGEmBus driver isn't installed.</summary>
    public void Start()
    {
        if (_watcher is not null)
            throw new InvalidOperationException("Already started.");
        _client = new ViGEmClient();
        _hidHide.Initialize();
        _watcher = Task.Run(() => WatchAsync(_cts.Token));
    }

    public void Dispose()
    {
        _cts.Cancel();
        Task[] tasks;
        lock (_sessions)
            tasks = [.. _sessions.Values.Select(s => s.Task)];
        if (_watcher is not null)
            tasks = [.. tasks, _watcher];
        Task.WaitAll(tasks, TimeSpan.FromSeconds(3));
        _hidHide.Restore();
        _client?.Dispose();
        _cts.Dispose();
    }

    private async Task WatchAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            foreach (string path in HidDevice.FindPaths(ShieldReports.VendorId, ShieldReports.ProductId))
            {
                lock (_sessions)
                    if (_sessions.ContainsKey(path))
                        continue;
                StartSession(path, cancellationToken);
            }
            try
            {
                await Task.Delay(PollInterval, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private void StartSession(string path, CancellationToken cancellationToken)
    {
        var info = new ControllerInfo(path, HidDevice.GetInstanceId(path));
        _hidHide.Hide(info.InstanceId);
        var session = new ControllerSession(info, _client!, () => NvidiaButtonAction, WriteLog);
        lock (_sessions)
            _sessions[path] = (session, Task.Run(() => RunSessionAsync(session, cancellationToken)));
    }

    private async Task RunSessionAsync(ControllerSession session, CancellationToken cancellationToken)
    {
        var info = session.Info;
        bool ready = false;
        try
        {
            await session.RunAsync(() =>
            {
                ready = true;
                info.IsConnected = true;
                WriteLog($"{info.DisplayName} connected{(info.SerialNumber is null ? "" : $", serial {info.SerialNumber}")}, battery {info.BatteryPercent?.ToString() ?? "?"}%");
                ControllerConnected?.Invoke(info);
            }, () =>
            {
                WriteLog($"{info.DisplayName}: battery {info.BatteryPercent}%");
                ControllerUpdated?.Invoke(info);
            }, cancellationToken);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            WriteLog($"{info.DisplayName}: {ex.Message}");
        }
        finally
        {
            // If the device is present but couldn't be opened, keep its slot a while so the watcher doesn't retry in a tight loop.
            if (!ready)
                await Task.Delay(PollInterval * 5, cancellationToken).ContinueWith(_ => { }, TaskScheduler.Default);
            info.IsConnected = false;
            lock (_sessions)
                _sessions.Remove(info.Path);
            if (ready)
            {
                WriteLog($"{info.DisplayName} disconnected");
                ControllerDisconnected?.Invoke(info);
            }
        }
    }

    private void WriteLog(string message) => Log?.Invoke(message);
}
