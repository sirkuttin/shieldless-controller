using System.Threading.Channels;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Targets;
using ShieldController.Core.Hid;
using ShieldController.Core.Shield;

namespace ShieldController.Core.Bridge;

/// <summary>Bridges one physical SHIELD controller to one virtual Xbox 360 controller until it disconnects.</summary>
internal sealed class ControllerSession(ControllerInfo info, ViGEmClient client, Func<NvidiaButtonAction> nvidiaButtonAction, Action<string> log)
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

        // Games can send rumble updates faster than Bluetooth delivers them; only the latest value matters.
        var rumble = Channel.CreateBounded<(byte Large, byte Small)>(
            new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });
        (byte Large, byte Small) lastRumble = (0, 0);
        xbox.FeedbackReceived += (_, e) =>
        {
            if ((e.LargeMotor, e.SmallMotor) == lastRumble)
                return;
            lastRumble = (e.LargeMotor, e.SmallMotor);
            rumble.Writer.TryWrite(lastRumble);
        };
        xbox.Connect();
        try
        {
            var readLoop = ReadLoopAsync(device, commands, xbox, cancellationToken);
            var rumbleLoop = ForwardRumbleAsync(rumble.Reader, commands, cancellationToken);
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
                rumble.Writer.TryComplete();
                await rumbleLoop;
            }
        }
        finally
        {
            xbox.Disconnect();
        }
    }

    private async Task ForwardRumbleAsync(ChannelReader<(byte Large, byte Small)> requests, ShieldCommandChannel commands, CancellationToken cancellationToken)
    {
        bool running = false;
        try
        {
            await foreach (var (large, small) in requests.ReadAllAsync(cancellationToken))
            {
                await commands.SetRumbleAsync(large, small, cancellationToken);
                running = large != 0 || small != 0;
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException)
        {
        }
        finally
        {
            // Never leave the motors running when the session ends (app exit or the game didn't stop them).
            if (running)
            {
                try
                {
                    await commands.SetRumbleAsync(0, 0, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(1));
                }
                catch (Exception)
                {
                    log($"{Info.DisplayName}: could not stop rumble");
                }
            }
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

    private async Task ReadLoopAsync(HidDevice device, ShieldCommandChannel commands, IXbox360Controller xbox, CancellationToken cancellationToken)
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
                    var nvidiaAction = nvidiaButtonAction();
                    XboxMapper.Apply(state, xbox, nvidiaIsGuide: nvidiaAction == NvidiaButtonAction.XboxGuide);
                    xbox.SubmitReport();
                    bool Pressed(ShieldButtons button) => state.IsPressed(button) && !last.IsPressed(button);
                    if (Pressed(ShieldButtons.VolumeUp))
                        KeyboardInput.Chord(KeyboardInput.VK_VOLUME_UP);
                    if (Pressed(ShieldButtons.VolumeDown))
                        KeyboardInput.Chord(KeyboardInput.VK_VOLUME_DOWN);
                    if (Pressed(ShieldButtons.Nvidia))
                        RunNvidiaAction(nvidiaAction);
                    last = state;
                    break;
            }
        }
    }

    private static void RunNvidiaAction(NvidiaButtonAction action)
    {
        switch (action)
        {
            case NvidiaButtonAction.GameBar:
                KeyboardInput.Chord(KeyboardInput.VK_LWIN, KeyboardInput.VK_G);
                break;
            case NvidiaButtonAction.VoiceTyping:
                KeyboardInput.Chord(KeyboardInput.VK_LWIN, KeyboardInput.VK_H);
                break;
            // XboxGuide is handled by XboxMapper; Nothing does nothing.
        }
    }
}
