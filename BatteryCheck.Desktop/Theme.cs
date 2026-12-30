using System.Windows;
using System.Windows.Media;

namespace BatteryCheck.Desktop;

internal static class Theme
{
    public const string DefaultAccent = "#71E1BA";
    internal static bool IsValid(string? hex) =>
        hex is { Length: 7 } && hex[0] == '#' && hex.AsSpan(1).IndexOfAnyExcept("0123456789ABCDEFabcdef") < 0;

    private static Color ColorOf(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    private static Color Mix(Color a, Color b, double ratio)
    {
        byte Channel(byte x, byte y) => (byte)Math.Round(x + (y - x) * ratio);
        return Color.FromRgb(Channel(a.R, b.R), Channel(a.G, b.G), Channel(a.B, b.B));
    }

    private static double Brightness(Color c) => .2126 * c.ScR + .7152 * c.ScG + .0722 * c.ScB;

    // Keep the exact user swatch for fills and adjust the text version only
    // when it would disappear against the current background.
    private static Color Readable(Color color, Color background, bool dark, double minimum)
    {
        var bg = Brightness(background) + .05;
        for (int step = 0; step <= 40; ++step)
        {
            var candidate = Mix(color, dark ? Colors.White : Colors.Black, step / 40d);
            var fg = Brightness(candidate) + .05;
            if (Math.Max(fg, bg) / Math.Min(fg, bg) >= minimum) return candidate;
        }
        return dark ? Colors.White : Colors.Black;
    }

    public static void Apply(WidgetSettings settings)
    {
        var resources = Application.Current.Resources;
        bool dark = settings.IsDark;
        TraitBadge.ApplyTheme(dark);
        void Put(string key, Color color)
        {
            string resource = key + "Brush";
            // Dragging the palette changes only the accent, not every control's background.
            if (resources[resource] is SolidColorBrush current && current.Color == color) return;
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            resources[resource] = brush;
        }
        void Pair(string key, string night, string day) => Put(key, ColorOf(dark ? night : day));

        Pair("Background", "#161D27", "#F6F8FB");
        Pair("Footer", "#121923", "#EAF0F6");
        Pair("Panel", "#192230", "#EDF1F7");
        Pair("Card", "#222C3B", "#FFFFFF");
        Pair("Input", "#151D28", "#F4F7FB");
        Pair("Text", "#F3F6FA", "#152337");
        Pair("Muted", "#AAB7C9", "#52647A");
        Pair("Icon", "#CDDAEC", "#344963");
        Pair("Line", "#364358", "#D5DFEB");
        Pair("Track", "#384759", "#DCE5EF");
        Pair("Hover", "#344256", "#DFE8F3");
        Pair("SwitchOff", "#526075", "#8595AC");
        Pair("Thumb", "#F1F6FF", "#FFFFFF");
        Pair("Scroll", "#52637A", "#A5B4C8");
        Pair("Caution", "#FFC27C", "#A25508");
        Pair("Critical", "#FF8F8C", "#C5333E");

        var accent = ColorOf(IsValid(settings.AccentColor) ? settings.AccentColor : DefaultAccent);
        var card = ((SolidColorBrush)resources["CardBrush"]).Color;
        var soft = Mix(card, accent, dark ? .16 : .13);
        Put("AccentSoft", soft);
        Put("AccentFill", accent);
        Put("Accent", Readable(accent, soft, dark, 4.5));
        Put("OnAccent", Brightness(accent) > .179 ? ColorOf("#08111B") : Colors.White);
        Put("Meter", Readable(accent, card, dark, 2.35));
        Put("SwitchOn", Readable(accent, card, dark, 1.85));

        if (resources.Contains("SunIcon")) return;
        resources["SunIcon"] = Geometry.Parse("M 10,5.7 A 4.3,4.3 0 1 1 9.99,5.7 Z M 10,0.8 V 2.8 M 10,17.2 V 19.2 M 0.8,10 H 2.8 M 17.2,10 H 19.2 M 3.5,3.5 L 4.9,4.9 M 15.1,15.1 L 16.5,16.5 M 3.5,16.5 L 4.9,15.1 M 15.1,4.9 L 16.5,3.5");
        resources["MoonIcon"] = Geometry.Parse("M 9.1,1.5 A 8.5,8.5 0 1 0 18.5,10.9 A 7.25,7.25 0 0 1 9.1,1.5 Z");
        resources["GearIcon"] = Geometry.Parse("M 8.3,1 H 11.7 L 12.2,3.2 13.5,3.8 15.5,2.7 17.9,5.1 16.8,7.1 17.3,8.3 19.5,8.9 V 12.1 L 17.3,12.7 16.8,13.9 17.9,15.9 15.5,18.3 13.5,17.2 12.2,17.8 11.7,20 H 8.3 L 7.8,17.8 6.5,17.2 4.5,18.3 2.1,15.9 3.2,13.9 2.7,12.7 0.5,12.1 V 8.9 L 2.7,8.3 3.2,7.1 2.1,5.1 4.5,2.7 6.5,3.8 7.8,3.2 Z M 10,7.2 A 3.3,3.3 0 1 0 10.01,7.2 Z");
    }
}
