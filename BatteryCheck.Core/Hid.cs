using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace BatteryCheck;

internal sealed record HidEndpoint(string Path, string Product, string Manufacturer, Hid.Caps Caps)
{
    internal Guid ContainerId { get; init; }
    internal string Interface => Path.Split('#')[1].ToUpperInvariant();
    internal bool Is(string id) => Interface.StartsWith(id + "&", StringComparison.Ordinal) || Interface == id;
}

internal static class Hid
{
    [StructLayout(LayoutKind.Sequential, Size = 64)]
    internal struct Caps
    {
        internal ushort Usage, Page, InputBytes, OutputBytes, FeatureBytes;
    }

    [DllImport("hid.dll")] private static extern void HidD_GetHidGuid(out Guid id);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Get_Device_Interface_List_SizeW(out int size, ref Guid id, string? device, int flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Get_Device_Interface_ListW(ref Guid id, string? device, [Out] char[] buffer, int size, int flags);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern SafeFileHandle CreateFileW(string path, uint access, int share, nint security, int mode, uint flags, nint template);
    [DllImport("hid.dll")] private static extern byte HidD_GetPreparsedData(SafeFileHandle file, out nint data);
    [DllImport("hid.dll")] private static extern byte HidD_FreePreparsedData(nint data);
    [DllImport("hid.dll")] private static extern int HidP_GetCaps(nint data, out Caps caps);
    [DllImport("hid.dll")] private static extern byte HidD_GetProductString(SafeFileHandle file, [Out] byte[] data, int size);
    [DllImport("hid.dll")] private static extern byte HidD_GetManufacturerString(SafeFileHandle file, [Out] byte[] data, int size);
    [DllImport("hid.dll", SetLastError = true)]
    internal static extern byte HidD_SetOutputReport(SafeFileHandle file, byte[] report, int length);

    private static string[] Paths()
    {
        HidD_GetHidGuid(out Guid id);
        for (int retry = 0; retry < 3; retry++)
        {
            int result = CM_Get_Device_Interface_List_SizeW(out var size, ref id, null, 0);
            if (result != 0) throw new IOException($"HID 목록 크기 조회 실패 (CM {result:X})");
            var buffer = new char[size];
            result = CM_Get_Device_Interface_ListW(ref id, null, buffer, size, 0);
            if (result == 0) return new string(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries);
            if (result != 0x1A) throw new IOException($"HID 목록 조회 실패 (CM {result:X})");
        }
        throw new IOException("장치 목록이 변경되었습니다. 다시 검색하세요.");
    }

    internal static IEnumerable<HidEndpoint> Enumerate(bool detectVr = true, bool knownOnly = false)
    {
        foreach (var path in Paths())
        {
            if (!path.Contains("#vid_", StringComparison.OrdinalIgnoreCase)) continue;
            if (!detectVr && path.Contains("#vid_28de&pid_2101", StringComparison.OrdinalIgnoreCase)) continue;
            if (knownOnly && !SupportedIds.Any(id => path.Contains(id, StringComparison.OrdinalIgnoreCase))) continue;
            // Access 0 permits descriptor queries only. No keyboard or mouse input is read.
            using var handle = CreateFileW(path, 0, 3, 0, 3, 0, 0);
            if (handle.IsInvalid || HidD_GetPreparsedData(handle, out var data) == 0) continue;
            Caps caps;
            try
            {
                if (HidP_GetCaps(data, out caps) != 0x110000) continue;
            }
            finally { HidD_FreePreparsedData(data); }

            var buf = new byte[256];
            var name = HidD_GetProductString(handle, buf, buf.Length) == 0 ? "" : Decode(buf);
            var brand = HidD_GetManufacturerString(handle, buf, buf.Length) == 0 ? "" : Decode(buf);
            yield return new(path, name, brand, caps);
        }
    }

    private static readonly string[] SupportedIds =
    [
        "#vid_373b&pid_1085&mi_01", "#vid_046d&pid_0b35&mi_05", "#vid_28de&pid_2101",
        "#vid_41e4&pid_2116", "#vid_4132&pid_2107"
    ];

    private static string Decode(byte[] bytes) => Encoding.Unicode.GetString(bytes).Split('\0')[0].Trim();

    internal static FileStream OpenForQuery(HidEndpoint endpoint)
    {
        var handle = CreateFileW(endpoint.Path, 0xC0000000, 3, 0, 3, 0x40000000, 0);
        if (handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
        return new FileStream(handle, FileAccess.ReadWrite, bufferSize: 1, isAsync: true);
    }
}
