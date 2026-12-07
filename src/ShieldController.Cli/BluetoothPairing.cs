using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;

namespace ShieldController.Cli;

/// <summary>Finds an unpaired SHIELD controller over classic Bluetooth and pairs it with Windows.</summary>
internal static class BluetoothPairing
{
    private const string ControllerName = "NVIDIA Controller";

    public static async Task<int> PairAsync(CancellationToken cancellationToken)
    {
        Console.WriteLine("Searching for an unpaired SHIELD controller (up to 2 minutes)...");
        var info = await FindAsync(TimeSpan.FromMinutes(2), cancellationToken);
        if (info is null)
        {
            Console.Error.WriteLine("No SHIELD controller found. Is it in pairing mode and unplugged from USB?");
            return 1;
        }

        Console.WriteLine($"Pairing with {info.Name}...");
        var custom = info.Pairing.Custom;
        custom.PairingRequested += (_, e) =>
        {
            Console.WriteLine($"  pairing request: {e.PairingKind}{(string.IsNullOrEmpty(e.Pin) ? "" : $" (PIN {e.Pin})")}");
            if (e.PairingKind == DevicePairingKinds.ProvidePin)
                e.Accept("0000");
            else
                e.Accept();
        };
        var result = await custom.PairAsync(
            DevicePairingKinds.ConfirmOnly | DevicePairingKinds.DisplayPin | DevicePairingKinds.ProvidePin | DevicePairingKinds.ConfirmPinMatch);
        Console.WriteLine($"Pairing result: {result.Status}");
        return result.Status is DevicePairingResultStatus.Paired or DevicePairingResultStatus.AlreadyPaired ? 0 : 1;
    }

    private static async Task<DeviceInformation?> FindAsync(TimeSpan timeout, CancellationToken cancellationToken)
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
                Console.WriteLine($"  seen: {device.Name}");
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
