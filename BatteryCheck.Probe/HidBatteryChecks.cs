using BatteryCheck;

internal static class HidBatteryChecks
{
    private static HidBatteryField Field(ushort usage, int? value, int max = 100) =>
        new(0x85, usage, 0, max, value, true, 1, 1);

    private static void Expect(int? level, bool? charging, params HidBatteryField[] fields)
    {
        var actual = HidBattery.Decode(fields);
        if (actual != (level, charging))
            throw new InvalidOperationException($"HID {fields[0]} expected {(level, charging)}, got {actual}");
    }

    internal static void Run()
    {
        var strength = Field(0x20, 0) with { Page = 0x06, Feature = false };
        var remaining = Field(0x66, 300, 1000);
        var full = Field(0x67, 500, 1000);
        var charging = Field(0x44, 1, 1);
        Expect(0, null, strength);
        Expect(72, null, strength with { Value = 72 });
        Expect(50, null, strength with { Value = 130, Min = 10, Max = 250 });
        Expect(null, null, strength with { Max = 0 });
        Expect(null, null, strength with { Value = 101 });
        Expect(null, null, Field(0x45, 0, 1));
        Expect(null, null, charging, Field(0x45, 1, 1));
        Expect(null, false, charging with { Value = 0 });
        Expect(null, null, Field(0xD0, 1, 1), Field(0x1D, 1, 1));
        Expect(100, true, Field(0x64, 100), charging);
        Expect(null, true, charging);
        Expect(null, false, Field(0x45, 1, 1));
        Expect(null, null, Field(0x64, null), Field(0x44, null, 1));
        Expect(null, null, Field(0x64, 101), Field(0x44, 2, 1));
        Expect(null, null, Field(0xD1, 0, 1), Field(0x64, 51), charging);
        Expect(60, null, remaining, full);
        Expect(null, null, remaining, full with { Link = 2 });
        Expect(null, null, remaining, full with { Value = 0 });
        Expect(45, null, Field(0x2C, 2, 3), Field(0x66, 45));
        Expect(null, null, Field(0x2C, 3, 3), Field(0x66, 1, 1));

        var pad = new Reading("Controller", "Bluetooth", 0, "Windows 보고값")
        {
            Kind = "bluetooth", Id = "bluetooth:pad", Traits = DeviceTraits.Bluetooth | DeviceTraits.Gamepad,
            ContainerId = Guid.NewGuid()
        };
        var hid = new Reading("Generic HID", "HID", 68, "충전 중")
        {
            Kind = "hid-battery", Id = "hid:pad", Traits = pad.Traits, IsCharging = true,
            ContainerId = pad.ContainerId
        };
        var merged = HidBattery.Merge([pad], [hid]).Single();
        if (HidBattery.Missing([pad], pad.ContainerId) != BatteryFields.Charging ||
            HidBattery.Missing([merged], pad.ContainerId) != BatteryFields.None ||
            HidBattery.Missing([pad with { Percent = null, IsCharging = false }], pad.ContainerId) != BatteryFields.Level ||
            !HidBatteryReader.Needed(0x85, 0x44, BatteryFields.Charging) ||
            HidBatteryReader.Needed(0x06, 0x20, BatteryFields.Charging) ||
            HidBatteryReader.Needed(0x85, 0x44, BatteryFields.Level))
            throw new InvalidOperationException("HID must request only missing fields");
        if (merged.Id != pad.Id || merged.Name != pad.Name || merged.Percent != 0 || merged.IsCharging != true)
            throw new InvalidOperationException("HID charging must preserve device identity and native 0%");
        if (HidBattery.Merge([pad with { Percent = null, IsCharging = false }], [hid]).Single()
            is not { Percent: 68, IsCharging: false })
            throw new InvalidOperationException("HID level must preserve an explicit noncharging state");

        var usb = hid with { Traits = DeviceTraits.Usb };
        if (HidBattery.Merge([], [hid]).Any() || HidBattery.Merge([], [usb with { Percent = null }]).Any() ||
            HidBattery.Merge([], [usb]).Single().Percent != 68)
            throw new InvalidOperationException("HID standalone visibility");
        if (HidBattery.Merge([pad, pad with { Id = "bluetooth:other" }], [hid]).Any(r => r.IsCharging != null) ||
            HidBattery.Merge([pad with { ContainerId = Guid.Empty }], [hid with { ContainerId = Guid.Empty }])
                .Single().IsCharging != null)
            throw new InvalidOperationException("HID ambiguous or missing container identity");

        IReadOnlyList<Reading> rows = [];
        var feed = new MonitorFeed(false, (snapshot, _) => rows = snapshot);
        feed.Set("bluetooth", [pad]);
        feed.Set("hid", [hid with { Percent = null }]);
        if (feed.PrimarySnapshot().Single().IsCharging != null)
            throw new InvalidOperationException("HID supplement prevented the next charging poll");
        if (rows.Single() is not { Percent: 0, IsCharging: true })
            throw new InvalidOperationException("HID charging-only update missed");
        feed.Set("hid", []);
        if (rows.Single() != pad) throw new InvalidOperationException("Stale HID charge after report loss");
        feed.Set("hid", [hid]);
        feed.Set("bluetooth", []);
        if (rows.Count != 0) throw new InvalidOperationException("Stale HID device after Bluetooth disconnect");
        feed.Set("pads", [], [new(pad.ContainerId, 37, null)]);
        feed.Set("bluetooth", [pad with { Percent = null }]);
        if (rows.Single() is not { Percent: 37, IsCharging: true })
            throw new InvalidOperationException("Missing mixed controller/HID report");
        feed.Set("pads", [], [new(pad.ContainerId, 37, false)]);
        if (rows.Single() is not { Percent: 37, IsCharging: false })
            throw new InvalidOperationException("HID overwrote an explicit controller state");
        feed.Set("bluetooth", [pad]);
        feed.Set("pads", [], [new(pad.ContainerId, null, true)]);
        feed.Remove("hid");
        if (rows.Single() is not { Percent: 0, IsCharging: true })
            throw new InvalidOperationException("Controller-only charge state lost native 0%");
        if (BluetoothScan.WindowsCharging((byte)1, null) != true ||
            BluetoothScan.WindowsCharging((byte)0, null) != false ||
            BluetoothScan.WindowsCharging((byte)2, null) != null ||
            BluetoothScan.WindowsCharging(null, (byte)151) != true)
            throw new InvalidOperationException("Bluetooth charge state and unknown sentinel");
        Console.WriteLine("HID battery decoding, independent fields, identity and disconnect passed.");
    }
}
