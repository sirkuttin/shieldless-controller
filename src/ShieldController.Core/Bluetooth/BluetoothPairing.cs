using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;

namespace ShieldController.Core.Bluetooth;

/// <summary>Finds an unpaired SHIELD controller over classic Bluetooth and pairs it with Windows.</summary>
public static class BluetoothPairing
{
    private const string ControllerName = "NVIDIA Controller";

    /// <summary>Searches for up to <paramref name="timeout"/> and pairs the first SHIELD controller found.</summary>
    /// <returns>True if the controller is paired afterwards.</returns>
    public static async Task<bool> PairAsync(TimeSpan timeout, Action<string> log, CancellationToken cancellationToken)
    {
        log("Searching for an unpaired SHIELD controller...");
        var info = await FindAsync(timeout, log, cancellationToken);
        if (info is null)
        {
            log("No SHIELD controller found. Is it in pairing mode and unplugged from USB?");
            return false;
        }

        log($"Pairing with {info.Name}...");
        var custom = info.Pairing.Custom;
        custom.PairingRequested += (_, e) =>
        {
            log($"Pairing request: {e.PairingKind}{(string.IsNullOrEmpty(e.Pin) ? "" : $" (PIN {e.Pin})")}");
            if (e.PairingKind == DevicePairingKinds.ProvidePin)
                e.Accept("0000");
            else
                e.Accept();
        };
        var result = await custom.PairAsync(
            DevicePairingKinds.ConfirmOnly | DevicePairingKinds.DisplayPin | DevicePairingKinds.ProvidePin | DevicePairingKinds.ConfirmPinMatch);
        log($"Pairing result: {result.Status}");
        return result.Status is DevicePairingResultStatus.Paired or DevicePairingResultStatus.AlreadyPaired;
    }

    private static async Task<DeviceInformation?> FindAsync(TimeSpan timeout, Action<string> log, CancellationToken cancellationToken)
    {
        var found = new TaskCompletionSource<DeviceInformation?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var seen = new Dictionary<string, DeviceInformation>();
        var watcher = DeviceInformation.CreateWatcher(
            BluetoothDevice.GetDeviceSelectorFromPairingState(false),
            null,
            DeviceInformationKind.AssociationEndpoint);

        void Check(DeviceInformation device)
        {
            if (device.Name.Contains(ControllerName, StringComparison.OrdinalIgnoreCase))
                found.TrySetResult(device);
        }

        watcher.Added += (_, device) =>
        {
            lock (seen)
                seen[device.Id] = device;
            if (!string.IsNullOrEmpty(device.Name))
                log($"Seen: {device.Name}");
            Check(device);
        };
        watcher.Updated += (_, update) =>
        {
            DeviceInformation? device;
            lock (seen)
                if (!seen.TryGetValue(update.Id, out device))
                    return;
            device.Update(update);
            Check(device);
        };

        watcher.Start();
        try
        {
            using var timer = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timer.CancelAfter(timeout);
            using (timer.Token.Register(() => found.TrySetResult(null)))
                return await found.Task;
        }
        finally
        {
            watcher.Stop();
        }
    }
}
