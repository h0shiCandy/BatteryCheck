using System.Reflection;
using System.Runtime.InteropServices;
using static BatteryCheck.OpenVrScan.Signal;

namespace BatteryCheck;

internal static class OpenVrChecks
{
    internal static void Run()
    {
        static void Check(bool ok, string scenario)
        {
            if (!ok) throw new InvalidOperationException($"OpenVR self-test failed: {scenario}");
        }

        var imports = typeof(OpenVrScan).Assembly.GetCustomAttribute<DefaultDllImportSearchPathsAttribute>();
        Check(imports?.Paths == DllImportSearchPath.System32, "system DLL search scope");

        const string standard = @"C:\Program Files (x86)\Steam\steamapps\common\SteamVR";
        const string secondary = @"E:\SteamLibrary\steamapps\common\SteamVR";
        const string server = @"\bin\win64\vrserver.exe";
        string arch = Environment.Is64BitProcess ? "win64" : "win32";
        Check(OpenVrScan.MatchInstallation(standard, []) is null &&
              OpenVrScan.MatchInstallation(standard, [secondary + server]) is null,
            "default installation requires its running server");
        Check(OpenVrScan.MatchInstallation(standard, [standard + server]) is { Index: 0 } primary &&
              primary.Library == Path.Combine(standard, "bin", arch, "openvr_api.dll"), "matching default server");
        Check(OpenVrScan.MatchInstallation(secondary.Replace('\\', '/') + "/", [null, standard + server,
                  secondary.ToLowerInvariant() + server]) is { Index: 2 } selected &&
              selected.Library == Path.Combine(secondary.ToLowerInvariant(), "bin", arch, "openvr_api.dll"),
            "secondary library selects the matching server, ignoring unrelated processes");
        Check(OpenVrScan.MatchInstallation(secondary, [standard + server, secondary + server + ".bak"]) is null,
            "wrong installation or executable");
        foreach (var invalid in new[] { @"\\host\share", @"//host/share", @"\\?\C:\Steam", @"C:Steam",
                     @"Steam", @"C:\Steam\..\Steam", @"C:\Steam:other", @"C:\Steam" + '\0' })
        {
            var root = invalid + @"\steamapps\common\SteamVR";
            Check(OpenVrScan.MatchInstallation(root, [root.Replace('/', '\\') + server]) is null,
                "disallowed installation path");
        }
        using (var valid = new MemoryStream("""{"runtime":[]}"""u8.ToArray()))
        using (var settings = OpenVrScan.ParseSettings(valid))
            Check(settings?.RootElement.GetProperty("runtime").GetArrayLength() == 0, "bounded settings");
        using (var oversized = new MemoryStream(new byte[1024 * 1024 + 1]))
            Check(OpenVrScan.ParseSettings(oversized) is null && oversized.Position == 0, "skip oversized settings");

        var first = new OpenVrScan.Device(1, 2, 0, "Controller", "test-serial-A", true, 0f, false);
        var second = first with { Index = 2, Serial = "test-serial-B", Fraction = 0.375f, Charging = true };
        var pair = OpenVrScan.Map([first, second]);
        Check(pair.Count == 2 && pair[0].Id != pair[1].Id && pair[0].Name != pair[1].Name, "same-model controllers");
        Check(pair[0] is { Percent: 0, Status: "배터리 사용 중", DefaultVisible: true }, "actual zero");
        Check(pair[1] is { Percent: 38, Status: "충전 중" }, "charging and rounding");
        var swapped = OpenVrScan.Map([second with { Index = 7 }, first with { Index = 9 }]);
        Check(swapped.SequenceEqual(pair.Reverse()), "serial-based identity and names after reordering");

        static Reading One(OpenVrScan.Device device) => OpenVrScan.Map([device]).Single();
        var left = One(first with { Role = 1, Fraction = 1f, Charging = null, ProvidesBattery = null });
        Check(left is { Name: "Controller 왼쪽", Percent: 100, Status: "잔량 확인" } && left.Id == pair[0].Id,
            "role change and missing optional properties");
        var headset = One(first with { Type = 1, Model = "", ProvidesBattery = false });
        Check(headset is { Name: "VR 헤드셋", Percent: null, Status: "배터리 정보 미지원", DefaultVisible: false },
            "unsupported battery takes precedence over zero");
        var tracker = first with { Type = 3, Model = "Tracker " + first.Serial };
        foreach (float? invalid in new float?[] { null, -0.1f, 1.1f, float.NaN, float.PositiveInfinity })
        {
            var unknown = One(tracker with { Fraction = invalid });
            Check(unknown is { Name: "VR 트래커", Percent: null, Status: "배터리 잔량 미확인" }
                && !unknown.Id.Contains(first.Serial, StringComparison.OrdinalIgnoreCase), "unknown reading and serial privacy");
        }
        Check(OpenVrScan.Map([first with { Type = 4 }]).Count == 0, "tracking base excluded");

        // Windows VREvent_t fixture, property changed -> battery percentage.
        var bytes = new byte[64];
        bytes[0] = 111;
        BitConverter.TryWriteBytes(bytes.AsSpan(24), 1012);
        var change = MemoryMarshal.Read<OpenVrScan.NativeEvent>(bytes);
        Check(Marshal.SizeOf<OpenVrScan.NativeEvent>() == 64 &&
              OpenVrScan.Classify(change.Type, change.ChangedProperty) == Refresh, "battery event layout");
        Check(new uint[] { 100, 101, 102, 108, 112, 113 }.All(t => OpenVrScan.Classify(t, 0) == Refresh) &&
              OpenVrScan.Classify(111, 1011) == Refresh, "device, role, wireless and charge events");
        Check(OpenVrScan.Classify(111, 999) == Ignore && OpenVrScan.Classify(200, 1012) == Ignore &&
              OpenVrScan.Classify(701, 0) == Ignore, "irrelevant property, button and other process quit ignored");
        Check(OpenVrScan.Classify(700, 0) == Quit && OpenVrScan.Classify(704, 0) == Disconnect &&
              OpenVrScan.Classify(705, 0) == Disconnect, "quit acknowledgement only on runtime quit");
    }
}
