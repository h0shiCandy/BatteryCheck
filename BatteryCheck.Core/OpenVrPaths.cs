using System.Diagnostics;
using System.Text.Json;

namespace BatteryCheck;

internal static partial class OpenVrScan
{
    private static (Process Server, string Library)? FindInstallation(Process[] servers)
    {
        using var current = Process.GetCurrentProcess();
        var paths = new string?[servers.Length];
        for (int i = 0; i < servers.Length; i++)
        {
            try
            {
                var server = servers[i];
                if (server.SessionId != current.SessionId || server.HasExited) continue;
                using var module = server.MainModule;
                paths[i] = module?.FileName;
            }
            catch (Exception e) when (IsRuntimeError(e)) { /* Exited or inaccessible. */ }
        }

        if (paths.All(path => path is null)) return null;
        foreach (var root in InstallationRoots())
        {
            if (MatchInstallation(root, paths) is not { } match) continue;
            if (LocalFile.IsRegular(paths[match.Index]!) && LocalFile.IsRegular(match.Library))
                return (servers[match.Index], match.Library);
        }
        return null;
    }

    private static IEnumerable<string> InstallationRoots()
    {
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        yield return Path.Combine(programFiles, @"Steam\steamapps\common\SteamVR");

        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        using var document = ReadSettings(Path.Combine(appData, @"openvr\openvrpaths.vrpath"));
        if (document is null || !document.RootElement.TryGetProperty("runtime", out var entries) ||
            entries.ValueKind != JsonValueKind.Array) yield break;
        foreach (var entry in entries.EnumerateArray())
            if (entry.ValueKind == JsonValueKind.String) yield return entry.GetString()!;
    }

    // A registration alone never authorizes a file lookup. Match the running image
    // first, including for the default installation, and retain its process handle.
    internal static (int Index, string Library)? MatchInstallation(string root, string?[] servers)
    {
        root = root.Replace('/', '\\').TrimEnd('\\');
        if (!LocalFile.IsDrivePath(root) || !root.EndsWith(@"\steamapps\common\SteamVR", StringComparison.OrdinalIgnoreCase))
            return null;

        var expected = Path.Combine(root, @"bin\win64\vrserver.exe");
        int index = Array.FindIndex(servers, path => string.Equals(path, expected, StringComparison.OrdinalIgnoreCase));
        if (index < 0) return null;
        // Preserve the spelling reported by Windows, including on case-sensitive volumes.
        var actual = servers[index]![..root.Length];
        if (!string.Equals(actual, Path.GetFullPath(actual), StringComparison.OrdinalIgnoreCase)) return null;
        var arch = Environment.Is64BitProcess ? "win64" : "win32";
        return (index, Path.Combine(actual, "bin", arch, "openvr_api.dll"));
    }

    private static JsonDocument? ReadSettings(string path)
    {
        if (!LocalFile.IsRegular(path)) return null;
        using var file = File.OpenRead(path);
        return ParseSettings(file);
    }

    internal static JsonDocument? ParseSettings(Stream source)
    {
        // Bound both SteamVR JSON files using the length of the open handle.
        long length = source.Length;
        if (length is <= 0 or > 1024 * 1024) return null;
        var bytes = new byte[(int)length];
        source.ReadExactly(bytes);
        return JsonDocument.Parse(bytes);
    }
}
