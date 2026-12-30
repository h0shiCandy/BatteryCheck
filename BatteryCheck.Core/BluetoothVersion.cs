using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace BatteryCheck;

internal static class BluetoothVersion
{
    // The IOCTL is synchronous. Allow only one in-flight worker, even if a driver stalls
    // past the UI deadline. Missing version information does not block device discovery.
    private static int reading;

    internal static async Task<string?> ReadAsync(ulong address, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (address is 0 or >= 0xFFFFFFFFFFFFUL || Interlocked.Exchange(ref reading, 1) != 0) return null;
        var worker = Task.Run(() =>
        {
            try { return Find(address); }
            catch (Exception) { return null; }
            finally { Volatile.Write(ref reading, 0); }
        });
        try { return await worker.WaitAsync(TimeSpan.FromMilliseconds(700), token).ConfigureAwait(false); }
        catch (TimeoutException) { return null; }
    }

    private static string? Find(ulong address)
    {
        uint size = sizeof(uint); // BLUETOOTH_FIND_RADIO_PARAMS contains only dwSize.
        var search = BluetoothFindFirstRadio(ref size, out var handle);
        if (search == 0) return null;
        try
        {
            do
            {
                using var radio = new SafeFileHandle(handle, ownsHandle: true);
                if (!radio.IsInvalid && DeviceIoControl(radio, GetLocalInfo, 0, 0, out var info, InfoSize,
                    out var received, 0) && received == InfoSize && (info.Flags & AddressValid) != 0
                    && info.Address == address)
                    return CoreVersion(info.LmpVersion);
            } while (BluetoothFindNextRadio(search, out handle));
            return null;
        }
        finally { BluetoothFindRadioClose(search); }
    }

    // Treat zero-filled or unrecognized driver output as unknown. Never infer from LE features.
    // https://support.microsoft.com/en-us/windows/hardware/bluetooth/what-bluetooth-version-is-on-a-windows-device
    internal static string? CoreVersion(byte lmp) => lmp switch
    {
        1 => "1.1", 2 => "1.2", 3 => "2.0 + EDR", 4 => "2.1 + EDR", 5 => "3.0 + HS",
        6 => "4.0", 7 => "4.1", 8 => "4.2", 9 => "5.0", 10 => "5.1", 11 => "5.2",
        12 => "5.3", 13 => "5.4", 14 => "6.0", _ => null
    };

    // Windows SDK 10.0.26100, shared/bthdef.h and shared/bthioctl.h.
    // BTH_DEVICE_INFO is naturally aligned (272 bytes, address at 8). Its containing
    // BTH_LOCAL_RADIO_INFO and BTH_RADIO_INFO are packed at 1 byte. The 7-byte
    // flags/HCI block is followed by 13 bytes of radio data, ending in lmpVersion.
    private const int InfoSize = 272 + 7 + 13;
    private const uint GetLocalInfo = 0x00410000; // IOCTL_BTH_GET_LOCAL_INFO, no input
    private const uint AddressValid = 1; // BDIF_ADDRESS

    [StructLayout(LayoutKind.Explicit, Pack = 1, Size = InfoSize)]
    private struct LocalInfo
    {
        [FieldOffset(0)] internal uint Flags;
        [FieldOffset(8)] internal ulong Address;
        [FieldOffset(InfoSize - 1)] internal byte LmpVersion;
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("bthprops.cpl")]
    private static extern nint BluetoothFindFirstRadio(ref uint size, out nint radio);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("bthprops.cpl")]
    private static extern bool BluetoothFindNextRadio(nint search, out nint radio);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("bthprops.cpl")]
    private static extern bool BluetoothFindRadioClose(nint search);
    [DllImport("kernel32.dll")]
    private static extern bool DeviceIoControl(SafeFileHandle radio, uint code, nint input, uint inputSize,
        out LocalInfo info, uint outputSize, out uint written, nint overlapped);
}
