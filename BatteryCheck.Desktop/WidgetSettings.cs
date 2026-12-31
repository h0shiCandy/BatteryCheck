using System.IO;
using System.Text.Json;

namespace BatteryCheck.Desktop;

internal sealed record DeviceSetting
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Alias { get; set; } = "";
    public bool Visible { get; set; }
    public DeviceTraits Traits { get; set; }
}

internal sealed record WidgetSettings
{
    internal const int MinScale = 80, MaxScale = 200;
    internal const int MinUpdateMinutes = 5, MaxUpdateMinutes = 1440, DefaultUpdateMinutes = 60;
    private static readonly string Storage = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BatteryCheck", "settings.json");
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public bool ShowManualRefresh { get; set; }
    public bool ShowUpdateIndicator { get; set; } = true;
    public int UpdateIntervalMinutes { get; set; } = DefaultUpdateMinutes;
    public string Language { get; set; } = "ko";
    public bool Topmost { get; set; } = true;
    public bool DetectVr { get; set; } = true;
    public bool ShowUnknownDevices { get; set; }
    public bool IsDark { get; set; } = true;
    public bool ShowThemeToggle { get; set; } = true;
    public bool ShowDeviceTraits { get; set; } = true;
    public string AccentColor { get; set; } = Theme.DefaultAccent;
    public double? Left { get; set; }
    public double? Top { get; set; }
    public bool LockToDisplay { get; set; }
    public string DisplayId { get; set; } = "";
    public int ScalePercent { get; set; } = 100;
    public Artwork WidgetImage { get; set; } = new();
    public Artwork OptionsImage { get; set; } = new() { Opacity = .22 };
    public List<Artwork> Stickers { get; set; } = [];
    public List<DeviceSetting> Devices { get; set; } = [];

    internal WidgetSettings Copy() => this with
    {
        Devices = Devices.Select(d => d with { }).ToList(),
        WidgetImage = WidgetImage with { },
        OptionsImage = OptionsImage with { },
        Stickers = Stickers.Select(s => s with { }).ToList()
    };

    internal IEnumerable<Artwork> Images => Stickers.Prepend(WidgetImage).Append(OptionsImage);

    internal bool ValidateDisplay(IReadOnlyList<DisplayInfo> screens)
    {
        if (!LockToDisplay || (screens.Count > 1 && screens.Any(d => d.Id == DisplayId))) return false;
        LockToDisplay = false;
        DisplayId = "";
        return true;
    }

    internal static bool HasBattery(Reading? reading) => reading?.Percent is >= 0 and <= 100;

    internal IEnumerable<(DeviceSetting Preference, Reading Device)> VisibleReadings(IEnumerable<Reading> readings)
    {
        // A missing reading only affects this refresh, never the saved visibility switch.
        var measured = readings.Where(HasBattery).ToDictionary(r => r.Id);
        foreach (var preference in Devices)
            if (preference.Visible && measured.TryGetValue(preference.Id, out var device) &&
                (DetectVr || !((preference.Traits | device.Traits).HasFlag(DeviceTraits.Vr))))
                yield return (preference, device);
    }

    internal bool Remember(IEnumerable<Reading> readings)
    {
        bool changed = false;
        foreach (var item in readings)
        {
            var known = Devices.FirstOrDefault(d => d.Id == item.Id);
            if (known == null)
            {
                Devices.Add(new() { Id = item.Id, Name = item.Name, Visible = item.DefaultVisible, Traits = item.Traits });
                changed = true;
            }
            else if (known.Name != item.Name || known.Traits != item.Traits)
            {
                known.Name = item.Name;
                known.Traits = item.Traits;
                changed = true;
            }
        }
        return changed;
    }

    internal static WidgetSettings Load(string? file = null)
    {
        try
        {
            var value = JsonSerializer.Deserialize<WidgetSettings>(File.ReadAllText(file ?? Storage));
            if (value == null) return new();
            value.Language = Loc.Normalize(value.Language);
            if (value.UpdateIntervalMinutes is < MinUpdateMinutes or > MaxUpdateMinutes)
                value.UpdateIntervalMinutes = DefaultUpdateMinutes;
            value.Devices = (value.Devices ?? []).Where(d => !string.IsNullOrWhiteSpace(d?.Id))
                .DistinctBy(d => d.Id).ToList();
            foreach (var d in value.Devices)
            {
                d.Name ??= "";
                d.Alias ??= "";
                if (d.Traits == DeviceTraits.None) d.Traits = Reading.Lookup(d.Id, d.Name);
            }
            if (!Theme.IsValid(value.AccentColor)) value.AccentColor = Theme.DefaultAccent;
            value.ScalePercent = Math.Clamp(value.ScalePercent, MinScale, MaxScale);
            value.DisplayId ??= "";
            value.WidgetImage ??= new();
            value.OptionsImage ??= new() { Opacity = .22 };
            value.Stickers = (value.Stickers ?? []).Where(s => !string.IsNullOrWhiteSpace(s?.Path)).ToList();
            foreach (var image in value.Images) image.Normalize();
            return value;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return new(); }
    }

    internal bool Save(string? file = null)
    {
        file ??= Storage;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(this, JsonOptions));
            File.Move(file + ".tmp", file, overwrite: true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }
}
