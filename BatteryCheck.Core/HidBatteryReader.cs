using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace BatteryCheck;

internal readonly record struct HidBatteryField(ushort Page, ushort Usage, int Min, int Max,
    int? Value, bool Feature, byte ReportId, ushort Link);

// Read only descriptor-declared battery reports. No stream reads, output reports or
// vendor commands. A failed request or parse leaves the corresponding field unknown.
internal static class HidBatteryReader
{
    private const int Success = 0x110000; // HIDP_STATUS_SUCCESS
    private enum ReportType { Input = 0, Feature = 2 }

    // Windows SDK hidpi.h (pack 4). Keep the native sizes, including unused fields.
    [StructLayout(LayoutKind.Explicit, Size = 64)]
    private struct Caps
    {
        [FieldOffset(4)] public ushort InputBytes;
        [FieldOffset(8)] public ushort FeatureBytes;
        [FieldOffset(46)] public ushort InputButtons;
        [FieldOffset(48)] public ushort InputValues;
        [FieldOffset(58)] public ushort FeatureButtons;
        [FieldOffset(60)] public ushort FeatureValues;
    }

    // HIDP_BUTTON_CAPS and HIDP_VALUE_CAPS share the header and usage union.
    // ReportCount and LogicalMin/Max below apply only to HIDP_VALUE_CAPS.
    [StructLayout(LayoutKind.Explicit, Size = 72)]
    private struct Control
    {
        [FieldOffset(0)] public ushort Page;
        [FieldOffset(2)] public byte ReportId;
        [FieldOffset(3)] public byte IsAlias;
        [FieldOffset(6)] public ushort Link;
        [FieldOffset(12)] public byte IsRange;
        [FieldOffset(15)] public byte IsAbsolute;
        [FieldOffset(20)] public ushort ReportCount;
        [FieldOffset(40)] public int LogicalMin;
        [FieldOffset(44)] public int LogicalMax;
        [FieldOffset(56)] public ushort Usage;
        [FieldOffset(58)] public ushort UsageMax;
        public readonly ushort Last => IsRange == 0 ? Usage : UsageMax;
        public readonly bool PowerOnly => Page is 0x84 or 0x85 ||
            (Usage == Last && (Page, Usage) is (0x06, 0x20) or (0x0D, 0x3B));
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern SafeFileHandle CreateFileW(string path, uint access, int share, nint security, int mode, uint flags, nint template);
    [DllImport("hid.dll")] private static extern byte HidD_GetPreparsedData(SafeFileHandle file, out nint data);
    [DllImport("hid.dll")] private static extern byte HidD_FreePreparsedData(nint data);
    [DllImport("hid.dll")] private static extern int HidP_GetCaps(nint data, out Caps caps);
    [DllImport("hid.dll")] private static extern int HidP_GetValueCaps(ReportType type, [Out] Control[] caps, ref ushort count, nint data);
    [DllImport("hid.dll")] private static extern int HidP_GetButtonCaps(ReportType type, [Out] Control[] caps, ref ushort count, nint data);
    [DllImport("hid.dll")] private static extern byte HidD_GetFeature(SafeFileHandle file, [In, Out] byte[] report, int size);
    [DllImport("hid.dll")] private static extern byte HidD_GetInputReport(SafeFileHandle file, [In, Out] byte[] report, int size);
    [DllImport("hid.dll")] private static extern int HidP_GetUsageValue(ReportType type, ushort page, ushort link,
        ushort usage, out uint value, nint data, byte[] report, int size);
    [DllImport("hid.dll")] private static extern uint HidP_MaxUsageListLength(ReportType type, ushort page, nint data);
    [DllImport("hid.dll")] private static extern int HidP_GetUsages(ReportType type, ushort page, ushort link,
        [Out] ushort[] usages, ref uint count, nint data, byte[] report, int size);

    internal static HidBatteryField[] Read(string path, bool descriptorsOnly = false, BatteryFields needed = BatteryFields.Both)
    {
        // The HID GET requests use FILE_ANY_ACCESS. Never request read/write access
        // to the input stream, including on keyboards, digitizers and mice.
        using var file = CreateFileW(path, 0, 3, 0, 3, 0, 0);
        if (file.IsInvalid || HidD_GetPreparsedData(file, out var data) == 0) return [];
        try
        {
            if (HidP_GetCaps(data, out var caps) != Success) return [];
            var fields = new List<HidBatteryField>();
            Collect(ReportType.Feature, caps.FeatureBytes, caps.FeatureValues, caps.FeatureButtons);
            Collect(ReportType.Input, caps.InputBytes, caps.InputValues, caps.InputButtons);
            return fields.ToArray();

            void Collect(ReportType type, ushort length, ushort valueCount, ushort buttonCount)
            {
                if (length < 2) return;
                var values = new Control[valueCount];
                var buttons = new Control[buttonCount];
                if (valueCount != 0 && HidP_GetValueCaps(type, values, ref valueCount, data) != Success) return;
                if (buttonCount != 0 && HidP_GetButtonCaps(type, buttons, ref buttonCount, data) != Success) return;

                bool feature = type == ReportType.Feature;
                var controls = values.Take(valueCount).Select(c => (Cap: c, Button: false))
                    .Concat(buttons.Take(buttonCount).Select(c => (Cap: c, Button: true)));
                foreach (var group in controls.GroupBy(c => c.Cap.ReportId))
                {
                    // A report containing keys, pointer coordinates or game controls
                    // must not be requested, even when it also has a battery field.
                    if (!feature && group.Any(c => !c.Cap.PowerOnly)) continue;
                    byte[]? report = null;
                    bool attempted = false;
                    foreach (var (cap, button) in group)
                    {
                        if (cap.IsAbsolute == 0 || cap.IsAlias != 0) continue;
                        if (!button && cap.IsRange == 0 && cap.ReportCount != 1) continue;
                        foreach (ushort usage in Usages(cap.Page))
                        {
                            if (usage < cap.Usage || usage > cap.Last) continue;
                            if (!Needed(cap.Page, usage, needed)) continue;
                            if (!descriptorsOnly && !attempted)
                            {
                                attempted = true;
                                var bytes = new byte[length];
                                bytes[0] = group.Key;
                                byte ok = feature ? HidD_GetFeature(file, bytes, length)
                                    : HidD_GetInputReport(file, bytes, length);
                                if (ok != 0 && bytes[0] == group.Key) report = bytes;
                            }
                            int? value = report == null ? null : Parse(data, type, cap, usage, button, report);
                            fields.Add(new(cap.Page, usage, button ? 0 : cap.LogicalMin, button ? 1 : cap.LogicalMax,
                                value, feature, cap.ReportId, cap.Link));
                        }
                    }
                }
            }
        }
        finally { HidD_FreePreparsedData(data); }
    }

    internal static bool Needed(ushort page, ushort usage, BatteryFields fields) => (page, usage) switch
    {
        (0x85, 0xD1) => fields != BatteryFields.None,
        (0x85, 0x44 or 0x45) => fields.HasFlag(BatteryFields.Charging),
        _ => fields.HasFlag(BatteryFields.Level)
    };

    private static ReadOnlySpan<ushort> Usages(ushort page) => page switch
    {
        0x06 => [0x20], // Generic Device Controls, Battery Strength
        0x0D => [0x3B], // Digitizers, Battery Strength
        // CapacityMode, Charging, Discharging, RelativeStateOfCharge,
        // RemainingCapacity, FullChargeCapacity, BatteryPresent
        0x85 => [0x2C, 0x44, 0x45, 0x64, 0x66, 0x67, 0xD1],
        _ => []
    };

    private static int? Parse(nint data, ReportType type, Control cap, ushort usage, bool button, byte[] report)
    {
        if (!button)
        {
            if (HidP_GetUsageValue(type, cap.Page, cap.Link, usage, out var raw, data, report, report.Length) != Success ||
                raw > int.MaxValue || raw < cap.LogicalMin || raw > cap.LogicalMax) return null;
            return (int)raw;
        }

        // Single-bit flags can be represented as buttons. Absence means OFF only
        // after the parser successfully obtained the active set from this report.
        uint count = HidP_MaxUsageListLength(type, cap.Page, data);
        if (count is 0 or > ushort.MaxValue) return null;
        var active = new ushort[count];
        if (HidP_GetUsages(type, cap.Page, cap.Link, active, ref count, data, report, report.Length) != Success ||
            count > active.Length) return null;
        return active.AsSpan(0, (int)count).Contains(usage) ? 1 : 0;
    }
}
