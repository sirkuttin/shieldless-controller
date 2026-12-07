using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Targets;
using ShieldController.Cli;
using ShieldController.Core.Hid;
using ShieldController.Core.Shield;

// Prototype: exposes a USB-connected SHIELD controller to Windows as a virtual Xbox 360 controller.
using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

if (args.Contains("--probe"))
    return await ProbeAsync(cts.Token);
if (args.Contains("--pair"))
    return await BluetoothPairing.PairAsync(cts.Token);

ViGEmClient client;
try
{
    client = new ViGEmClient();
}
catch (Exception ex)
{
    Console.Error.WriteLine($"ViGEmBus driver not available: {ex.Message}");
    return 1;
}

using (client)
{
    Console.WriteLine("SHIELD controller -> Xbox 360. Press Ctrl+C to quit.");
    while (!cts.IsCancellationRequested)
    {
        var path = HidDevice.FindPaths(ShieldReports.VendorId, ShieldReports.ProductId).FirstOrDefault();
        if (path is null)
        {
            Console.WriteLine("Waiting for controller...");
            await WaitForControllerAsync(cts.Token);
            continue;
        }

        try
        {
            using var device = HidDevice.Open(path);
            Console.WriteLine($"Connected: {device.Product}");
            await RunAsync(device, client, cts.Token);
        }
        catch (OperationCanceledException)
        {
        }
        catch (IOException ex)
        {
            Console.WriteLine($"Controller disconnected: {ex.Message}");
        }
    }
}
return 0;

static async Task RunAsync(HidDevice device, ViGEmClient client, CancellationToken cancellationToken)
{
    IXbox360Controller xbox = client.CreateXbox360Controller();
    xbox.AutoSubmitReport = false;
    (byte Large, byte Small) lastRumble = (0, 0);
    xbox.FeedbackReceived += (_, e) =>
    {
        if ((e.LargeMotor, e.SmallMotor) == lastRumble)
            return;
        lastRumble = (e.LargeMotor, e.SmallMotor);
        Console.WriteLine($"Rumble request: large={e.LargeMotor} small={e.SmallMotor} (not forwarded yet)");
    };
    xbox.Connect();
    try
    {
        ShieldState last = default;
        while (true)
        {
            var report = await device.ReadReportAsync(cancellationToken);
            if (!ShieldReports.TryParseGamepad(report, out var state) || state == last)
                continue;
            XboxMapper.Apply(state, xbox);
            xbox.SubmitReport();
            if (state.IsPressed(ShieldButtons.VolumeUp) && !last.IsPressed(ShieldButtons.VolumeUp))
                MediaKeys.VolumeUp();
            if (state.IsPressed(ShieldButtons.VolumeDown) && !last.IsPressed(ShieldButtons.VolumeDown))
                MediaKeys.VolumeDown();
            if (state.Buttons != last.Buttons || state.DPad != last.DPad)
                Console.WriteLine($"Buttons: {state.Buttons}  D-pad: {state.DPad}");
            last = state;
        }
    }
    finally
    {
        xbox.Disconnect();
    }
}

// Sends the firmware-version (0x01) and serial-number (0x10) commands and prints every report for a few seconds.
static async Task<int> ProbeAsync(CancellationToken cancellationToken)
{
    var path = HidDevice.FindPaths(ShieldReports.VendorId, ShieldReports.ProductId).FirstOrDefault();
    if (path is null)
    {
        Console.Error.WriteLine("Controller not found.");
        return 1;
    }
    using var device = HidDevice.Open(path);
    Console.WriteLine($"Opened {device.Product}: input {device.InputReportLength} bytes, output {device.OutputReportLength} bytes");
    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
    timeout.CancelAfter(TimeSpan.FromSeconds(5));
    var reader = Task.Run(async () =>
    {
        try
        {
            while (true)
            {
                var report = await device.ReadReportAsync(timeout.Token);
                int n = report.Length;
                while (n > 1 && report[n - 1] == 0)
                    n--;
                Console.WriteLine($"  in : {Convert.ToHexString(report, 0, n)}");
            }
        }
        catch (OperationCanceledException)
        {
        }
    });
    byte seq = 1;
    foreach (byte cmd in new byte[] { 0x01, 0x10 })
    {
        Console.WriteLine($"  out: command 0x{cmd:X2}");
        await device.WriteReportAsync(new byte[] { ShieldReports.CommandReportId, cmd, seq++ }, cancellationToken);
        await Task.Delay(300, cancellationToken);
    }
    await reader;
    return 0;
}

static async Task WaitForControllerAsync(CancellationToken cancellationToken)
{
    // ContinueWith swallows cancellation so Ctrl+C exits through the main loop.
    while (!cancellationToken.IsCancellationRequested && !HidDevice.FindPaths(ShieldReports.VendorId, ShieldReports.ProductId).Any())
        await Task.Delay(1000, cancellationToken).ContinueWith(_ => { });
}
