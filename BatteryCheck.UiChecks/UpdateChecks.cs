using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BatteryCheck.Desktop;

internal static class UpdateChecks
{
    private const string Api = "https://api.github.com/repos/h0shiCandy/BatteryCheck/releases/latest";
    private const string Cdn = "https://release-assets.githubusercontent.com/example";
    private static readonly byte[] Sample = new byte[128 * 1024];

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Update check failed: " + message);
    }

    private sealed class FakeGitHub(Version version) : HttpMessageHandler
    {
        internal Func<string, string> Edit { get; init; } = text => text;
        internal string Redirect { get; init; } = Cdn;
        internal byte[] Installer { get; init; } = Sample;
        internal string? Checksum { get; init; }
        internal string? MissingDigestFor { get; init; }
        internal int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Requests++;
            Check(request.Method == HttpMethod.Get && request.Headers.UserAgent.Count > 0, "public GET");
            string name = $"BatteryCheck-{version}-win-x64.msi";
            string url = $"https://github.com/h0shiCandy/BatteryCheck/releases/download/v{version}/{name}";
            static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
            var checksum = Encoding.ASCII.GetBytes(Checksum ?? $"{Hash(Sample)}  {name}\r\n");
            object Asset(string suffix, byte[] contents) => new
            {
                name = name + suffix, browser_download_url = url + suffix, size = contents.Length,
                state = "uploaded", digest = suffix == MissingDigestFor ? null : "sha256:" + Hash(contents)
            };
            var response = new HttpResponseMessage(HttpStatusCode.OK);
            var target = request.RequestUri!.AbsoluteUri;
            if (target == Api)
            {
                var json = JsonSerializer.Serialize(new
                {
                    tag_name = $"v{version}", draft = false, prerelease = false,
                    assets = new[] { Asset(".sha256", checksum), Asset("", Sample) }
                });
                response.Content = new StringContent(Edit(json));
            }
            else if (target == url + ".sha256") response.Content = new ByteArrayContent(checksum);
            else if (target == url)
            {
                response.StatusCode = HttpStatusCode.Found;
                response.Headers.Location = new Uri(Redirect);
            }
            else if (target == Cdn) response.Content = new ByteArrayContent(Installer);
            else throw new InvalidOperationException("Unexpected request: " + target);
            return Task.FromResult(response);
        }
    }

    internal static HttpClient Client(Version version) => new(new FakeGitHub(version));

    private sealed class ProgressLog(CancellationTokenSource? cancel = null) : IProgress<int>
    {
        public readonly List<int> Values = [];
        public void Report(int value)
        {
            Values.Add(value);
            cancel?.Cancel();
        }
    }

    internal static void Run() => RunAsync().GetAwaiter().GetResult();

    private static async Task RunAsync()
    {
        string root = Path.GetFullPath(Path.Combine("obj", "ui-checks", "updates", Path.GetRandomFileName()));
        var current = ReleaseUpdater.CurrentVersion;
        var next = new Version(current.Major + 1, 0, 0);
        Check(current.Revision == -1, "three-part MSI version");

        async Task Reject<T>(FakeGitHub fake, bool download = false, CancellationToken token = default,
            IProgress<int>? progress = null) where T : Exception
        {
            using var client = new HttpClient(fake);
            var updater = new ReleaseUpdater(client, root);
            try
            {
                var release = await updater.CheckAsync(token);
                if (download) await updater.DownloadAsync(release, token, progress);
            }
            catch (T)
            {
                Check(!Directory.Exists(root) || !Directory.EnumerateFiles(root).Any(), "no failed or partial installer");
                return;
            }
            throw new InvalidOperationException($"Expected {typeof(T).Name}.");
        }

        foreach (var version in new[] { current, new Version(0, 0, 0) })
        {
            using var client = Client(version);
            var release = await new ReleaseUpdater(client, root).CheckAsync(default);
            Check(release.Version == version, "same or older stable version");
            await Reject<InvalidDataException>(new(version), download: true);
        }
        foreach (var edit in new Func<string, string>[]
        {
            _ => "{",
            json => json.Replace("false", "true"),
            json => json.Replace($"v{next}", $"v{next}-rc.1"),
            json => json.Replace($"v{next}", $"v{next}.0"),
            json => json.Replace("https://github.com/", "https://example.org/"),
            json => json.Replace(".sha256", ".missing"),
            json => json.Replace("\"digest\"", "\"missing\""),
            json => json.Replace("sha256:", "sha1:"),
            json => json.Replace("sha256:", "sha256:x"),
            json => json.Replace("131072", "500000000")
        }) await Reject<InvalidDataException>(new(next) { Edit = edit });
        foreach (var suffix in new[] { "", ".sha256" })
            await Reject<InvalidDataException>(new(next) { MissingDigestFor = suffix });

        await Reject<OperationCanceledException>(new(next), token: new CancellationToken(true));
        using var cancel = new CancellationTokenSource();
        var interrupted = new ProgressLog(cancel);
        await Reject<OperationCanceledException>(new(next), true, cancel.Token, interrupted);
        Check(interrupted.Values is [> 0 and < 100], "cancellation while writing");
        await Reject<HttpRequestException>(new(next) { Redirect = "https://example.org/example" }, download: true);
        await Reject<HttpRequestException>(new(next) { Redirect = Cdn.Replace("https:", "http:") }, download: true);
        await Reject<InvalidDataException>(new(next) { Checksum = "bad checksum" }, download: true);
        string sampleHash = Convert.ToHexStringLower(SHA256.HashData(Sample));
        string line = $"{sampleHash}  BatteryCheck-{next}-win-x64.msi\r\n";
        string checksumHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.ASCII.GetBytes(line)));
        var wrongChecksum = new FakeGitHub(next) { Edit = json => json.Replace(checksumHash, new string('0', 64)) };
        await Reject<InvalidDataException>(wrongChecksum, download: true);
        Check(wrongChecksum.Requests == 2, "changed checksum file stops before installer fetch");
        await Reject<InvalidDataException>(new(next) { Checksum = line.Replace(".msi", ".exe") }, download: true);
        await Reject<InvalidDataException>(new(next) { Checksum = line + "\n" }, download: true);
        var wrongDigest = new FakeGitHub(next) { Checksum = $"{new string('0', 64)}  BatteryCheck-{next}-win-x64.msi\n" };
        await Reject<InvalidDataException>(wrongDigest, download: true);
        Check(wrongDigest.Requests == 2, "GitHub digest mismatch stops before installer fetch");
        await Reject<InvalidDataException>(new(next) { Installer = [0] }, download: true);
        var corrupt = (byte[])Sample.Clone();
        corrupt[^1]++;
        await Reject<InvalidDataException>(new(next) { Installer = corrupt }, download: true);

        foreach (var checksum in new[] { line, line.Replace("\r\n", "\n") })
        {
            using var client = new HttpClient(new FakeGitHub(next) { Checksum = checksum });
            var updater = new ReleaseUpdater(client, root);
            var release = await updater.CheckAsync(default);
            var progress = new ProgressLog();
            var installer = await updater.DownloadAsync(release, default, progress);
            string path = installer.Path;
            Check(release.Version > current && path == Path.Combine(root, $"BatteryCheck-{next}-win-x64.msi") &&
                File.ReadAllBytes(path).SequenceEqual(Sample), "versioned verified installer");
            Check(File.ReadAllText(path + ":Zone.Identifier").Contains("ZoneId=3"), "Internet zone retained");
            Check(progress.Values is [> 0 and < 100, .., 100] && progress.Values.SequenceEqual(progress.Values.Order()),
                "monotonic download progress");

            bool launched = false;
            installer.OpenVerified(file =>
            {
                Check(file == path && File.ReadAllBytes(file).SequenceEqual(Sample), "readable at shell handoff");
                Expect<IOException>(() =>
                {
                    using var writer = File.Open(file, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
                }, "write blocked during shell handoff");
                Expect<IOException>(() => File.Delete(file), "delete blocked during shell handoff");
                launched = true;
            });
            Check(launched, "verified file passed to simulated launcher");

            void MustNotLaunch(string _) => throw new InvalidOperationException("Changed installer was launched.");
            File.WriteAllBytes(path, corrupt);
            Expect<InvalidDataException>(() => installer.OpenVerified(MustNotLaunch), "same-size change");
            File.WriteAllBytes(path, [0]);
            Expect<InvalidDataException>(() => installer.OpenVerified(MustNotLaunch), "truncated file");
            File.Delete(path);
            Expect<FileNotFoundException>(() => installer.OpenVerified(MustNotLaunch), "missing file");
        }
        Directory.Delete(root);
        Console.WriteLine("Release version, download origin, checksum, cancellation, staging and launch checks passed.");
    }

    private static void Expect<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Expected {typeof(T).Name} for {message}.");
    }
}
