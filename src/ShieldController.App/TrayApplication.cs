using System.Diagnostics;
using ShieldController.Core.Audio;
using ShieldController.Core.Bluetooth;
using ShieldController.Core.Bridge;

namespace ShieldController.App;

/// <summary>The tray icon and its menu. All UI work happens on the UI thread; manager events are marshalled to it.</summary>
internal sealed class TrayApplication : ApplicationContext
{
    private const string AppName = "Shieldless Controller";
    private const int LowBatteryPercent = 20;

    private static readonly (NvidiaButtonAction Action, string Label)[] NvidiaButtonChoices =
    [
        (NvidiaButtonAction.Nothing, "Do nothing"),
        (NvidiaButtonAction.GameBar, "Open Xbox Game Bar"),
        (NvidiaButtonAction.XboxGuide, "Xbox Guide button"),
        (NvidiaButtonAction.VoiceTyping, "Voice typing"),
    ];

    private static readonly (int? Percent, string Label)[] HeadphoneVolumeChoices =
    [
        (null, "Don't change"),
        (5, "5%"),
        (10, "10%"),
        (20, "20%"),
        (30, "30%"),
        (50, "50%"),
    ];

    private readonly SynchronizationContext _ui;
    private readonly AppSettings _settings = AppSettings.Load();
    private readonly FileLog _log = new();
    private readonly ControllerManager _manager = new();
    private readonly NotifyIcon _tray;
    private readonly ToolStripMenuItem _status = new() { Enabled = false };
    private readonly ToolStripSeparator _controllersEnd = new();
    private readonly ToolStripMenuItem _pair;
    private readonly ToolStripMenuItem _startWithWindows;
    private readonly Icon _idleIcon = TrayIcons.Create(connected: false);
    private readonly Icon _connectedIcon = TrayIcons.Create(connected: true);
    private readonly Dictionary<string, int> _lastBattery = new(StringComparer.OrdinalIgnoreCase);
    private readonly HeadphoneVolumeGuard _headphoneVolume;
    private readonly EventWaitHandle _exitRequested = new(false, EventResetMode.AutoReset, Program.ExitEventName);
    private readonly RegisteredWaitHandle _exitWait;
    private CancellationTokenSource? _pairing;

    public TrayApplication()
    {
        _ui = SynchronizationContext.Current ?? throw new InvalidOperationException("Must be created on the UI thread.");

        _pair = new ToolStripMenuItem("Pair a controller over Bluetooth...", null, (_, _) => TogglePairing());
        _startWithWindows = new ToolStripMenuItem("Start with Windows", null, (_, _) => ToggleStartWithWindows())
        {
            Checked = StartupRegistration.IsEnabled,
        };

        _manager.NvidiaButtonAction = _settings.NvidiaButton;
        var nvidiaButton = RadioMenu("NVIDIA button", NvidiaButtonChoices, _settings.NvidiaButton, action =>
        {
            _manager.NvidiaButtonAction = action;
            _settings.NvidiaButton = action;
        });

        _headphoneVolume = new HeadphoneVolumeGuard(_log.Write) { StartVolumePercent = _settings.HeadphoneStartVolume };
        var headphoneVolume = RadioMenu("Headphone starting volume", HeadphoneVolumeChoices, _settings.HeadphoneStartVolume, percent =>
        {
            _headphoneVolume.StartVolumePercent = percent;
            _settings.HeadphoneStartVolume = percent;
        });

        var menu = new ContextMenuStrip();
        menu.Items.AddRange(
        [
            _status,
            new ToolStripSeparator(),
            _controllersEnd,
            nvidiaButton,
            headphoneVolume,
            _pair,
            _startWithWindows,
            new ToolStripMenuItem("Open log", null, (_, _) => OpenLog()),
            new ToolStripSeparator(),
            new ToolStripMenuItem("Exit", null, (_, _) => ExitThread()),
        ]);

        _tray = new NotifyIcon
        {
            Icon = _idleIcon,
            Text = AppName,
            ContextMenuStrip = menu,
            Visible = true,
        };

        _manager.Log += message => _log.Write(message);
        _manager.ControllerConnected += info => _ui.Post(_ => OnConnected(info), null);
        _manager.ControllerDisconnected += info => _ui.Post(_ => OnDisconnected(info), null);
        _manager.ControllerUpdated += info => _ui.Post(_ => OnUpdated(info), null);

        _exitWait = ThreadPool.RegisterWaitForSingleObject(_exitRequested, (_, _) => _ui.Post(_ => ExitThread(), null), null, Timeout.Infinite, executeOnlyOnce: true);

        _log.Write("Starting");
        try
        {
            _manager.Start();
        }
        catch (Exception ex)
        {
            _log.Write($"ViGEmBus unavailable: {ex.Message}");
            MessageBox.Show(
                "The ViGEmBus driver isn't installed, so the controller can't be shown to games as an Xbox controller.\n\n" +
                "Install ViGEmBus from https://github.com/nefarius/ViGEmBus/releases and start this app again.",
                AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        if (!_manager.IsHidHideAvailable)
            Notify("HidHide isn't installed, so games will see both the Xbox controller and the raw SHIELD controller.", ToolTipIcon.Warning);
        RefreshStatus();
    }

    protected override void ExitThreadCore()
    {
        _pairing?.Cancel();
        _tray.Visible = false;
        _log.Write("Exiting");
        base.ExitThreadCore();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _exitWait.Unregister(null);
            _exitRequested.Dispose();
            _manager.Dispose();
            _headphoneVolume.Dispose();
            _tray.Dispose();
            _idleIcon.Dispose();
            _connectedIcon.Dispose();
        }
        base.Dispose(disposing);
    }

    private void OnConnected(ControllerInfo info)
    {
        RefreshStatus();
        string battery = info.BatteryPercent is { } p ? $" Battery {p}%." : "";
        Notify($"{info.DisplayName} connected.{battery}", ToolTipIcon.Info);
        CheckLowBattery(info, previous: null);
    }

    private void OnDisconnected(ControllerInfo info)
    {
        _lastBattery.Remove(info.Path);
        RefreshStatus();
        Notify($"{info.DisplayName} disconnected.", ToolTipIcon.Info);
    }

    private void OnUpdated(ControllerInfo info)
    {
        RefreshStatus();
        CheckLowBattery(info, _lastBattery.GetValueOrDefault(info.Path));
    }

    // Warns once when the level drops to or below the threshold, not on every reading below it.
    private void CheckLowBattery(ControllerInfo info, int? previous)
    {
        if (info.BatteryPercent is not { } percent)
            return;
        _lastBattery[info.Path] = percent;
        if (percent <= LowBatteryPercent && (previous is null || previous > LowBatteryPercent))
            Notify($"{info.DisplayName} battery is low ({percent}%).", ToolTipIcon.Warning);
    }

    private void RefreshStatus()
    {
        var controllers = _manager.Controllers.Where(c => c.IsConnected).ToList();
        var items = _tray.ContextMenuStrip!.Items;

        // Rebuild the controller lines between the first separator and _controllersEnd.
        int start = items.IndexOf(_status) + 2;
        while (items[start] != _controllersEnd)
            items.RemoveAt(start);
        foreach (var c in controllers)
        {
            string battery = c.BatteryPercent is { } p ? $"  ·  battery {p}%" : "";
            string serial = c.SerialNumber is null ? "" : $"  ·  serial {c.SerialNumber}";
            items.Insert(start++, new ToolStripMenuItem($"{c.DisplayName}{battery}{serial}") { Enabled = false });
        }

        _status.Text = controllers.Count switch
        {
            0 => "No controller connected",
            1 => "1 controller connected",
            int n => $"{n} controllers connected",
        };
        _tray.Icon = controllers.Count > 0 ? _connectedIcon : _idleIcon;
        _tray.Text = $"{AppName} - {_status.Text}";
    }

    private async void TogglePairing()
    {
        if (_pairing is not null)
        {
            _pairing.Cancel();
            return;
        }

        _pairing = new CancellationTokenSource();
        _pair.Text = "Cancel pairing";
        Notify("Unplug the controller from USB, then hold its NVIDIA button until the light blinks.", ToolTipIcon.Info);
        try
        {
            bool paired = await Task.Run(() => BluetoothPairing.PairAsync(TimeSpan.FromMinutes(2), _log.Write, _pairing.Token));
            if (paired)
                Notify("Controller paired. It will connect in a few seconds.", ToolTipIcon.Info);
            else if (!_pairing.IsCancellationRequested)
                Notify("No controller found. Make sure it's in pairing mode and try again.", ToolTipIcon.Warning);
        }
        catch (Exception ex)
        {
            _log.Write($"Pairing failed: {ex}");
            Notify($"Pairing failed: {ex.Message}", ToolTipIcon.Error);
        }
        finally
        {
            _pairing.Dispose();
            _pairing = null;
            _pair.Text = "Pair a controller over Bluetooth...";
        }
    }

    /// <summary>A submenu of mutually exclusive choices; picking one applies it and saves the settings.</summary>
    private ToolStripMenuItem RadioMenu<T>(string title, (T Value, string Label)[] choices, T current, Action<T> apply)
    {
        var menu = new ToolStripMenuItem(title);
        foreach (var (value, label) in choices)
        {
            var item = new ToolStripMenuItem(label) { Checked = EqualityComparer<T>.Default.Equals(value, current) };
            item.Click += (_, _) =>
            {
                foreach (ToolStripMenuItem other in menu.DropDownItems)
                    other.Checked = other == item;
                apply(value);
                SaveSettings();
            };
            menu.DropDownItems.Add(item);
        }
        return menu;
    }

    private void SaveSettings()
    {
        try
        {
            _settings.Save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Write($"Could not save settings: {ex.Message}");
        }
    }

    private void ToggleStartWithWindows()
    {
        StartupRegistration.IsEnabled = !_startWithWindows.Checked;
        _startWithWindows.Checked = StartupRegistration.IsEnabled;
    }

    private void OpenLog()
    {
        if (!File.Exists(_log.FilePath))
            _log.Write("Log opened");
        Process.Start(new ProcessStartInfo(_log.FilePath) { UseShellExecute = true });
    }

    private void Notify(string text, ToolTipIcon icon) => _tray.ShowBalloonTip(3000, AppName, text, icon);
}
