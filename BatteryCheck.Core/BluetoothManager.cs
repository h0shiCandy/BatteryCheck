using System.Globalization;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;

namespace BatteryCheck;

/// <summary>Read paired Windows endpoints. Only an explicit action holds a GATT session.</summary>
public static class BluetoothManager
{
    public sealed record Adapter(string Name, RadioState Power, bool? Classic, bool? LowEnergy,
        bool? Central, bool? Peripheral, bool? ExtendedAdvertising, string? CoreVersion = null);

    public sealed record Device(string Key, string Name, bool LowEnergy, bool? Connected)
    {
        // Windows IDs may contain addresses. Keep them out of the public model and UI.
        internal string EndpointId { get; init; } = "";
        internal string? AddressKey { get; init; }
        internal int? Ordinal { get; init; }
        public DeviceTraits Traits { get; init; } = DeviceTraits.Bluetooth;
        public string DisplayName => Ordinal is int n ? $"{Name} {n}" : Name;
    }

    public sealed record Snapshot(Adapter? Adapter, IReadOnlyList<Device> Devices, bool Incomplete);
    public enum AppConnection { None, Waiting, Active }

    private const string ConnectedProperty = "System.Devices.Aep.IsConnected";
    private const string AddressProperty = "System.Devices.Aep.DeviceAddress";
    private static readonly Dictionary<string, Link> Links = new(StringComparer.Ordinal);
    private static readonly Lock Gate = new();
    private static int generation;

    public static int SessionCount { get { lock (Gate) return Links.Count; } }

    public static async Task<Snapshot> QueryAsync(CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        var adapterTask = ReadAdapterAsync(token);
        var classic = ReadPairedAsync(false, token);
        var le = ReadPairedAsync(true, token);
        await Task.WhenAll(adapterTask, classic, le);
        token.ThrowIfCancellationRequested();

        var (adapter, failed) = await adapterTask;
        var devices = new Dictionary<string, Device>(StringComparer.Ordinal);
        foreach (var result in new[] { await classic, await le })
        {
            if (result is null) { failed = true; continue; }
            foreach (var device in result) devices[device.Key] = device;
        }
        // If Windows stops listing a device, the user can still release its pending request.
        HashSet<string> owned;
        lock (Gate)
        {
            foreach (var link in Links.Values)
                devices.TryAdd(link.Entry.Key, link.Entry with { Connected = null });
            owned = Links.Keys.ToHashSet(StringComparer.Ordinal);
        }

        return new(adapter, Consolidate(devices.Values, owned), failed);
    }

    // Only merge positive matches on both transport and address. Two devices with the
    // same advertised name may be separate peripherals. Missing addresses stay distinct.
    internal static Device[] Consolidate(IEnumerable<Device> endpoints, HashSet<string> owned)
    {
        var sorted = endpoints.GroupBy(d => (d.LowEnergy, Identity: d.AddressKey ?? d.Key)).Select(group =>
        {
            var best = group.OrderByDescending(d => d.Connected).ThenBy(d => d.Key, StringComparer.Ordinal).First();
            var active = group.FirstOrDefault(d => owned.Contains(d.Key));
            var traits = group.Aggregate(DeviceTraits.None, (all, endpoint) => all | endpoint.Traits);
            return (active ?? best) with { Connected = best.Connected, Traits = traits };
        }).OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(d => d.LowEnergy).ThenBy(d => d.AddressKey ?? d.Key, StringComparer.Ordinal);
        return sorted.GroupBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)
            .SelectMany(group => group.Select((d, i) => d with { Ordinal = group.Count() > 1 ? i + 1 : null }))
            .ToArray();
    }

    internal static string? AddressKey(string? address)
    {
        string? hex = address?.Trim().Replace(":", "").Replace("-", "");
        if (hex?.Length != 12 || !ulong.TryParse(hex, NumberStyles.AllowHexSpecifier,
            CultureInfo.InvariantCulture, out var value) || value is 0 or 0xFFFFFFFFFFFFUL) return null;
        return Reading.Key("aep", hex);
    }

    private static async Task<(Adapter? Adapter, bool Failed)> ReadAdapterAsync(CancellationToken token)
    {
        BluetoothAdapter? adapter = null;
        Radio? radio = null;
        bool failed = false;
        try
        {
            adapter = await BluetoothAdapter.GetDefaultAsync().AsTask(token);
            if (adapter != null) radio = await adapter.GetRadioAsync().AsTask(token);
        }
        catch (Exception) when (!token.IsCancellationRequested) { failed = true; }

        // Some systems expose a powered-off radio without a default adapter.
        if (radio == null)
        {
            try
            {
                var radios = await Radio.GetRadiosAsync().AsTask(token);
                // Avoid attributing a different adapter's radio state to the default one.
                var candidates = radios.Where(r => r.Kind == RadioKind.Bluetooth).Take(2).ToArray();
                if (candidates.Length == 1) radio = candidates[0];
                else if (candidates.Length > 1) failed = true;
            }
            catch (Exception) when (!token.IsCancellationRequested) { failed = true; }
        }
        if (adapter == null && radio == null) return (null, failed);

        string? name = radio?.Name;
        string? version = null;
        if (adapter != null)
        {
            try
            {
                var info = await DeviceInformation.CreateFromIdAsync(adapter.DeviceId).AsTask(token);
                if (!string.IsNullOrWhiteSpace(info?.Name)) name = info.Name;
            }
            catch (Exception) when (!token.IsCancellationRequested) { /* Radio name is sufficient. */ }
            try { version = await BluetoothVersion.ReadAsync(adapter.BluetoothAddress, token); }
            catch (Exception) when (!token.IsCancellationRequested) { /* Optional driver information. */ }
        }
        return (new Adapter(string.IsNullOrWhiteSpace(name) ? "Bluetooth 어댑터" : name,
            radio?.State ?? RadioState.Unknown, adapter?.IsClassicSupported, adapter?.IsLowEnergySupported,
            adapter?.IsCentralRoleSupported, adapter?.IsPeripheralRoleSupported, adapter?.IsExtendedAdvertisingSupported,
            version), failed);
    }

    private static async Task<Device[]?> ReadPairedAsync(bool le, CancellationToken token)
    {
        try
        {
            // Paired selectors avoid scanning for nearby, unrelated hardware.
            var selector = le ? BluetoothLEDevice.GetDeviceSelectorFromPairingState(true)
                              : BluetoothDevice.GetDeviceSelectorFromPairingState(true);
            var devices = await DeviceInformation.FindAllAsync(selector, [ConnectedProperty, AddressProperty, .. BluetoothScan.TraitKeys],
                DeviceInformationKind.AssociationEndpoint).AsTask(token);
            return devices.Select(info =>
            {
                info.Properties.TryGetValue(ConnectedProperty, out var connected);
                info.Properties.TryGetValue(AddressProperty, out var address);
                string id = Reading.Key("bluetooth", info.Id);
                string name = string.IsNullOrWhiteSpace(info.Name) ? "이름 없는 장치" : info.Name.Trim();
                return new Device(id, name, le, connected as bool?)
                {
                    EndpointId = info.Id, AddressKey = AddressKey(address as string),
                    Traits = BluetoothScan.Identify(info, id, name)
                };
            }).ToArray();
        }
        catch (Exception) when (!token.IsCancellationRequested) { return null; }
    }

    public static AppConnection State(Device entry)
    {
        lock (Gate)
        {
            if (!Links.TryGetValue(entry.Key, out var link)) return AppConnection.None;
            try
            {
                if (link.Session.SessionStatus == GattSessionStatus.Active) return AppConnection.Active;
            }
            catch (Exception) { /* Still allow releasing a session after radio removal. */ }
            return AppConnection.Waiting;
        }
    }

    // Call from the UI thread. Windows may request access. MaintainConnection is an
    // asynchronous request, not proof that the device is reachable or already connected.
    // https://learn.microsoft.com/windows/apps/develop/devices-sensors/gatt-client
    public static async Task<bool> ConnectAsync(Device entry, CancellationToken token)
    {
        if (!entry.LowEnergy || entry.EndpointId.Length == 0) return false;
        token.ThrowIfCancellationRequested();
        int version;
        lock (Gate)
        {
            if (Links.ContainsKey(entry.Key)) return true;
            version = generation;
        }

        BluetoothLEDevice? device = null;
        GattSession? session = null;
        try
        {
            device = await BluetoothLEDevice.FromIdAsync(entry.EndpointId).AsTask(token);
            token.ThrowIfCancellationRequested();
            if (device == null || !device.DeviceInformation.Pairing.IsPaired) return false;
            session = await GattSession.FromDeviceIdAsync(device.BluetoothDeviceId).AsTask(token);
            token.ThrowIfCancellationRequested();
            if (session == null || !session.CanMaintainConnection) return false;
            lock (Gate)
            {
                if (version != generation) return false;
                if (Links.ContainsKey(entry.Key)) return true;
                session.MaintainConnection = true;
                Links.Add(entry.Key, new(entry, device, session));
                session = null;
                device = null;
                return true;
            }
        }
        finally
        {
            try { session?.Dispose(); }
            finally { device?.Dispose(); }
        }
    }

    public static void Disconnect(Device entry)
    {
        Link? link;
        lock (Gate) Links.Remove(entry.Key, out link);
        link?.Dispose();
    }

    public static void ReleaseAll()
    {
        Link[] links;
        lock (Gate)
        {
            generation++;
            links = Links.Values.ToArray();
            Links.Clear();
        }
        foreach (var link in links) link.Dispose();
    }

    private sealed record Link(Device Entry, BluetoothLEDevice Device, GattSession Session) : IDisposable
    {
        public void Dispose()
        {
            // Release only this app's requests. The OS or another app may keep the link active.
            try { Session.MaintainConnection = false; } catch (Exception) { }
            try { Session.Dispose(); } catch (Exception) { }
            try { Device.Dispose(); } catch (Exception) { }
        }
    }
}
