using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace BatteryCheck.Desktop;

internal sealed class ReleaseUpdater(HttpClient client, string directory)
{
    private const string Repository = "h0shiCandy/BatteryCheck";
    private const string Latest = $"https://api.github.com/repos/{Repository}/releases/latest";
    private const int MaxInstallerBytes = 256 * 1024 * 1024;
    private static readonly HttpClient Shared = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false, UseCookies = false, PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    });
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower, AllowDuplicateProperties = false
    };

    internal ReleaseUpdater() : this(Shared, Path.Combine(AppDataFiles.Root, "Updates")) { }

    private static readonly Version AssemblyVersion = typeof(ReleaseUpdater).Assembly.GetName().Version!;
    internal static Version CurrentVersion { get; } = new(AssemblyVersion.Major, AssemblyVersion.Minor, AssemblyVersion.Build);

    private sealed record Metadata(string? TagName, bool? Draft, bool? Prerelease, Asset?[]? Assets);
    private sealed record Asset(string? Name, string? BrowserDownloadUrl, string? State, long Size, string? Digest);
    internal sealed record Release(Version Version, long Size = 0, string? Digest = null,
        long ChecksumSize = 0, string? ChecksumDigest = null)
    {
        internal string Name => $"BatteryCheck-{Version}-win-x64.msi";
        internal string Url => $"https://github.com/{Repository}/releases/download/v{Version}/{Name}";
    }

    internal sealed record DownloadedInstaller(string Path, long Size, string Digest)
    {
        internal void OpenVerified(Action<string> launch)
        {
            // Saving the options can take time. Check the actual file again and keep
            // write and delete sharing disabled until the shell has accepted the path.
            AppDataFiles.EnsureLocalDirectory(System.IO.Path.GetDirectoryName(Path)!);
            if ((File.GetAttributes(Path) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Unexpected installer link.");
            using var file = new FileStream(Path, FileMode.Open, FileAccess.Read, FileShare.Read,
                65536, FileOptions.SequentialScan);
            if (file.Length != Size || !Digest.Equals(Convert.ToHexString(SHA256.HashData(file)),
                    StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Installer changed after download.");
            launch(Path);
        }
    }

    internal async Task<Release> CheckAsync(CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        var bytes = await ReadSmallAsync(Latest, 1024 * 1024, timeout.Token).ConfigureAwait(false);
        Metadata? info;
        try { info = JsonSerializer.Deserialize<Metadata>(bytes, Json); }
        catch (JsonException e) { throw new InvalidDataException("Invalid GitHub release.", e); }
        if (info is not { Draft: false, Prerelease: false, TagName: { } tag } ||
            !tag.StartsWith('v') || !Version.TryParse(tag.AsSpan(1), out var version) ||
            version is not { Major: <= 255, Minor: <= 255, Build: >= 0 and <= 65535, Revision: -1 } ||
            tag != $"v{version}")
            throw new InvalidDataException("Invalid release version.");

        var release = new Release(version);
        if (version <= CurrentVersion) return release;
        (long Size, string Digest) Require(string suffix, long limit)
        {
            var matches = info.Assets?.Where(a => a?.Name == release.Name + suffix).ToArray();
            if (matches is not [{ State: "uploaded", Size: > 0 } asset] || asset.Size > limit ||
                asset.BrowserDownloadUrl != release.Url + suffix ||
                asset.Digest is not { } digest || !digest.StartsWith("sha256:", StringComparison.Ordinal) ||
                !IsHash(digest[7..]))
                throw new InvalidDataException("Invalid release asset.");
            return (asset.Size, digest[7..]);
        }
        var installer = Require("", MaxInstallerBytes);
        var checksum = Require(".sha256", 4096);
        return new Release(version, installer.Size, installer.Digest, checksum.Size, checksum.Digest);
    }

    internal async Task<DownloadedInstaller> DownloadAsync(Release release, CancellationToken cancellationToken,
        IProgress<int>? progress = null)
    {
        if (release.Version <= CurrentVersion || release.Size is <= 0 or > MaxInstallerBytes ||
            release.ChecksumSize is <= 0 or > 4096 ||
            release.Digest is not { } digest || release.ChecksumDigest is not { } checksumDigest)
            throw new InvalidDataException("No verified release metadata.");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(10));
        var token = timeout.Token;
        var checksum = await ReadSmallAsync(release.Url + ".sha256", release.ChecksumSize, token).ConfigureAwait(false);
        var line = Encoding.ASCII.GetString(checksum);
        if (line.EndsWith("\r\n", StringComparison.Ordinal)) line = line[..^2];
        else if (line.EndsWith('\n')) line = line[..^1];
        if (checksum.Length != release.ChecksumSize ||
            !checksumDigest.Equals(Convert.ToHexString(SHA256.HashData(checksum)), StringComparison.OrdinalIgnoreCase) ||
            line.Length < 64 || !digest.Equals(line[..64], StringComparison.OrdinalIgnoreCase) ||
            line[64..] != "  " + release.Name)
            throw new InvalidDataException("Invalid installer checksum.");

        using var response = await GetAsync(release.Url, token).ConfigureAwait(false);
        if (response.Content.Headers.ContentLength is long size && size != release.Size)
            throw new InvalidDataException("Unexpected installer size.");
        using var source = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        var folder = Path.GetFullPath(directory);
        AppDataFiles.EnsureLocalDirectory(folder);
        Directory.CreateDirectory(folder);
        AppDataFiles.EnsureLocalDirectory(folder);
        var path = Path.Combine(folder, release.Name);
        var staging = Path.Combine(folder, $"{Guid.NewGuid():N}.partial");
        try
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using (var output = new FileStream(staging, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                65536, FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                var buffer = new byte[65536];
                long total = 0;
                int previous = -1;
                while (true)
                {
                    int count = await source.ReadAsync(buffer, token).ConfigureAwait(false);
                    if (count == 0) break;
                    total += count;
                    if (total > release.Size) throw new InvalidDataException("Installer too large.");
                    hash.AppendData(buffer, 0, count);
                    await output.WriteAsync(buffer.AsMemory(0, count), token).ConfigureAwait(false);
                    int percent = Math.Min(99, (int)(total * 100 / release.Size));
                    if (percent != previous) progress?.Report(previous = percent);
                }
                if (total != release.Size || !Convert.ToHexString(hash.GetHashAndReset())
                    .Equals(digest, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Installer checksum mismatch.");

                // Mark the new file as an Internet download while its data stream is still locked.
                AppDataFiles.EnsureLocalDirectory(folder);
                File.WriteAllText(staging + ":Zone.Identifier", $"[ZoneTransfer]\r\nZoneId=3\r\nHostUrl={release.Url}\r\n");
            }

            token.ThrowIfCancellationRequested();
            if ((File.GetAttributes(staging) & FileAttributes.ReparsePoint) != 0 ||
                (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0))
                throw new InvalidDataException("Unexpected installer link.");
            File.Move(staging, path, overwrite: true);
            progress?.Report(100);
            return new DownloadedInstaller(path, release.Size, digest);
        }
        catch
        {
            try
            {
                AppDataFiles.EnsureLocalDirectory(folder);
                File.Delete(staging);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            throw;
        }
    }

    private static bool IsHash(string text) => text.Length == 64 && text.All(char.IsAsciiHexDigit);

    private async Task<byte[]> ReadSmallAsync(string url, long limit, CancellationToken token)
    {
        using var response = await GetAsync(url, token).ConfigureAwait(false);
        await response.Content.LoadIntoBufferAsync(limit, token).ConfigureAwait(false);
        return await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false);
    }

    private async Task<HttpResponseMessage> GetAsync(string url, CancellationToken token)
    {
        var target = new Uri(url);
        for (int redirects = 0; ; redirects++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, target);
            request.Headers.UserAgent.ParseAdd($"BatteryCheck/{CurrentVersion}");
            if (url == Latest) request.Headers.Accept.ParseAdd("application/vnd.github+json");
            var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token)
                .ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.OK) return response;
            using (response)
            {
                // Only release files redirect to GitHub's asset storage. Never follow arbitrary API URLs.
                if (url == Latest || redirects >= 3 || (int)response.StatusCode is not (301 or 302 or 303 or 307 or 308) ||
                    response.Headers.Location is not { IsAbsoluteUri: true, Scheme: "https", IsDefaultPort: true,
                        UserInfo: "", Host: "release-assets.githubusercontent.com" or "objects.githubusercontent.com"
                            or "github-releases.githubusercontent.com" } location)
                    throw new HttpRequestException("Failed to fetch release.", null, response.StatusCode);
                target = location;
            }
        }
    }
}
