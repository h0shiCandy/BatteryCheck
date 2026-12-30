using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace BatteryCheck;

internal static partial class OpenVrScan
{
    // OpenVR has process-wide init/shutdown state. Never let one scan unload another's table.
    private static readonly Lock Session = new();
    private static Runtime? active;
    private const int Background = 3; // VRApplication_Background never starts or keeps SteamVR alive.
    private const int NoServer = 121;
    private const string SystemVersion = "IVRSystem_023";
    private const string Offline = "SteamVR 꺼짐 · VR 장치 잔량 미확인";

    internal static IReadOnlyList<Reading> Query(int receiverCount)
    {
        var rows = new List<Reading>();
        return WithStatus(rows, receiverCount, Read(rows, probe: false));
    }

    private static IReadOnlyList<Reading> WithStatus(List<Reading> rows, int receiverCount, string status)
    {
        if (receiverCount > 0 || (rows.Count == 0 && status != Offline))
        {
            var receiver = receiverCount > 0;
            rows.Add(new(receiver ? $"Valve Watchman × {receiverCount}" : "SteamVR",
                receiver ? "USB 무선 수신기" : "OpenVR", null, status)
            {
                Id = receiver ? "vr:watchman" : "vr:runtime", Kind = "vr", DefaultVisible = false,
                Traits = receiver ? DeviceTraits.Vr | DeviceTraits.Usb | DeviceTraits.Radio24 : DeviceTraits.Vr
            });
        }
        return rows;
    }

    // Explicit console probe can verify the background-only handshake even when the server is off.
    internal static string CheckRuntime() => Read([], probe: true);

    private static bool IsRuntimeError(Exception error) =>
        error is IOException or UnauthorizedAccessException or Win32Exception or InvalidOperationException or
            JsonException or EntryPointNotFoundException or BadImageFormatException or ArgumentException or
            DllNotFoundException or NotSupportedException;

    private static string Read(List<Reading> rows, bool probe)
    {
        lock (Session)
        {
            try
            {
                if (active is not null) return active.Exited ? Offline : ReadTable(active.Table, rows, probe);
                var (runtime, status) = Open(probe);
                if (runtime is null) return status;
                using (runtime) return ReadTable(runtime.Table, rows, probe);
            }
            catch (Exception e) when (IsRuntimeError(e))
            {
                return "OpenVR 조회 실패";
            }
        }
    }

    private static string? LibraryPath(Process[] servers)
    {
        var arch = Environment.Is64BitProcess ? "win64" : "win32";
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var standard = Path.Combine(programFiles, @"Steam\steamapps\common\SteamVR\bin", arch, "openvr_api.dll");
        if (Path.IsPathFullyQualified(standard) && File.Exists(standard)) return standard;

        // For a secondary Steam library, require the registered installation and running
        // server to match. Never probe the working directory, game folders or PATH.
        var registry = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            @"openvr\openvrpaths.vrpath");
        if (servers.Length == 0 || !File.Exists(registry)) return null;
        using var document = JsonDocument.Parse(File.ReadAllBytes(registry));
        if (!document.RootElement.TryGetProperty("runtime", out var runtimes)) return null;
        foreach (var runtime in runtimes.EnumerateArray())
        {
            if (runtime.GetString() is not { } root || !Path.IsPathFullyQualified(root) || root.StartsWith(@"\\"))
                continue;
            root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
            if (!root.EndsWith(@"\steamapps\common\SteamVR", StringComparison.OrdinalIgnoreCase)) continue;
            var serverPath = Path.Combine(root, @"bin\win64\vrserver.exe");
            if (!servers.Any(p => string.Equals(p.MainModule?.FileName, serverPath, StringComparison.OrdinalIgnoreCase))) continue;
            var library = Path.Combine(root, "bin", arch, "openvr_api.dll");
            if (File.Exists(library)) return library;
        }
        return null;
    }

    private sealed class Runtime(nint library, nint table, Shutdown shutdown, Process? server) : IDisposable
    {
        internal nint Table => table;
        internal bool Exited => server?.HasExited == true;

        public void Dispose()
        {
            try { shutdown(); }
            finally
            {
                server?.Dispose();
                NativeLibrary.Free(library);
            }
        }
    }

    private static (Runtime? Runtime, string Status) Open(bool probe)
    {
        var servers = Process.GetProcessesByName("vrserver");
        if (servers.Length == 0 && !probe) return (null, Offline);
        nint library = 0;
        Shutdown? cleanup = null;
        Runtime? runtime = null;

        T Export<T>(string name) where T : Delegate =>
            Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(library, name));

        try
        {
            var path = LibraryPath(servers);
            if (path is null) return (null, "SteamVR 설치 경로 미확인");
            const DllImportSearchPath search = DllImportSearchPath.System32 | DllImportSearchPath.UseDllDirectoryForDependencies;
            if (!NativeLibrary.TryLoad(path, typeof(OpenVrScan).Assembly, search, out library))
                return (null, "OpenVR 라이브러리 로드 실패");

            var init = Export<Init>("VR_InitInternal");
            var shutdown = Export<Shutdown>("VR_ShutdownInternal");
            var valid = Export<IsValid>("VR_IsInterfaceVersionValid");
            var get = Export<GetInterface>("VR_GetGenericInterface");
            init(out var error, Background);
            if (error == NoServer) return (null, probe ? "VRApplication_Background · NoServerForBackgroundApp (121)" : Offline);
            if (error != 0) return (null, $"OpenVR 초기화 실패 ({error})");
            cleanup = shutdown;
            if (!valid(SystemVersion)) return (null, "OpenVR 인터페이스 미지원");
            var table = get("FnTable:" + SystemVersion, out error);
            if (error != 0 || table == 0) return (null, $"OpenVR 인터페이스 조회 실패 ({error})");
            runtime = new Runtime(library, table, shutdown, servers.FirstOrDefault());
            return (runtime, "");
        }
        finally
        {
            // Transfer ownership to Runtime only after both initialization and table lookup.
            for (int i = runtime is null ? 0 : 1; i < servers.Length; i++) servers[i].Dispose();
            if (runtime is null && library != 0)
            {
                try { cleanup?.Invoke(); }
                finally { NativeLibrary.Free(library); }
            }
        }
    }

    private static string ReadTable(nint table, List<Reading> rows, bool probe)
    {
        var devices = ReadDevices(table);
        rows.AddRange(Map(devices, TrackerRoles()));
        if (probe)
            foreach (var controller in devices.Where(d => d.Type == 2))
                Console.WriteLine($"OpenVR controller {controller.Role} | battery support: {controller.ProvidesBattery?.ToString() ?? "unknown"} | battery: {controller.Fraction?.ToString() ?? "unavailable"}");
        return rows.Count == 0 ? "연결된 VR 장치 없음" : $"VR 장치 {rows.Count}개 연결됨";
    }

    // Zero-based slots in Valve's IVRSystem_023. Do not substitute a newer version:
    // https://github.com/ValveSoftware/openvr/blob/v2.12.14/headers/openvr_api.cs#L18-L141
    private static List<Device> ReadDevices(nint table)
    {
        T Slot<T>(int index) where T : Delegate =>
            Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(table, index * IntPtr.Size));

        var role = Slot<IndexValue>(18);
        var deviceClass = Slot<IndexValue>(19);
        var connected = Slot<Connected>(20);
        var boolean = Slot<BoolProperty>(21);
        var number = Slot<FloatProperty>(22);
        var text = Slot<StringProperty>(27);
        var buffer = new byte[32768]; // k_unMaxPropertyStringSize including trailing NUL

        string GetText(uint index, Property property)
        {
            var size = text(index, property, buffer, (uint)buffer.Length, out var error);
            return error == 0 && size > 1 && size <= buffer.Length
                ? Encoding.UTF8.GetString(buffer, 0, (int)size - 1).Trim() : "";
        }

        bool? GetBoolean(uint index, Property property)
        {
            var value = boolean(index, property, out var error);
            return error == 0 ? value : null;
        }

        var devices = new List<Device>();
        const uint maxTrackedDevices = 64;
        for (uint index = 0; index < maxTrackedDevices; index++)
        {
            if (!connected(index)) continue;
            var type = deviceClass(index);
            if (type is not (1 or 2 or 3)) continue;
            var provides = GetBoolean(index, Property.ProvidesBattery);
            float? fraction = null;
            if (provides != false)
            {
                var value = number(index, Property.Battery, out var error);
                if (error == 0) fraction = value;
            }
            string model = GetText(index, Property.Model);
            var link = DeviceTraits.None;
            if (type == 3 && model.StartsWith("VIVE Tracker Pro", StringComparison.OrdinalIgnoreCase))
            {
                var wireless = GetBoolean(index, Property.Wireless);
                if (wireless == true && GetText(index, Property.Dongle).Length > 0)
                    link = DeviceTraits.Radio24 | DeviceTraits.Usb;
                else if (wireless == false)
                    link = DeviceTraits.Wired | DeviceTraits.Usb;
            }
            devices.Add(new(index, type, type == 2 ? role(index) : 0,
                model, GetText(index, Property.Serial), provides, fraction,
                fraction.HasValue ? GetBoolean(index, Property.Charging) : null, link));
        }
        return devices;
    }

    // A missing property is distinct from a driver returning false or 0.
    internal readonly record struct Device(uint Index, int Type, int Role, string Model, string Serial,
        bool? ProvidesBattery, float? Fraction, bool? Charging, DeviceTraits Link = DeviceTraits.None);

    private static Dictionary<string, string> TrackerRoles()
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var steam = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            var file = Path.Combine(steam, @"Steam\config\steamvr.vrsettings");
            if (!File.Exists(file)) return result;
            using var json = JsonDocument.Parse(File.ReadAllBytes(file));
            if (!json.RootElement.TryGetProperty("trackers", out var trackers)) return result;
            foreach (var item in trackers.EnumerateObject())
            {
                if (!item.Name.StartsWith("/devices/htc/", StringComparison.OrdinalIgnoreCase)) continue;
                var role = item.Value.GetString() switch
                {
                    "TrackerRole_LeftFoot" => "왼발", "TrackerRole_RightFoot" => "오른발",
                    "TrackerRole_Waist" => "허리", "TrackerRole_Chest" => "가슴",
                    "TrackerRole_LeftElbow" => "왼쪽 팔꿈치", "TrackerRole_RightElbow" => "오른쪽 팔꿈치",
                    "TrackerRole_LeftKnee" => "왼쪽 무릎", "TrackerRole_RightKnee" => "오른쪽 무릎",
                    _ => null
                };
                if (role != null)
                {
                    var id = item.Name["/devices/htc/".Length..];
                    result[id] = role;
                    if (id.StartsWith("vive_tracker", StringComparison.OrdinalIgnoreCase))
                        result[id["vive_tracker".Length..]] = role;
                }
            }
        }
        catch (Exception e) when (e is IOException or JsonException or InvalidOperationException or UnauthorizedAccessException) { }
        return result;
    }

    internal static IReadOnlyList<Reading> Map(IEnumerable<Device> devices, IReadOnlyDictionary<string, string>? roles = null)
    {
        var rows = new List<Reading>();
        foreach (var (index, type, role, model, serial, provides, fraction, charging, link) in devices)
        {
            var category = type switch { 1 => "VR 헤드셋", 2 => "VR 컨트롤러", 3 => "VR 트래커", _ => null };
            if (category is null) continue;
            var name = model;
            if (model.Length == 0 || (serial.Length > 0 && model.Contains(serial, StringComparison.OrdinalIgnoreCase)))
                name = category;
            var hand = type == 2 ? role switch { 1 => " 왼쪽", 2 => " 오른쪽", _ => "" } : "";
            if (type == 2 && name.StartsWith("Oculus Quest2 (", StringComparison.Ordinal))
                name = "Quest 2 컨트롤러";
            if (type == 3 && roles != null)
            {
                if (roles.TryGetValue(serial, out var bodyPart)) name = "VIVE 트래커 · " + bodyPart;
                else if (name == "VIVE Tracker Pro MV") name = "VIVE 트래커 · 역할 미지정";
            }
            // Some drivers briefly omit the serial during startup. Keep those provisional
            // readings separate from permanent aliases, even when a device index is reused.
            var identity = serial.Length > 0 ? serial : $"slot:{type}:{name}:{hand}:{index}";
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)));

            bool unsupported = provides == false;
            int? percent = null;
            var status = unsupported ? "배터리 정보 미지원" : "배터리 잔량 미확인";
            if (!unsupported && fraction is float value and >= 0 and <= 1)
            {
                percent = (int)MathF.Round(value * 100, MidpointRounding.AwayFromZero);
                status = charging switch { true => "충전 중", false => "배터리 사용 중", null => "잔량 확인" };
            }
            rows.Add(new(name + hand, "SteamVR", percent, status)
            {
                Id = $"vr:{hash}", Kind = type switch { 2 => "controller", 3 => "tracker", _ => "vr" },
                DefaultVisible = !unsupported, Traits = DeviceTraits.Vr | link, IsCharging = charging
            });
        }

        // Repeated tracker names need distinct labels. Aliases stay attached to their hashed serials.
        foreach (var group in rows.Index().GroupBy(pair => pair.Item.Name).Where(g => g.Count() > 1))
        {
            int ordinal = 1;
            foreach (var (index, item) in group.OrderBy(pair => pair.Item.Id, StringComparer.Ordinal))
                rows[index] = item with { Name = $"{item.Name} {ordinal++}" };
        }
        return rows.OrderBy(r => r.Kind switch { "vr" => 0, "controller" => 1, _ => 2 }).ToList();
    }

    private enum Property { Model = 1001, Serial = 1002, Dongle = 1009, Wireless = 1010, Charging = 1011, Battery = 1012, ProvidesBattery = 1026, RoleHint = 3007 }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate uint Init(out int error, int applicationType);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void Shutdown();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.I1)]
    private delegate bool IsValid([MarshalAs(UnmanagedType.LPStr)] string version);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate nint GetInterface([MarshalAs(UnmanagedType.LPStr)] string version, out int error);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int IndexValue(uint index);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.I1)]
    private delegate bool Connected(uint index);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.I1)]
    private delegate bool BoolProperty(uint index, Property property, out int error);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate float FloatProperty(uint index, Property property, out int error);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate uint StringProperty(uint index, Property property,
        [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 3)] byte[] buffer, uint size, out int error);
}
