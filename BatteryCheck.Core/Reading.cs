using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace BatteryCheck;

[Flags]
public enum DeviceTraits
{
    None = 0, Bluetooth = 1, Radio24 = 2, Gamepad = 4, Wired = 8, Usb = 16, Network = 32, Vr = 64
}

public sealed record Reading(string Name, string Connection, int? Percent, string Status)
{
    public string Id { get; init; } = Key("status", Name);
    public string Kind { get; init; } = "device";
    public bool DefaultVisible { get; init; } = Percent.HasValue;
    public DeviceTraits Traits { get; init; }
    // Unknown and an explicit "not charging" must survive as different states.
    public bool? IsCharging { get; init; }
    // Session-only Windows device grouping. Preferences keep the original endpoint ID.
    internal Guid ContainerId { get; init; }

    internal Reading Supplement(int? percent, bool? charging, string provider)
    {
        bool addLevel = Percent == null && percent is >= 0 and <= 100;
        bool addCharge = IsCharging == null && charging.HasValue;
        if (!addLevel && !addCharge) return this;
        var state = IsCharging ?? charging;
        return this with
        {
            Percent = addLevel ? percent : Percent,
            IsCharging = state,
            Connection = Connection + " · " + provider,
            Status = state switch
            {
                true => "충전 중",
                false when provider == "HID" => "충전 안 함",
                _ when addLevel => provider == "HID" ? "잔량 확인" : "Windows 보고값",
                _ => Status
            }
        };
    }

    // Old preferences contain only the provider key and original device name.
    // Never use an alias to infer a connection or device type.
    public static DeviceTraits Lookup(string id, string name)
    {
        if (id == "vr:watchman") return DeviceTraits.Vr | DeviceTraits.Usb | DeviceTraits.Radio24;
        if (id == "network:nare") return DeviceTraits.Vr | DeviceTraits.Network | DeviceTraits.Radio24;
        if (id.StartsWith("vr:", StringComparison.Ordinal)) return DeviceTraits.Vr;
        if (id.StartsWith("xinput:", StringComparison.Ordinal)) return DeviceTraits.Gamepad;
        if (id.StartsWith("hid:", StringComparison.Ordinal))
            return name is "VXE 마우스" or "VXE R1" or "Logitech A20 X"
                ? DeviceTraits.Usb | DeviceTraits.Radio24 : DeviceTraits.Usb;
        if (id.StartsWith("status:", StringComparison.Ordinal))
            return name switch
            {
                "MCHOSE Ace68-II" => DeviceTraits.Usb | DeviceTraits.Wired,
                "USB 입력 장치" or "USB" => DeviceTraits.Usb,
                "Bluetooth" => DeviceTraits.Bluetooth,
                _ => DeviceTraits.None
            };

        var traits = id.StartsWith("bluetooth:", StringComparison.Ordinal)
            ? DeviceTraits.Bluetooth : DeviceTraits.None;
        if (id.StartsWith("network:", StringComparison.Ordinal)) traits |= DeviceTraits.Network;
        const RegexOptions options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking;
        if (Regex.IsMatch(name,
            @"\b(?:SteamVR|Oculus|Meta Quest|Quest ?(?:[123]S?|Pro)|PICO ?(?:[34]|Neo ?[23]?)|HTC Vive|Vive (?:Tracker|Controller|Focus)|Valve Index|PS ?VR2?|NareFace|Nare Facial|나래 페이셜|VR (?:Headset|Controller|Tracker|헤드셋|컨트롤러|트래커))\b", options))
            traits |= DeviceTraits.Vr;
        if (Regex.IsMatch(name,
            @"\b(?:Game ?Pad|Game Controller|Xbox(?: \w+)* Controller|DualSense|DualShock|Joy-Con|Switch Pro Controller|게임 ?패드|엑스박스 컨트롤러)\b", options))
            traits |= DeviceTraits.Gamepad;
        return traits;
    }

    internal static string Key(string type, string identifier) =>
        type + ":" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identifier.ToUpperInvariant())));
}
