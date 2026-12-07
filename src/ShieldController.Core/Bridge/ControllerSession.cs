using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Targets;
using ShieldController.Core.Hid;
using ShieldController.Core.Shield;

namespace ShieldController.Core.Bridge;

/// <summary>Bridges one physical SHIELD controller to one virtual Xbox 360 controller until it disconnects.</summary>
internal sealed class ControllerSession(ControllerInfo info, ViGEmClient client, Action<string> log)
{
    private static readonly TimeSpan BatteryPollInterval = TimeSpan.FromMinutes(1);

    public ControllerInfo Info { get; } = info;

    /// <summary>Runs until the controller disconnects (throws <see cref="IOException"/>) or cancellation.</summary>
    /// <param name="onReady">Called once the virtual controller is up and the serial number has been queried.</param>
    /// <param name="onUpdated">Called when <see cref="ControllerInfo"/> details change later (battery level).</param>
    public async Task RunAsync(Action onReady, Action onUpdated, CancellationToken cancellationToken)
    {
        using var device = HidDevice.Open(Info.Path);
        var commands = new ShieldCommandChannel(device);
        IXbox360Controller xbox = client.CreateXbox360Controller();
        xbox.AutoSubmitReport = false;
        (byte Large, byte Small) lastRumble = (0, 0);
        xbox.FeedbackReceived += (_, e) =>
        {
            if ((e.LargeMotor, e.SmallMotor) == lastRumble)
                return;
            lastRumble = (e.LargeMotor, e.SmallMotor);
            log($"{Info.DisplayName}: rumble request large={e.LargeMotor} small={e.SmallMotor} (not supported yet)");
        };
        xbox.Connect();
        try
        {
            var readLoop = ReadLoopAsync(device, commands, xbox, cancellationToken);
            Info.PlayerNumber = await GetPlayerNumberAsync(xbox, cancellationToken);
            try
            {
                Info.SerialNumber = await commands.GetSerialNumberAsync(cancellationToken);
            }
            catch (TimeoutException)
            {
                log($"{Info.DisplayName}: no reply to serial number request");
            }
            Info.BatteryPercent = await TryGetBatteryAsync(commands, cancellationToken);
            onReady();

            using var stopPolling = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var batteryLoop = PollBatteryAsync(commands, onUpdated, stopPolling.Token);
            try
            {
                await readLoop;
            }
            finally
            {
                stopPolling.Cancel();
                await batteryLoop;
            }
        }
        finally
        {
            xbox.Disconnect();
        }
    }

    private async Task PollBatteryAsync(ShieldCommandChannel commands, Action onUpdated, CancellationToken cancellationToken)
    {
        try
        {
            while (true)
            {
                await Task.Delay(BatteryPollInterval, cancellationToken);
                int? percent = await TryGetBatteryAsync(commands, cancellationToken);
                if (percent is not null && percent != Info.BatteryPercent)
                {
                    Info.BatteryPercent = percent;
                    onUpdated();
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private static async Task<int?> TryGetBatteryAsync(ShieldCommandChannel commands, CancellationToken cancellationToken)
    {
        try
        {
            return await commands.GetBatteryPercentAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is TimeoutException or IOException)
        {
            return null;
        }
    }

    // Windows assigns the XInput slot shortly after the virtual controller connects.
    private static async Task<int?> GetPlayerNumberAsync(IXbox360Controller xbox, CancellationToken cancellationToken)
    {
        for (int attempt = 0; attempt < 10; attempt++)
        {
            try
            {
                return xbox.UserIndex + 1;
            }
            catch (Exception)
            {
                await Task.Delay(100, cancellationToken);
            }
        }
        return null;
    }

    private static async Task ReadLoopAsync(HidDevice device, ShieldCommandChannel commands, IXbox360Controller xbox, CancellationToken cancellationToken)
    {
        ShieldState last = default;
        while (true)
        {
            var report = await device.ReadReportAsync(cancellationToken).ConfigureAwait(false);
            switch (report[0])
            {
                case ShieldReports.CommandReplyReportId:
                    commands.HandleReply(report);
                    break;
                case ShieldReports.GamepadReportId when ShieldReports.TryParseGamepad(report, out var state) && state != last:
                    XboxMapper.Apply(state, xbox);
                    xbox.SubmitReport();
                    if (state.IsPressed(ShieldButtons.VolumeUp) && !last.IsPressed(ShieldButtons.VolumeUp))
                        MediaKeys.VolumeUp();
                    if (state.IsPressed(ShieldButtons.VolumeDown) && !last.IsPressed(ShieldButtons.VolumeDown))
                        MediaKeys.VolumeDown();
                    last = state;
                    break;
            }
        }
    }
}
