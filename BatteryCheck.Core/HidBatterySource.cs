using System.Collections.Concurrent;
using System.Diagnostics;
using Windows.Devices.Enumeration;

namespace BatteryCheck;

internal sealed record HidCollection(string Path, string Instance, string Name, Guid ContainerId,
    ushort Page, ushort Usage, ushort Vendor, ushort Product);

internal static class HidBatterySource
{
    private const string Selector = "System.Devices.InterfaceClassGuid:=\"{4D1E55B2-F16F-11CF-88CB-001111000030}\" " +
        "AND System.Devices.InterfaceEnabled:=System.StructuredQueryType.Boolean#True";
    private const string Container = "System.Devices.ContainerId";
    private const string Instance = "System.Devices.DeviceInstanceId";
    private const string HidKey = "System.DeviceInterface.Hid.";
    private static readonly Guid SystemContainer = new("00000000-0000-0000-ffff-ffffffffffff");
    private static readonly ConcurrentDictionary<string, byte> Busy = new(StringComparer.OrdinalIgnoreCase);

    // Include Bluetooth HID collections whose interface path doesn't start with VID_.
    // This snapshot also identifies the USB providers' existing collections.
    internal static async Task<HidCollection[]> DiscoverAsync(bool detectVr, CancellationToken token = default)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromSeconds(3));
        try
        {
            var devices = await DeviceInformation.FindAllAsync(Selector, [Container, Instance,
                HidKey + "UsagePage", HidKey + "UsageId", HidKey + "VendorId", HidKey + "ProductId"],
                DeviceInformationKind.DeviceInterface).AsTask(limit.Token).WaitAsync(limit.Token).ConfigureAwait(false);
            var result = new List<HidCollection>();
            foreach (var d in devices)
            {
                if (!d.Properties.TryGetValue(Container, out var value) || value is not Guid id ||
                    id == Guid.Empty || id == SystemContainer) continue;
                ushort Number(string key) => d.Properties.TryGetValue(HidKey + key, out var v) && v is ushort n ? n : (ushort)0;
                ushort vendor = Number("VendorId"), product = Number("ProductId");
                if (vendor == 0x28DE && product == 0x2101) continue; // handled by OpenVR
                if (!detectVr && Reading.Lookup("", d.Name).HasFlag(DeviceTraits.Vr)) continue;
                d.Properties.TryGetValue(Instance, out var instance);
                result.Add(new(d.Id, instance as string ?? "", d.Name, id, Number("UsagePage"),
                    Number("UsageId"), vendor, product));
            }
            return result.OrderBy(d => d.Path, StringComparer.OrdinalIgnoreCase).ToArray();
        }
        catch (Exception e) when (!token.IsCancellationRequested)
        {
            Debug.WriteLine(e);
            return [];
        }
    }

    internal static HidEndpoint[] Identify(IEnumerable<HidEndpoint> endpoints, HidCollection[] catalog)
    {
        var map = catalog.ToDictionary(d => d.Path, d => d.ContainerId, StringComparer.OrdinalIgnoreCase);
        return endpoints.Select(d => d with { ContainerId = map.GetValueOrDefault(d.Path) }).ToArray();
    }

    // Descriptor inspection happens at discovery. Re-read only collections declaring
    // standard battery controls, at a low rate independent of controller input.
    internal static async Task<HidCollection[]> CandidatesAsync(HidCollection[] catalog, CancellationToken token)
    {
        var inspections = await Task.WhenAll(catalog.Select(d => FieldsAsync(d, true, token))).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        return catalog.Where((item, i) => inspections[i].Length != 0).ToArray();
    }

    // Some Xbox-compatible controllers use all eight bits for packed flags instead
    // of a linear strength. Never manufacture a percentage from that representation.
    private static bool Supported(HidCollection item, HidBatteryField f) =>
        !(item is { Page: 1, Usage: 5, Vendor: 0x045E } && f is { Page: 6, Usage: 0x20, Max: 255 });

    // IG_00, IG_01, ... are Windows XInput interface indices, not model IDs.
    // Confirm the bus independently: Bluetooth gamepads can also have IG_ interfaces.
    internal static bool IsXInputGamepad(HidCollection item) =>
        item is { Page: 1, Usage: 5 } &&
        System.Text.RegularExpressions.Regex.IsMatch(item.Instance,
            @"^HID\\[^\\]*&IG_[0-9A-F]{2}(?:&|\\)", System.Text.RegularExpressions.RegexOptions.IgnoreCase |
            System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    internal static async Task<HidCollection?> UsbGamepadAsync(HidCollection[] catalog, CancellationToken token = default)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromSeconds(1));
        HidCollection? result = null;
        try
        {
            foreach (var item in catalog.Where(IsXInputGamepad))
            {
                if (await TransportAsync(item, limit.Token).ConfigureAwait(false) != DeviceTraits.Usb) continue;
                if (result != null && result.ContainerId != item.ContainerId) return null;
                result = item;
            }
            return result;
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { return null; }
    }

    private static async Task<DeviceTraits> TransportAsync(HidCollection item, CancellationToken token)
    {
        if (item.Path.Contains("#{00001124-", StringComparison.OrdinalIgnoreCase) ||
            item.Path.Contains("#{00001812-", StringComparison.OrdinalIgnoreCase)) return DeviceTraits.Bluetooth;
        if (item.Instance.Length == 0) return DeviceTraits.None;
        try
        {
            const string parent = "System.Devices.Parent";
            var device = await DeviceInformation.CreateFromIdAsync(item.Instance, [parent], DeviceInformationKind.Device)
                .AsTask(token).WaitAsync(token).ConfigureAwait(false);
            if (device != null && device.Properties.TryGetValue(parent, out var p) && p is string path)
            {
                if (path.StartsWith("BTH", StringComparison.OrdinalIgnoreCase)) return DeviceTraits.Bluetooth;
                if (path.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase)) return DeviceTraits.Usb;
            }
        }
        catch (Exception e) when (!token.IsCancellationRequested) { Debug.WriteLine(e); }
        return DeviceTraits.None;
    }

    internal static async Task<HidBatteryField[]> FieldsAsync(HidCollection item, bool descriptorsOnly, CancellationToken token,
        BatteryFields needed = BatteryFields.Both)
    {
        // Native GET_REPORT calls cannot be cancelled reliably. A timeout must
        // release the monitor, but not let another session re-enter the same driver.
        if (needed == BatteryFields.None || !Busy.TryAdd(item.Path, 0)) return [];
        var work = Task.Run<HidBatteryField[]>(() =>
        {
            try
            {
                token.ThrowIfCancellationRequested();
                return HidBatteryReader.Read(item.Path, descriptorsOnly, needed).Where(f => Supported(item, f)).ToArray();
            }
            catch (Exception e) { Debug.WriteLine(e); return []; }
            finally { Busy.TryRemove(item.Path, out _); }
        });
        try { return await work.WaitAsync(TimeSpan.FromSeconds(2), token).ConfigureAwait(false); }
        catch (TimeoutException) { return []; }
    }

    private static async Task<Reading?> ReadAsync(HidCollection item, BatteryFields needed, CancellationToken token)
    {
        var fields = await FieldsAsync(item, false, token, needed).ConfigureAwait(false);
        var (level, charging) = HidBattery.Decode(fields);
        if (level == null && charging == null) return null;
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromSeconds(1));
        try
        {
            var traits = await TransportAsync(item, limit.Token);
            if (item is { Page: 1, Usage: 5 }) traits |= DeviceTraits.Gamepad;
            var name = string.IsNullOrWhiteSpace(item.Name) ? "HID" : item.Name;
            return new(name, "HID", level, HidBattery.Status(charging))
            {
                Id = Reading.Key("hid-battery", item.ContainerId.ToString("N")), Kind = "hid-battery",
                ContainerId = item.ContainerId, IsCharging = charging, Traits = traits | Reading.Lookup("", name)
            };
        }
        catch (Exception e) when (!token.IsCancellationRequested) { Debug.WriteLine(e); return null; }
    }

    internal static async Task<Reading[]> QueryAsync(HidCollection[] candidates, IReadOnlyList<Reading> primary, CancellationToken token)
    {
        var rows = await Task.WhenAll(candidates.Select(c =>
            ReadAsync(c, HidBattery.Missing(primary, c.ContainerId), token))).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        return rows.OfType<Reading>().ToArray();
    }
}
