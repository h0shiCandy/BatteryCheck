using System.Diagnostics;
using Windows.Devices.Enumeration;
using Windows.Devices.HumanInterfaceDevice;
using Windows.Gaming.Input;
using Windows.System.Power;

namespace BatteryCheck;

internal readonly record struct GamepadBattery(Guid ContainerId, int? Percent, bool? Charging);

internal static class GamingInput
{
    private const string Container = "System.Devices.ContainerId";
    private const string Vendor = "System.DeviceInterface.Hid.VendorId";
    private const string Product = "System.DeviceInterface.Hid.ProductId";

    internal readonly record struct Model(ushort VendorId, ushort ProductId);
    internal readonly record struct Sample(Model Model, int? Percent, bool? Charging);

    internal static int? Percentage(bool wireless, BatteryStatus status, int? remaining, int? full)
    {
        // Some USB and virtual controllers report a permanent 100% even without a battery.
        if (!wireless || status == BatteryStatus.NotPresent || remaining is not >= 0 ||
            full is not > 0 || remaining > full) return null;
        return (int)Math.Round(100d * remaining.Value / full.Value, MidpointRounding.AwayFromZero);
    }

    internal static async Task<GamepadBattery[]> ReadAsync(bool initialize, CancellationToken token = default)
    {
        try
        {
            // Windows populates the controller collection asynchronously on first access.
            if (initialize)
            {
                _ = Gamepad.Gamepads;
                await Task.Delay(600, token).ConfigureAwait(false);
            }

            var samples = new List<Sample>();
            foreach (var pad in Gamepad.Gamepads)
            {
                try
                {
                    var wireless = pad.IsWireless;
                    if (!wireless || RawGameController.FromGameController(pad) is not { } raw) continue;
                    var model = new Model(raw.HardwareVendorId, raw.HardwareProductId);
                    var report = pad.TryGetBatteryReport();
                    var level = report == null ? null : Percentage(wireless, report.Status,
                        report.RemainingCapacityInMilliwattHours, report.FullChargeCapacityInMilliwattHours);
                    bool? charging = report?.Status switch
                    {
                        BatteryStatus.Charging => true,
                        BatteryStatus.Discharging or BatteryStatus.Idle => false,
                        _ => null
                    };
                    samples.Add(new(model, level, charging));
                }
                catch (Exception e) { Debug.WriteLine(e); } // A controller may disconnect mid-read.
            }
            if (!samples.Any(s => s.Percent.HasValue || s.Charging.HasValue)) return [];

            // Gamepad has no Bluetooth endpoint ID. Resolve its VID/PID through the
            // gamepad HID interface (Generic Desktop, Game Pad) without opening it.
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(2));
            var devices = await DeviceInformation.FindAllAsync(HidDevice.GetDeviceSelector(1, 5),
                [Container, Vendor, Product], DeviceInformationKind.DeviceInterface)
                .AsTask(timeout.Token).WaitAsync(timeout.Token).ConfigureAwait(false);
            var interfaces = new List<(Model, Guid)>();
            foreach (var d in devices)
            {
                if (d.Properties.TryGetValue(Vendor, out var v) && v is ushort vendor &&
                    d.Properties.TryGetValue(Product, out var p) && p is ushort product)
                    interfaces.Add((new(vendor, product),
                        d.Properties.TryGetValue(Container, out var c) && c is Guid id ? id : Guid.Empty));
            }
            return Match(samples, interfaces);
        }
        catch (Exception e) when (!token.IsCancellationRequested)
        {
            Debug.WriteLine(e); // Bluetooth and XInput remain available when WGI is unavailable.
            return [];
        }
    }

    internal static GamepadBattery[] Match(IEnumerable<Sample> samples, IEnumerable<(Model Model, Guid Container)> interfaces)
    {
        // Identical models cannot be assigned to different physical pads by list order.
        // Multiple HID collections in a single container still mean one device.
        var containers = interfaces.Distinct().ToLookup(i => i.Model, i => i.Container);
        var result = new List<GamepadBattery>();
        foreach (var group in samples.GroupBy(s => s.Model))
        {
            if (group.Key.VendorId == 0 || group.Count() != 1 || containers[group.Key].Count() != 1) continue;
            var sample = group.Single();
            var id = containers[group.Key].Single();
            if (id != Guid.Empty && (sample.Percent is >= 0 and <= 100 || sample.Charging.HasValue))
                result.Add(new(id, sample.Percent, sample.Charging));
        }
        return result.ToArray();
    }

    // Rebuild from the original sources on every change. A disconnected pad never
    // leaves a synthetic row, a stale percentage or a new settings key behind.
    internal static IEnumerable<Reading> Merge(IEnumerable<Reading> source, IReadOnlyList<GamepadBattery> batteries)
    {
        if (batteries.Count == 0) return source;
        var rows = source.ToArray();
        var endpoints = rows.Index().Where(r => r.Item.Kind == "bluetooth").ToLookup(r => r.Item.ContainerId);
        foreach (var group in batteries.GroupBy(b => b.ContainerId))
        {
            if (group.Key == Guid.Empty || group.Count() != 1) continue;
            var battery = group.Single();
            var candidates = endpoints[group.Key];
            if (battery.Percent is < 0 or > 100 || candidates.Count() != 1) continue;
            var (index, device) = candidates.Single();
            rows[index] = device.Supplement(battery.Percent, battery.Charging, "Windows.Gaming.Input") with
            {
                Traits = device.Traits | DeviceTraits.Gamepad
            };
        }
        return rows;
    }
}
