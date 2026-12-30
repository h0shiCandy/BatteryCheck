namespace BatteryCheck;

[Flags]
internal enum BatteryFields { None = 0, Level = 1, Charging = 2, Both = Level | Charging }

// HID Usage Tables, Generic Device Controls / Digitizers and Battery System (0x85).
// Neither an AC supply nor an attached USB cable establishes that a cell is charging.
internal static class HidBattery
{
    internal static BatteryFields Missing(IEnumerable<Reading> primary, Guid container)
    {
        if (container == Guid.Empty) return BatteryFields.None;
        var matches = primary.Where(r => r.ContainerId == container).Take(2).ToArray();
        if (matches.Length > 1) return BatteryFields.None;
        var device = matches.FirstOrDefault();
        return (device?.Percent == null ? BatteryFields.Level : BatteryFields.None)
            | (device?.IsCharging == null ? BatteryFields.Charging : BatteryFields.None);
    }

    private static T? Unique<T>(IEnumerable<T?> values) where T : struct
    {
        var known = values.Where(v => v.HasValue).Distinct().Take(2).ToArray();
        return known.Length == 1 ? known[0] : null;
    }

    internal static (int? Percent, bool? Charging) Decode(IEnumerable<HidBatteryField> fields)
    {
        var valid = fields.Where(f => f.Value is >= 0 && f.Value >= f.Min && f.Value <= f.Max).ToArray();
        var system = valid.Where(f => f.Page == 0x85).ToArray();
        if (system.Any(f => f.Usage == 0xD1 && f.Value == 0)) return (null, null);

        var charging = Unique(system.Select(f => f.Usage switch
        {
            0x44 when f.Value is 0 or 1 => (bool?)(f.Value == 1),
            0x45 when f.Value == 1 => false,
            _ => null
        }));

        // RelativeStateOfCharge is a percentage. AbsoluteStateOfCharge is relative
        // to design capacity, so it is deliberately not a substitute.
        var relative = system.Where(f => f.Usage == 0x64 && f.Value <= 100).ToArray();
        if (relative.Length != 0) return (Unique(relative.Select(f => f.Value)), charging);

        // Never divide measurements from different battery collections.
        var ratios = new List<int?>();
        foreach (var link in system.GroupBy(f => f.Link))
        {
            int? Field(ushort usage) => Unique(link.Where(f => f.Usage == usage).Select(f => f.Value));
            if (Field(0x66) is not int remaining) continue;
            var mode = Field(0x2C);
            if (mode == 2 && remaining <= 100) ratios.Add(remaining);
            else if (mode is (null or 0 or 1) && Field(0x67) is int full && full > 0 && remaining <= full)
                ratios.Add((int)Math.Round(100d * remaining / full, MidpointRounding.AwayFromZero));
        }
        if (ratios.Count != 0) return (Unique(ratios), charging);

        var strength = valid.Where(f => (f.Page, f.Usage) is (0x06, 0x20) or (0x0D, 0x3B))
            .Where(f => f.Min >= 0 && f.Max > f.Min)
            .Select(f => (int?)Math.Round(100d * (f.Value!.Value - f.Min) / (f.Max - f.Min),
                MidpointRounding.AwayFromZero));
        return (Unique(strength), charging);
    }

    // Recompute on the unmodified snapshots so loss of a HID signal removes only
    // its contribution. Never bind by product name, VID/PID or enumeration order.
    internal static IEnumerable<Reading> Merge(IEnumerable<Reading> source, IReadOnlyList<Reading> hid)
    {
        if (hid.Count == 0) return source;
        var rows = source.ToList();
        var targets = rows.Index().ToLookup(row => row.Item.ContainerId);
        foreach (var group in hid.GroupBy(d => d.ContainerId))
        {
            if (group.Key == Guid.Empty) continue;
            var candidates = targets[group.Key];
            if (candidates.Count() > 1) continue;
            var percent = Unique(group.Select(r => r.Percent is >= 0 and <= 100 ? r.Percent : null));
            var charging = Unique(group.Select(r => r.IsCharging));
            if (candidates.Any())
            {
                var (index, device) = candidates.Single();
                rows[index] = device.Supplement(percent, charging, "HID");
            }
            else if (percent.HasValue && !group.Any(d => d.Traits.HasFlag(DeviceTraits.Bluetooth)))
            {
                // Bluetooth identity and connectivity always belong to the AEP watcher.
                var row = group.First(r => r.Percent == percent);
                rows.Add(row with { Percent = percent, IsCharging = charging, Status = Status(charging) });
            }
        }
        return rows;
    }

    internal static string Status(bool? charging) => charging switch
    {
        true => "충전 중",
        false => "충전 안 함",
        _ => "잔량 확인"
    };
}
