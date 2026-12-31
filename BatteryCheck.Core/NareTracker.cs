using System.Buffers.Binary;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BatteryCheck;

public static class NareTracker
{
    private static readonly TimeSpan MatchLimit = TimeSpan.FromMilliseconds(80);

    // Only trust a known three-camera configuration. Never request the stream paths.
    private static string? SavedHost(Environment.SpecialFolder location)
    {
        var root = Environment.GetFolderPath(location, Environment.SpecialFolderOption.DoNotVerify);
        if (string.IsNullOrEmpty(root)) return null;
        var path = Path.Combine(root, "ProjectBabble", "ApplicationData", "LocalSettings.json");
        try
        {
            if (!LocalFile.IsRegular(path)) return null;
            using var file = File.OpenRead(path);
            if (file.Length is <= 0 or >= 512_000) return null;
            using var doc = JsonDocument.Parse(file, new JsonDocumentOptions { AllowDuplicateProperties = false });
            return ConfiguredHost(doc.RootElement);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or JsonException) { }
        return null;
    }

    internal static string? ConfiguredHost(JsonElement settings)
    {
        if (settings.ValueKind != JsonValueKind.Object) return null;
        string? Camera(string name, string suffix) =>
            settings.TryGetProperty("LastOpened" + name + "Camera", out var prop) &&
            prop.ValueKind == JsonValueKind.String &&
            Uri.TryCreate(prop.GetString(), UriKind.Absolute, out var url) &&
            url.Scheme == "http" && url.UserInfo.Length == 0 &&
            url.Port == 80 && url.AbsolutePath == suffix ? url.Host : null;
        string? host = Camera("Face", "/face");
        return host != null && IsLocalHost(host) && host == Camera("Right", "/right") && host == Camera("Left", "/left")
            ? host : null;
    }

    public static bool IsLocalHost(string host) =>
        IPAddress.TryParse(host, out var ip) ? IsPrivate(ip) && ip.ToString() == host :
        Regex.IsMatch(host, @"^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.local\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, MatchLimit);

    private static bool IsPrivate(IPAddress ip) =>
        ip.GetAddressBytes() is [10, _, _, < 255] or [172, >= 16 and <= 31, _, < 255] or
            [192, 168, _, < 255] or [169, 254, _, < 255];

    // A private IP can still be routed to an unrelated network. Restrict HTTP to
    // other hosts on a directly connected IPv4 subnet, excluding broadcast addresses.
    internal static bool IsLocalPeer(IPAddress target, (IPAddress Address, int Prefix)[] interfaces)
    {
        if (!IsPrivate(target) || interfaces.Any(i => i.Address.Equals(target))) return false;
        uint address = BinaryPrimitives.ReadUInt32BigEndian(target.GetAddressBytes());
        bool onLink = false;
        foreach (var (local, prefix) in interfaces)
        {
            if (prefix is < 1 or > 30 || local.AddressFamily != AddressFamily.InterNetwork) continue;
            uint hostMask = uint.MaxValue >> prefix;
            uint network = BinaryPrimitives.ReadUInt32BigEndian(local.GetAddressBytes()) & ~hostMask;
            if (network != (address & ~hostMask)) continue;
            uint host = address & hostMask;
            if (host == 0 || host == hostMask) return false;
            onLink = true;
        }
        return onLink;
    }

    private static Reading Result(string status, int? percentage = null) =>
        new("나래 페이셜", "Wi-Fi", percentage, status)
        {
            Id = "network:nare", Kind = "nare", DefaultVisible = true,
            Traits = DeviceTraits.Vr | DeviceTraits.Network | DeviceTraits.Radio24
        };

    internal static async Task<Reading?> QueryAsync(CancellationToken token = default)
    {
        var saved = SavedHost(Environment.SpecialFolder.ApplicationData) ??
                    SavedHost(Environment.SpecialFolder.LocalApplicationData);
        // This is a general-purpose widget. Only contact a device configured
        // by Baballonia, never guess a host on an unrelated network.
        if (saved is null) return null;
        return await TryReadAsync(saved, token) ?? Result("응답 없음");
    }

    private static async Task<Reading?> TryReadAsync(string host, CancellationToken stopping)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stopping);
        timeout.CancelAfter(3500);
        var token = timeout.Token;
        bool replied = false;
        try
        {
            var addresses = await Dns.GetHostAddressesAsync(host, AddressFamily.InterNetwork, token).WaitAsync(token);
            var interfaces = NetworkInterface.GetAllNetworkInterfaces()
                .Where(i => i.OperationalStatus == OperationalStatus.Up &&
                    i.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel))
                .SelectMany(i => i.GetIPProperties().UnicastAddresses)
                .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork)
                .Select(a => (a.Address, a.PrefixLength)).ToArray();
            var ip = addresses.FirstOrDefault(address => IsLocalPeer(address, interfaces));
            if (ip is null) return null;

            // Pin the connection to the resolved LAN address. No proxy, redirects,
            // credentials, cookies, scripts or video requests.
            using var http = new HttpClient(new SocketsHttpHandler
            {
                UseProxy = false, AllowAutoRedirect = false, UseCookies = false,
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
            }) { BaseAddress = new Uri($"http://{ip}/"), MaxResponseContentBufferSize = 256 * 1024 };
            http.DefaultRequestHeaders.Host = host;
            var page = await http.GetStringAsync("/", token);
            if (!page.Contains("nare", StringComparison.OrdinalIgnoreCase) && !page.Contains("나래") &&
                !page.Contains("ナレ") && !(page.Contains("/face") && page.Contains("window.__SOC"))) return null;
            replied = true;
            var level = ParseBattery(page);
            return level.HasValue ? Result("연결됨", level) : Result("연결됨 · 잔량 미확인");
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or SocketException or
            NetworkInformationException or RegexMatchTimeoutException or InvalidOperationException or IOException)
        {
            return replied ? Result("연결됨 · 잔량 미확인") : null;
        }
    }

    internal static int? ParseBattery(string body)
    {
        var content = body.Trim();
        // The tracker's own page sets this value before rendering its SOC label.
        // Read the integer literal only. Never evaluate device-provided script.
        var soc = Regex.Match(content, """\bwindow\.__SOC\s*=\s*['"]?(\d{1,3})['"]?\s*(?:;|</script>)""",
            RegexOptions.CultureInvariant, MatchLimit);
        if (soc.Success && int.TryParse(soc.Groups[1].Value, out int percentage) && percentage <= 100) return percentage;
        if (content.StartsWith('{'))
        {
            try
            {
                using var document = JsonDocument.Parse(content);
                return JsonLevel(document.RootElement, false);
            }
            catch (JsonException) { return null; }
        }
        // Ignore script literals, styles and comments. Never convert voltage, a
        // minimum warning threshold or a CSS width into a measured percentage.
        const RegexOptions options = RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant;
        string visible = Regex.Replace(content, @"<!--.*?-->|<script\b.*?</script>|<style\b.*?</style>", "", options, MatchLimit);
        visible = WebUtility.HtmlDecode(Regex.Replace(visible, @"<[^>]*>", " ", options, MatchLimit));
        var label = Regex.Match(visible,
            @"(?:\bbattery(?:\s+(?:level|remaining|percent(?:age)?))?|배터리(?:\s*잔량)?|バッテリー(?:残量)?)\s*[:：]?\s*(\d{1,3})\s*%",
            options, MatchLimit);
        return label.Success && int.TryParse(label.Groups[1].Value, out int value) && value <= 100 ? value : null;
    }

    private static int? JsonLevel(JsonElement fields, bool insideBattery)
    {
        if (fields.ValueKind != JsonValueKind.Object) return null;
        foreach (var p in fields.EnumerateObject())
        {
            string key = p.Name.ToLowerInvariant().Replace("_", "");
            if (p.Value.ValueKind == JsonValueKind.Object && key is "status" or "data" or "battery")
            {
                if (JsonLevel(p.Value, key == "battery") is int found) return found;
                continue;
            }
            if (key is not ("batterypercent" or "batterypercentage" or "batterypct" or "battpct")
                && !(insideBattery && key is "percent" or "percentage" or "pct")
                && !(key == "battery" && p.Value.ValueKind == JsonValueKind.String && p.Value.GetString()!.EndsWith('%'))) continue;
            if (int.TryParse(p.Value.ToString().TrimEnd('%'), out int value) && value is >= 0 and <= 100) return value;
        }
        return null;
    }
}
