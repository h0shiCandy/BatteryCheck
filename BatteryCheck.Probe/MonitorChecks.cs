using BatteryCheck;
using System.Net;
using System.Text.Json;
using Windows.System.Power;

internal static class MonitorChecks
{
    internal static void Run()
    {
        var events = new List<(IReadOnlyList<Reading> Rows, bool Ready)>();
        var feed = new MonitorFeed(false, (rows, ready) => events.Add((rows, ready)));
        var headset = new Reading("Headset", "USB", 55, "사용 중");
        var mouse = new Reading("Mouse", "USB", 100, "충전 중");
        var pad = new Reading("Controller", "LE", 0, "연결됨");
        var tracker = new Reading("Tracker", "LE", 72, "연결됨") { Traits = DeviceTraits.Vr };
        feed.Expect("headset");
        feed.Expect("mouse");
        feed.Set("usb", []);
        feed.Set("network", []);
        feed.Set("pads", []);
        feed.Set("bluetooth", [pad, tracker]);
        feed.Set("headset", [headset]);
        if (events.Any(e => e.Ready)) throw new InvalidOperationException("Premature ready signal");
        feed.Set("mouse", [mouse]);
        if (events[^1] is not { Ready: true, Rows.Count: 3 } || events[^1].Rows.Contains(tracker))
            throw new InvalidOperationException("Missing initial device or VR filter");
        var count = events.Count;
        feed.Set("headset", [headset with { }]);
        feed.Set("bluetooth", [pad]);
        feed.EndStartup();
        if (events.Count != count) throw new InvalidOperationException("Redundant widget redraw");
        var changed = headset with { Percent = 54 };
        feed.Set("headset", [changed]);
        if (events.Count != count + 1 || !events[^1].Rows.ToHashSet().SetEquals([mouse, changed, pad]))
            throw new InvalidOperationException("Incremental update lost other sources");
        feed.Set("bluetooth", []);
        feed.Remove("mouse");
        if (events[^1].Rows.Single() != changed) throw new InvalidOperationException("Disconnect cleanup");
        feed.Expect("mouse");
        feed.Set("mouse", [mouse]);
        if (!events[^1].Ready || events[^1].Rows.Count != 2) throw new InvalidOperationException("Reconnection");
        var slow = new MonitorFeed(true, (rows, ready) => events.Add((rows, ready)));
        slow.EndStartup();
        if (events[^1] is not { Ready: true, Rows.Count: 0 }) throw new InvalidOperationException("Startup deadline");
        slow.Set("vr", [tracker]);
        if (!events[^1].Ready || events[^1].Rows.Single() != tracker)
            throw new InvalidOperationException("Late device");
        CheckNare();
        Console.WriteLine("Continuous monitoring, independent updates, disconnection and recovery passed.");
        CheckUsbGamepad();
        CheckGamepadBatteries();
    }

    private static void CheckNare()
    {
        foreach (bool enabled in new[] { false, true })
        {
            bool ready = false;
            var feed = new MonitorFeed(true, (_, complete) => ready = complete);
            if (enabled) feed.Expect("nare");
            foreach (var source in new[] { "usb", "network", "pads", "bluetooth", "vr" }) feed.Set(source, []);
            if (ready == enabled) throw new InvalidOperationException("Only wait for Nare when enabled");
            if (enabled) feed.Set("nare", []);
            if (!ready) throw new InvalidOperationException("VR startup readiness");
        }

        static string? Host(string face, string left, string right) =>
            NareTracker.ConfiguredHost(JsonSerializer.SerializeToElement(new
            {
                LastOpenedFaceCamera = face, LastOpenedLeftCamera = left, LastOpenedRightCamera = right
            }));
        const string root = "http://nareface.local";
        if (Host(root + "/face", root + "/left", root + "/right") != "nareface.local" ||
            Host(root + "/face", "http://other.local/left", root + "/right") != null ||
            Host("http://user@nareface.local/face", root + "/left", root + "/right") != null ||
            Host(root + ":8080/face", root + "/left", root + "/right") != null ||
            Host(root + "/video", root + "/left", root + "/right") != null)
            throw new InvalidOperationException("Nare camera configuration validation");

        bool Peer(string text) => NareTracker.IsLocalPeer(IPAddress.Parse(text),
            [(IPAddress.Parse("192.168.10.5"), 25), (IPAddress.Parse("10.0.1.2"), 24)]);
        if (!Peer("192.168.10.33") || !Peer("10.0.1.3") || Peer("192.168.10.5") || Peer("192.168.10.0") ||
            Peer("192.168.10.127") || Peer("192.168.10.128") || Peer("10.0.2.8") || Peer("8.8.8.8") || Peer("::1"))
            throw new InvalidOperationException("Nare local IPv4 subnet and host restrictions");
        if (NareTracker.IsLocalPeer(IPAddress.Parse("192.168.10.127"),
            [(IPAddress.Parse("192.168.10.22"), 24), (IPAddress.Parse("192.168.10.5"), 25)]))
            throw new InvalidOperationException("Broadcast on an overlapping subnet");
        Console.WriteLine("Nare opt-in readiness, camera configuration and local subnet checks passed.");
    }

    private static void CheckUsbGamepad()
    {
        var descriptor = new HidCollection("test", @"HID\VID_045E&PID_028E&IG_01\slot",
            "USB Controller", Guid.NewGuid(), 1, 5, 0x045E, 0x028E);
        foreach (var index in new[] { "00", "01", "02", "0A" })
            if (!HidBatterySource.IsXInputGamepad(descriptor with { Instance = $@"HID\VID_1234&PID_5678&IG_{index}\slot" }))
                throw new InvalidOperationException("XInput interface index must not be fixed");
        if (HidBatterySource.IsXInputGamepad(descriptor with { Usage = 2 }) ||
            HidBatterySource.IsXInputGamepad(descriptor with { Instance = @"HID\VID_045E&PID_028E\slot" }))
            throw new InvalidOperationException("Unrelated HID class selected as XInput");
        var slot = new Reading("게임패드 1", "XInput", null, "유선으로 인식")
        {
            Id = "xinput:0", Traits = DeviceTraits.Gamepad | DeviceTraits.Wired
        };
        var usb = BatteryScanner.DescribeControllers([slot], descriptor).Single();
        if (usb is not { Id: "xinput:0", Percent: null, Status: "USB 감지 · 잔량 미제공" } ||
            usb.Traits != (DeviceTraits.Gamepad | DeviceTraits.Usb) || usb.ContainerId != descriptor.ContainerId ||
            BatteryScanner.DescribeControllers([slot, slot with { Id = "xinput:1" }], descriptor).First() != slot ||
            BatteryScanner.DescribeControllers([slot], null).Single() != slot)
            throw new InvalidOperationException("Ambiguous USB gamepad or incorrect battery status");
        Console.WriteLine("USB gamepad discovery, slot identity and missing battery handling passed.");
    }

    private static void CheckGamepadBatteries()
    {
        const BatteryStatus onBattery = BatteryStatus.Discharging;
        if (GamingInput.Percentage(true, onBattery, 100, 1000) != 10 ||
            GamingInput.Percentage(true, onBattery, 0, 1000) != 0 ||
            GamingInput.Percentage(true, BatteryStatus.Charging, 1000, 1000) != 100 ||
            GamingInput.Percentage(false, onBattery, 1000, 1000) != null ||
            GamingInput.Percentage(true, BatteryStatus.NotPresent, 1, 1) != null ||
            GamingInput.Percentage(true, onBattery, null, 1) != null ||
            GamingInput.Percentage(true, onBattery, 1, null) != null ||
            GamingInput.Percentage(true, onBattery, 0, 0) != null ||
            GamingInput.Percentage(true, onBattery, -1, 100) != null ||
            GamingInput.Percentage(true, onBattery, 101, 100) != null)
            throw new InvalidOperationException("Gamepad battery report validation");

        var pad = new Reading("Xbox Wireless Controller", "Bluetooth", null, "배터리 정보 없음")
        {
            Id = "bluetooth:one", Kind = "bluetooth", ContainerId = Guid.NewGuid(),
            Traits = DeviceTraits.Bluetooth | DeviceTraits.Gamepad, DefaultVisible = true
        };
        var other = pad with { Id = "bluetooth:two", ContainerId = Guid.NewGuid() };
        var report = new GamepadBattery(pad.ContainerId, 10, false);
        var model = new GamingInput.Model(0x045e, 0x02e0);
        var sample = new GamingInput.Sample(model, 10, false);
        var hid = (model, pad.ContainerId);
        if (GamingInput.Match([sample], [hid, hid]).Single() != report ||
            GamingInput.Match([sample], [hid, (model, other.ContainerId)]).Length != 0 ||
            GamingInput.Match([sample, sample with { Percent = null }], [hid]).Length != 0 ||
            GamingInput.Match([sample], [(new(0x045e, 0x028e), other.ContainerId)]).Length != 0)
            throw new InvalidOperationException("Ambiguous wireless controller hardware match");
        var native = pad with { Percent = 0, Status = "배터리 서비스", IsCharging = false };
        var unknown = pad with { ContainerId = Guid.Empty };
        if (GamingInput.Merge([native], [report]).Single() != native ||
            GamingInput.Merge([pad, other with { ContainerId = pad.ContainerId }], [report]).Any(r => r.Percent != null) ||
            GamingInput.Merge([pad], [report, report with { Percent = 90 }]).Single() != pad ||
            GamingInput.Merge([unknown], [new(Guid.Empty, 85, false)]).Single() != unknown)
            throw new InvalidOperationException("Gamepad matching replaced a native value or used an empty ID");

        IReadOnlyList<Reading> current = [];
        var feed = new MonitorFeed(false, (rows, _) => current = rows);
        feed.Set("pads", [], [report]);
        if (current.Count != 0) throw new InvalidOperationException("Standalone gamepad duplicate");
        feed.Set("bluetooth", [pad, other]);
        if (current.Count != 2 || !current.Contains(other) || current.Single(r => r.Id == pad.Id).Percent != 10)
            throw new InvalidOperationException("Same-name Bluetooth gamepad match");
        feed.Set("pads", []);
        if (!current.Contains(pad)) throw new InvalidOperationException("Stale gamepad battery after report loss");
        feed.Set("pads", [], [report with { Percent = 11, Charging = true }]);
        if (current.Single(r => r.Id == pad.Id) is not { Percent: 11, Status: "충전 중" })
            throw new InvalidOperationException("Late gamepad charging report");
        feed.Set("bluetooth", [other]);
        if (current.Single() != other) throw new InvalidOperationException("Disconnected gamepad retained");
        Console.WriteLine("Gamepad battery validation, Bluetooth identity, charging and disconnect passed.");
    }
}
