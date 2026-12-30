using System.Windows.Media;

namespace BatteryCheck.Desktop;

// Each glyph has one shared brush so theme previews also update existing rows.
internal sealed record TraitBadge(DeviceTraits Trait, string DescriptionKey, string DarkInk, string LightInk,
    string Label, Geometry? Symbol)
{
    public SolidColorBrush Ink { get; } = new();
    public string Description => Loc.T(DescriptionKey);

    private static readonly TraitBadge[] Badges =
    [
        new(DeviceTraits.Bluetooth, "DvBluetooth", "#5094FF", "#1147B0", "",
            Geometry.Parse("M 1,4 L 10,12 5.5,16 5.5,0 10,4 1,12")),
        new(DeviceTraits.Radio24, "DvRadio", "#82D6FF", "#0074A8", "2.4", null),
        new(DeviceTraits.Gamepad, "DvGamepad", "#78F6A2", "#10954A", "",
            Geometry.Parse("M 5,2 H 13 Q 16,2 17,10 Q 17,15 13,12 L 11,10 H 7 L 5,12 Q 1,15 1,10 Q 2,2 5,2 Z M 4,6.5 H 7 M 5.5,5 V 8 M 11,7 H 11.4 M 13.2,5 H 13.6")),
        new(DeviceTraits.Wired, "DvWired", "#E2E7EF", "#828D9E", "",
            Geometry.Parse("M 5,1 V 5 M 11,1 V 5 M 2,5 H 14 M 3,5 V 7 Q 3,12 8,12 Q 13,12 13,7 V 5 M 8,12 V 16")),
        new(DeviceTraits.Usb, "DvUsb", "#FFD96A", "#BA8700", "",
            Geometry.Parse("M 8,14 V 1 M 6,3 L 8,1 10,3 M 8,11 L 3,8 V 6 M 3,4 A 1,1 0 1 1 2.99,4 M 8,9 L 13,6 V 4 M 12,2 H 14 V 4 H 12 Z M 8,13 A 1.5,1.5 0 1 1 7.99,13 Z")),
        new(DeviceTraits.Network, "DvNetwork", "#C0F68A", "#689B17", "",
            Geometry.Parse("M 1,5 Q 9,-2 17,5 M 4,8 Q 9,4 14,8 M 7,11 Q 9,9 11,11 M 9,14 V 14.4")),
        new(DeviceTraits.Vr, "DvVr", "#87D9FF", "#0074A8", "VR", null)
    ];

    public static void ApplyTheme(bool dark)
    {
        foreach (var badge in Badges)
            badge.Ink.Color = (Color)ColorConverter.ConvertFromString(dark ? badge.DarkInk : badge.LightInk);
    }

    public static IEnumerable<TraitBadge> For(DeviceTraits traits) =>
        Badges.Where(badge => traits.HasFlag(badge.Trait));
}
