using ShieldController.Core.Bluetooth;
using ShieldController.Core.Bridge;
using ShieldController.Core.Hid;
using ShieldController.Core.Shield;

// Console front end for testing: Xbox 360 emulation, --probe (command channel) and --pair (Bluetooth).
using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

if (args.Contains("--probe"))
{
    // Optional hex command codes after --probe, e.g. "--probe 07 46"; defaults to firmware version and serial number.
    var commands = args.SkipWhile(a => a != "--probe").Skip(1).Select(a => Convert.ToByte(a, 16)).ToArray();
    return await ProbeAsync(commands.Length > 0 ? commands : [ShieldCommandChannel.FirmwareVersion, ShieldCommandChannel.SerialNumber], cts.Token);
}
if (args.Contains("--raw"))
{
    // Each argument after --raw is one report-4 payload in hex (without the report ID), sent one second apart,
    // e.g. "--raw 3900014040 3900010000".
    var payloads = args.SkipWhile(a => a != "--raw").Skip(1).Select(Convert.FromHexString).ToArray();
    return await SendRawAsync(payloads, cts.Token);
}
if (args.Contains("--test-rumble"))
{
    // Rumbles XInput player 1 the way a game would: left (heavy) motor, then right (light) motor.
    foreach (var (left, right) in new (ushort, ushort)[] { (40000, 0), (0, 0), (0, 40000), (0, 0) })
    {
        var vibration = new XInputVibration { LeftMotorSpeed = left, RightMotorSpeed = right };
        uint result = XInputSetState(0, ref vibration);
        Console.WriteLine($"XInput player 1: left={left} right={right} -> {(result == 0 ? "ok" : $"error {result}")}");
        await Task.Delay(1000);
    }
    return 0;
}
if (args.Contains("--pair"))
    return await BluetoothPairing.PairAsync(TimeSpan.FromMinutes(2), Console.WriteLine, cts.Token) ? 0 : 1;

using var manager = new ControllerManager();
manager.Log += message => Console.WriteLine($"{DateTime.Now:HH:mm:ss} {message}");
try
{
    manager.Start();
}
catch (Exception ex)
{
    Console.Error.WriteLine($"ViGEmBus driver not available: {ex.Message}");
    return 1;
}
Console.WriteLine("SHIELD controller -> Xbox 360. Press Ctrl+C to quit.");
try
{
    await Task.Delay(Timeout.Infinite, cts.Token);
}
catch (OperationCanceledException)
{
}
return 0;

static async Task<int> SendRawAsync(byte[][] payloads, CancellationToken cancellationToken)
{
    var path = HidDevice.FindPaths(ShieldReports.VendorId, ShieldReports.ProductId).FirstOrDefault();
    if (path is null)
    {
        Console.Error.WriteLine("Controller not found.");
        return 1;
    }
    using var device = HidDevice.Open(path);
    foreach (var payload in payloads)
    {
        Console.WriteLine($"  out: 04{Convert.ToHexString(payload)}");
        await device.WriteReportAsync((byte[])[ShieldReports.CommandReportId, .. payload], cancellationToken);
        await Task.Delay(1000, cancellationToken);
    }
    return 0;
}

// Sends the given commands and prints every report for a few seconds.
static async Task<int> ProbeAsync(byte[] commands, CancellationToken cancellationToken)
{
    var path = HidDevice.FindPaths(ShieldReports.VendorId, ShieldReports.ProductId).FirstOrDefault();
    if (path is null)
    {
        Console.Error.WriteLine("Controller not found.");
        return 1;
    }
    using var device = HidDevice.Open(path);
    Console.WriteLine($"Opened {device.Product}: input {device.InputReportLength} bytes, output {device.OutputReportLength} bytes");
    Console.WriteLine($"Instance ID: {HidDevice.GetInstanceId(path)}");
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
    foreach (byte cmd in commands)
    {
        Console.WriteLine($"  out: command 0x{cmd:X2}");
        await device.WriteReportAsync(new byte[] { ShieldReports.CommandReportId, cmd, seq++ }, cancellationToken);
        await Task.Delay(300, cancellationToken);
    }
    await reader;
    return 0;
}

[System.Runtime.InteropServices.DllImport("xinput1_4.dll")]
static extern uint XInputSetState(uint userIndex, ref XInputVibration vibration);

struct XInputVibration
{
    public ushort LeftMotorSpeed;
    public ushort RightMotorSpeed;
}
