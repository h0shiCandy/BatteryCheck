using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Windows.Devices.Enumeration;

namespace BatteryCheck;

internal static class NetworkDevices
{
    private const string Protocol = "System.Devices.Aep.ProtocolId";
    private const string Connected = "System.Devices.Aep.IsConnected";
    private const string Present = "System.Devices.Aep.IsPresent";
    private const string Battery = "System.Devices.BatteryLife";

    // https://learn.microsoft.com/windows/uwp/devices-sensors/enumerate-devices-over-a-network
    private static readonly Dictionary<Guid, string> Protocols = new()
    {
        [new("0407d24e-53de-4c9a-9ba1-9ced54641188")] = "Wi-Fi Direct",
        [new("0e261de4-12f0-46e6-91ba-428607ccef64")] = "UPnP",
        [new("782232aa-a2f9-4993-971b-aedc551346b0")] = "WSD"
    };

    private static readonly string Selector = string.Join(" OR ",
        Protocols.Keys.Select(id => $"{Protocol}:=\"{id:B}\""));

    internal static async Task<IReadOnlyList<Reading>> QueryAsync()
    {
        IReadOnlyList<Reading> result = [];
        await WatchAsync(snapshot => result = snapshot, false, CancellationToken.None);
        return result;
    }

    internal static Task MonitorAsync(Action<IReadOnlyList<Reading>> publish, CancellationToken token) =>
        WatchAsync(publish, true, token);

    // Keep one watcher alive. A late enumeration or a property change updates the
    // LAN devices without starting new discovery passes for the other transports.
    private static async Task WatchAsync(Action<IReadOnlyList<Reading>> publish, bool continuous, CancellationToken token)
    {
        var devices = new Dictionary<string, DeviceInformation>(StringComparer.OrdinalIgnoreCase);
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        bool collecting = true, initialized = false;

        void Report()
        {
            if (!initialized || token.IsCancellationRequested) return;
            publish(devices.Values.Select(ToReading).OfType<Reading>().OrderBy(r => r.Id).ToArray());
        }

        void Added(DeviceWatcher sender, DeviceInformation device)
        {
            lock (devices)
            {
                if (!collecting) return;
                devices[device.Id] = device;
                Report();
            }
        }

        void Updated(DeviceWatcher sender, DeviceInformationUpdate change)
        {
            lock (devices)
            {
                if (!collecting || !devices.TryGetValue(change.Id, out var device)) return;
                try { device.Update(change); }
                catch (Exception ex) when (IsWatcherError(ex)) { devices.Remove(change.Id); }
                Report();
            }
        }

        void Removed(DeviceWatcher sender, DeviceInformationUpdate change)
        {
            lock (devices)
                if (collecting && devices.Remove(change.Id)) Report();
        }

        void Finished(DeviceWatcher sender, object args) => finished.TrySetResult();
        void Stopped(DeviceWatcher sender, object args)
        {
            finished.TrySetResult();
            stopped.TrySetResult();
        }

        try
        {
            var watcher = DeviceInformation.CreateWatcher(Selector,
                [Protocol, Connected, Present, Battery], DeviceInformationKind.AssociationEndpoint);
            watcher.Added += Added;
            watcher.Updated += Updated;
            watcher.Removed += Removed;
            watcher.EnumerationCompleted += Finished;
            watcher.Stopped += Stopped;
            try
            {
                watcher.Start();
                try { await finished.Task.WaitAsync(TimeSpan.FromSeconds(2), token).ConfigureAwait(false); }
                catch (TimeoutException) { /* Report the available devices now. */ }
                lock (devices)
                {
                    initialized = true;
                    Report();
                    if (!continuous) collecting = false;
                }
                if (continuous) await stopped.Task.WaitAsync(token).ConfigureAwait(false);
            }
            finally
            {
                lock (devices) collecting = false;
                watcher.Added -= Added;
                watcher.Updated -= Updated;
                watcher.Removed -= Removed;
                watcher.EnumerationCompleted -= Finished;
                watcher.Stopped -= Stopped;
                if (watcher.Status is DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted)
                    watcher.Stop();
            }
        }
        catch (Exception ex) when (IsWatcherError(ex))
        {
            // The monitor supervisor retries if Windows disables discovery temporarily.
            if (!token.IsCancellationRequested) publish([]);
        }
    }

    private static bool IsWatcherError(Exception ex) =>
        ex is COMException or UnauthorizedAccessException or InvalidOperationException or ArgumentException;

    private static Reading? ToReading(DeviceInformation device)
    {
        try { return FromProperties(device); }
        catch (Exception ex) when (IsWatcherError(ex)) { return null; }
    }

    private static Reading? FromProperties(DeviceInformation device)
    {
        var properties = device.Properties;
        if (!properties.TryGetValue(Protocol, out var protocol) || protocol is not Guid id ||
            !Protocols.TryGetValue(id, out var connection)) return null;

        properties.TryGetValue(Connected, out var connected);
        properties.TryGetValue(Present, out var present);
        properties.TryGetValue(Battery, out var battery);
        int? level = battery is byte value && value <= 100 ? value : null;

        // Windows returns cached paired endpoints. Some protocols have no connection
        // flag; only include those if discovered live and reporting an actual level.
        if (present is false || connected is false ||
            (connected is not true && (present is not true || level is null))) return null;

        string name = device.Name.Trim();
        if (name.Contains("nareface", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("NARE Facial", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("나래 페이셜", StringComparison.Ordinal) ||
            device.Id.Contains("nareface", StringComparison.OrdinalIgnoreCase)) return null;

        // Some endpoints have only an address or a URI for a display name.
        if (name.Length == 0 || name.Equals(device.Id, StringComparison.OrdinalIgnoreCase) ||
            Regex.IsMatch(name, @"[:\\]|(?:\d{1,3}\.){3}\d{1,3}|(?:[0-9a-fA-F]{2}[-.]?){6}"))
            name = $"{connection} 장치";

        var key = Reading.Key("network", device.Id);
        // UPnP and WSD can use Ethernet. Mark LAN presence without inferring a band.
        return new(name, connection, level, level.HasValue ? "Windows 보고값" : "배터리 정보 없음")
        {
            Id = key, Kind = "network", Traits = Reading.Lookup(key, name)
        };
    }
}
