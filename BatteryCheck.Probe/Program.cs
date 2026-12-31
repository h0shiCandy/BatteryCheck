using System.Text;
using BatteryCheck;

Console.OutputEncoding = Encoding.UTF8;
if (args.Contains("--self-test"))
{
    OpenVrChecks.Run();
    foreach (var (text, expected) in new (string, int?)[]
    {
        ("<script>window.__SOC=93;</script>", 93), ("window.__SOC = 0;", 0),
        ("window.__SOC=100;</script>", 100), ("window.__SOC=101;", null),
        ("window.__SOC=25+10;", null), ("window.__SOC=undefined;", null),
        ("<script>window.__SOC='75';</script>", 75), ("Battery low at 15%", null),
        ("""{"battery":{"percentage":68}}""", 68), ("""{"voltage":4.12}""", null),
        ("<label>배터리 잔량</label> 42%", 42)
    })
        if (NareTracker.ParseBattery(text) != expected) throw new InvalidOperationException("Nare SOC test failed");
    if (!NareTracker.IsLocalHost("nareface.local") || !NareTracker.IsLocalHost("192.168.0.70") ||
        NareTracker.IsLocalHost("nareface.local/face") || NareTracker.IsLocalHost("8.8.8.8") ||
        NareTracker.IsLocalHost("localhost") || NareTracker.IsLocalHost("127.0.0.1"))
        throw new InvalidOperationException("Nare host test failed");
    Console.WriteLine("OpenVR / Nare battery & address checks passed.");
    var key = BluetoothManager.AddressKey("01:ab:23:cd:45:ef");
    if (key == null || key != BluetoothManager.AddressKey("01-AB-23-CD-45-EF") ||
        BluetoothManager.AddressKey("00:00:00:00:00:00") != null || BluetoothManager.AddressKey("unavailable") != null)
        throw new InvalidOperationException("Bluetooth address normalization failed");
    var mouse = new BluetoothManager.Device("bt1", "Mouse", false, false) { AddressKey = key };
    var paired = BluetoothManager.Consolidate([
        mouse, mouse with { Key = "bt2", Connected = true },
        mouse with { Key = "bt3", AddressKey = null }, mouse with { Key = "bt4", AddressKey = null },
        mouse with { Key = "ble1", LowEnergy = true }, mouse with { Key = "ble2", LowEnergy = true, Connected = true }
    ], ["ble1"]);
    if (paired.Length != 4 || paired.Select(d => d.DisplayName).Distinct().Count() != 4 ||
        !paired.Any(d => d is { Key: "bt2", Connected: true }) || !paired.Any(d => d is { Key: "ble1", Connected: true }))
        throw new InvalidOperationException("Bluetooth independent identities and connection state failed");
    if (BluetoothVersion.CoreVersion(0) != null || BluetoothVersion.CoreVersion(12) != "5.3" ||
        BluetoothVersion.CoreVersion(255) != null)
        throw new InvalidOperationException("Bluetooth version mapping failed");
    Console.WriteLine("Bluetooth deduplication, session identity and version checks passed.");
    MonitorChecks.Run();
    HidBatteryChecks.Run();
    return;
}
Console.WriteLine(DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz"));
if (args.Contains("--hid-battery"))
{
    var catalog = await HidBatterySource.DiscoverAsync(detectVr: true);
    var candidates = await HidBatterySource.CandidatesAsync(catalog, CancellationToken.None);
    Console.WriteLine($"HID collections: {catalog.Length}, standard battery collections: {candidates.Length}.");
    foreach (var item in catalog.Where(c => c is { Page: 1, Usage: 5 } || candidates.Contains(c)))
    {
        var fields = await HidBatterySource.FieldsAsync(item, !candidates.Contains(item), CancellationToken.None);
        var (level, charging) = HidBattery.Decode(fields);
        var usages = string.Join(" ", fields.Select(f => $"{f.Page:X2}:{f.Usage:X2}"));
        Console.WriteLine($"{item.Vendor:X4}:{item.Product:X4} | fields [{usages}] | level {level?.ToString() ?? "-"} | charging {charging?.ToString() ?? "-"}");
    }
    var known = HidBatterySource.Identify(Hid.Enumerate(knownOnly: true), catalog)
        .Where(d => ReceiverQueries.IsA20(d) || ReceiverQueries.IsVxe(d)).ToArray();
    Console.WriteLine($"Receiver containers matched: {known.Count(d => d.ContainerId != Guid.Empty)}/{known.Length}.");
    return;
}
if (args.Contains("--openvr"))
    Console.WriteLine("OpenVR | " + OpenVrScan.CheckRuntime());
if (args.Contains("--interfaces"))
{
    foreach (var d in Hid.Enumerate().OrderBy(d => d.Interface))
        Console.WriteLine($"{d.Interface,-35} {d.Caps.Page:X4}:{d.Caps.Usage:X4} in/out/feature {d.Caps.InputBytes}/{d.Caps.OutputBytes}/{d.Caps.FeatureBytes} {d.Manufacturer} {d.Product}");
}
foreach (var row in await BatteryScanner.ScanAsync(enableNarePolling: args.Contains("--nare")))
{
    string battery = row.Percent is int value ? $"{value}%" : "—";
    Console.WriteLine($"{row.Name} | {row.Connection} | {battery} | {row.Status}");
}

if (args.Contains("--watchman") && !BatteryScanner.SteamVrRunning())
{
    // A short passive check, never send a report or start SteamVR. Only test
    // whether a receiver is delivering reports, do not record input payloads.
    var receivers = Hid.Enumerate().Where(d => d.Is("VID_28DE&PID_2101") &&
        d.Caps is { Page: 0xFF00, Usage: 1, InputBytes: 59 }).ToList();
    var signals = await Task.WhenAll(receivers.Select(CheckSignal));
    for (var i = 0; i < signals.Length; ++i)
        Console.WriteLine($"Watchman {i + 1} | {signals[i]}");
}

static async Task<string> CheckSignal(HidEndpoint device)
{
    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
    try
    {
        using var file = new FileStream(device.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1, true);
        int n = await file.ReadAsync(new byte[device.Caps.InputBytes], timeout.Token);
        return n > 0 ? "데이터 수신 · 배터리 값 별도 확인 필요" : "수신 종료";
    }
    catch (OperationCanceledException) { return "5초 동안 수신 데이터 없음"; }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
    {
        return $"조회 실패 (0x{e.HResult:X8})";
    }
}
