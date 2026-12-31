using System.Diagnostics;
using System.Runtime.InteropServices;

namespace BatteryCheck;

public static class BatteryScanner
{
    public static async Task<IReadOnlyList<Reading>> ScanAsync(bool detectVr = true, bool enableNarePolling = false)
    {
        var bluetooth = BluetoothScan.QueryAsync(detectVr);
        var gamepads = GamingInput.ReadAsync(initialize: true);
        var discovery = HidBatterySource.DiscoverAsync(detectVr);
        var network = NetworkDevices.QueryAsync();
        var nare = detectVr && enableNarePolling ? NareTracker.QueryAsync() : null;
        var results = new List<Reading>();
        int watchman = 0;
        var catalog = await discovery;
        var usbGamepad = HidBatterySource.UsbGamepadAsync(catalog);
        var standard = HidBatterySource.CandidatesAsync(catalog, CancellationToken.None);
        try
        {
            var hid = HidBatterySource.Identify(Hid.Enumerate(detectVr), catalog);
            var receivers = hid.Where(d => ReceiverQueries.IsA20(d) || ReceiverQueries.IsVxe(d));
            results.AddRange(await Task.WhenAll(receivers.Select(ReceiverQueries.QueryAsync)));
            if (detectVr) watchman = hid.Count(d => d.Is("VID_28DE&PID_2101"));
            results.AddRange(UsbDevices(hid));
        }
        catch (IOException)
        {
            results.Add(new("USB", "HID", null, "장치 열거 실패") { Traits = DeviceTraits.Usb });
        }
        if (nare is not null && await nare is { } tracker) results.Add(tracker);
        if (detectVr) results.AddRange(OpenVrScan.Query(watchman));
        results.AddRange(await bluetooth);
        results.AddRange(await network);
        results.AddRange(Controllers(await usbGamepad));
        var primary = GamingInput.Merge(results, await gamepads).ToArray();
        var extra = await HidBatterySource.QueryAsync(await standard, primary, CancellationToken.None);
        var merged = HidBattery.Merge(primary, extra);
        return merged.Where(r => detectVr || !r.Traits.HasFlag(DeviceTraits.Vr))
            .DistinctBy(r => r.Id).OrderByDescending(r => r.DefaultVisible).ToArray();
    }

    internal static IEnumerable<Reading> UsbDevices(IReadOnlyList<HidEndpoint> hid)
    {
        if (hid.FirstOrDefault(d => d.Is("VID_41E4&PID_2116")) is { } keyboard)
            yield return new("MCHOSE Ace68-II", "USB", null, "배터리 정보 없음")
                { Traits = DeviceTraits.Usb | DeviceTraits.Wired, ContainerId = keyboard.ContainerId };
        if (hid.FirstOrDefault(d => d.Is("VID_4132&PID_2107")) is { } input)
            yield return new("USB 입력 장치", "4132:2107", null, "무선 여부 및 잔량 미확인")
                { Traits = DeviceTraits.Usb, ContainerId = input.ContainerId };
    }

    internal static IReadOnlyList<Reading> Controllers(HidCollection? usbGamepad) =>
        DescribeControllers(Gamepads().ToArray(), usbGamepad);

    // A receiver and a cable can both present as BATTERY_TYPE_WIRED. The host
    // can verify USB, but this alone identifies neither a cable nor a radio.
    internal static Reading[] DescribeControllers(Reading[] pads, HidCollection? usbGamepad)
    {
        if (pads.Length != 1 || usbGamepad == null || !pads[0].Traits.HasFlag(DeviceTraits.Wired)) return pads;
        return [pads[0] with
        {
            Connection = "XInput · USB", Status = "USB 감지 · 잔량 미제공",
            Traits = DeviceTraits.Gamepad | DeviceTraits.Usb, ContainerId = usbGamepad.ContainerId
        }];
    }

    internal static bool SteamVrRunning()
    {
        var servers = Process.GetProcessesByName("vrserver");
        foreach (var server in servers) server.Dispose();
        return servers.Length != 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BatteryInfo { internal byte Type, Level; }

    [DllImport("xinput1_4.dll")]
    private static extern uint XInputGetBatteryInformation(uint index, byte deviceType, out BatteryInfo battery);

    private static IEnumerable<Reading> Gamepads()
    {
        for (uint i = 0; i < 4; i++)
        {
            uint error = XInputGetBatteryInformation(i, 0, out var info);
            if (error == 1167 || (error == 0 && info.Type == 0)) continue;
            var status = error != 0 ? $"조회 오류 {error}" : info.Type switch
            {
                1 => "유선으로 인식",
                2 or 3 => info.Level switch { 0 => "방전", 1 => "낮음", 2 => "보통", 3 => "충분", _ => "단계 확인 불가" },
                _ => "배터리 유형 미확인"
            };
            yield return new($"게임패드 {i + 1}", "XInput", null, status)
            {
                Id = $"xinput:{i}", Kind = "gamepad", DefaultVisible = error == 0 && info.Type is 2 or 3,
                Traits = error == 0 && info.Type == 1 ? DeviceTraits.Gamepad | DeviceTraits.Wired : DeviceTraits.Gamepad
            };
        }
    }
}
