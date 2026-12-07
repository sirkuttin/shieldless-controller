using System.Collections.Concurrent;
using System.Text;
using ShieldController.Core.Hid;

namespace ShieldController.Core.Shield;

/// <summary>
/// NVIDIA's host command channel: requests go out as report 4 (<c>04 cmd seq args...</c>),
/// replies come back as report 3 (<c>03 cmd seq data...</c>). The owner of the device's read loop
/// must pass every report 3 to <see cref="HandleReply"/>.
/// </summary>
public sealed class ShieldCommandChannel(HidDevice device)
{
    public const byte FirmwareVersion = 0x01;
    public const byte Battery = 0x07;
    public const byte SerialNumber = 0x10;
    public const byte Haptics = 0x39;

    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(1);

    private readonly ConcurrentDictionary<(byte Command, byte Seq), TaskCompletionSource<byte[]>> _pending = new();
    private int _seq;

    /// <summary>Sends a command and returns the reply data (the bytes after report ID, command and sequence).</summary>
    public async Task<byte[]> SendAsync(byte command, ReadOnlyMemory<byte> args, CancellationToken cancellationToken)
    {
        // 1..0xF0: the controller uses 0xFE for unsolicited notifications.
        byte seq = (byte)(Interlocked.Increment(ref _seq) % 0xF0 + 1);
        var reply = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[(command, seq)] = reply;
        try
        {
            var report = new byte[3 + args.Length];
            report[0] = ShieldReports.CommandReportId;
            report[1] = command;
            report[2] = seq;
            args.CopyTo(report.AsMemory(3));
            await device.WriteReportAsync(report, cancellationToken).ConfigureAwait(false);
            return await reply.Task.WaitAsync(DefaultTimeout, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _pending.TryRemove((command, seq), out _);
        }
    }

    /// <summary>Completes the pending request matching a report 3. Returns false for unsolicited reports.</summary>
    public bool HandleReply(ReadOnlySpan<byte> report)
    {
        if (report.Length < 3 || report[0] != ShieldReports.CommandReplyReportId)
            return false;
        if (!_pending.TryGetValue((report[1], report[2]), out var reply))
            return false;
        return reply.TrySetResult(report[3..].ToArray());
    }

    /// <summary>Sets both rumble motors (0 = off, 255 = full). Doesn't wait for a reply.</summary>
    /// <remarks>Report: <c>04 39 00 01 left right</c>. Left is the heavy motor, right the light one, as on an Xbox controller.</remarks>
    public Task SetRumbleAsync(byte left, byte right, CancellationToken cancellationToken) =>
        device.WriteReportAsync(new byte[] { ShieldReports.CommandReportId, Haptics, 0x00, 0x01, left, right }, cancellationToken);

    /// <summary>Reads the battery level in percent.</summary>
    /// <remarks>
    /// Reply (u16 little-endian): average voltage (mV), reserved byte, thermistor, minimum voltage,
    /// voltage at boot, another voltage, then capacity in percent. Matches the Linux driver's battery layout.
    /// </remarks>
    public async Task<int?> GetBatteryPercentAsync(CancellationToken cancellationToken)
    {
        const int CapacityOffset = 11;
        var data = await SendAsync(Battery, ReadOnlyMemory<byte>.Empty, cancellationToken).ConfigureAwait(false);
        return data.Length > CapacityOffset && data[CapacityOffset] <= 100 ? data[CapacityOffset] : null;
    }

    /// <summary>Reads the controller's serial number, e.g. "0324117016306".</summary>
    public async Task<string?> GetSerialNumberAsync(CancellationToken cancellationToken)
    {
        // Reply: 00 02 followed by the serial number in ASCII.
        var data = await SendAsync(SerialNumber, ReadOnlyMemory<byte>.Empty, cancellationToken).ConfigureAwait(false);
        int start = Array.FindIndex(data, b => b is >= 0x20 and < 0x7F);
        if (start < 0)
            return null;
        int end = Array.FindIndex(data, start, b => b is < 0x20 or >= 0x7F);
        return Encoding.ASCII.GetString(data, start, (end < 0 ? data.Length : end) - start);
    }
}
