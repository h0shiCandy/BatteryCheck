using System.IO;
using System.Text.RegularExpressions;

namespace BatteryCheck.Desktop;

internal static class AppDataFiles
{
    internal static string Root => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
            Environment.SpecialFolderOption.DoNotVerify), "BatteryCheck");

    // Walk from the drive down so no component can redirect a later lookup.
    internal static void EnsureLocalDirectory(string directory)
    {
        if (!Path.IsPathFullyQualified(directory) || !char.IsAsciiLetter(directory[0]) || directory[1] != ':' ||
            directory.AsSpan(2).Contains(':'))
            throw new IOException("Expected an absolute local drive path.");
        string path = Path.GetFullPath(directory);
        if (new DriveInfo(path[..3]).DriveType is not (DriveType.Fixed or DriveType.Removable or DriveType.Ram or DriveType.CDRom))
            throw new IOException("App data must be on a local drive.");
        for (int i = path.IndexOf(Path.DirectorySeparatorChar, 3); i >= 0; i = path.IndexOf(Path.DirectorySeparatorChar, i + 1))
            if (!CheckDirectory(path[..i])) return;
        CheckDirectory(path);
    }

    private static bool CheckDirectory(string path)
    {
        FileAttributes attributes;
        try { attributes = File.GetAttributes(path); }
        catch (Exception e) when (e is DirectoryNotFoundException or FileNotFoundException) { return false; }
        if ((attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != FileAttributes.Directory)
            throw new IOException("Expected a directory without a reparse point.");
        return true;
    }

    // Never take a deletion target from a setting or an image path. Do not recurse,
    // follow links or remove arbitrary files from the installation or data folders.
    internal static bool DeleteUserData(string? settingsFile)
    {
        string? root = settingsFile == null ? Root : Path.GetDirectoryName(settingsFile);
        if (root == null || (settingsFile != null &&
            !string.Equals(Path.GetFileName(settingsFile), "settings.json", StringComparison.OrdinalIgnoreCase))) return false;
        try { EnsureLocalDirectory(root); }
        catch (Exception e) when (IsFileError(e)) { return false; }

        bool complete = true;
        const RegexOptions options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        Clean(root, name => Regex.IsMatch(name, @"\Asettings(?:\.json(?:\.tmp)?|\.[0-9a-f]{32}\.tmp)\z", options));
        Clean(Path.Combine(root, "assets"), ArtworkFiles.IsImageFile);
        Clean(Path.Combine(root, "Updates"), name => Regex.IsMatch(name,
            @"\A(?:BatteryCheck-[0-9]{1,3}\.[0-9]{1,3}\.[0-9]{1,5}-win-x64\.msi|[0-9a-f]{32}\.partial)\z", options));
        return complete;

        void Clean(string directory, Func<string, bool> owned)
        {
            try
            {
                EnsureLocalDirectory(directory);
                if (!CheckDirectory(directory)) return;
                foreach (var file in new DirectoryInfo(directory).EnumerateFiles())
                {
                    if (!owned(file.Name)) continue;
                    try
                    {
                        if (file.Attributes.HasFlag(FileAttributes.ReparsePoint)) complete = false;
                        else file.Delete();
                    }
                    catch (Exception e) when (IsFileError(e)) { complete = false; }
                }
            }
            catch (Exception e) when (IsFileError(e)) { complete = false; }
        }
    }

    private static bool IsFileError(Exception e) =>
        e is IOException or UnauthorizedAccessException or System.Security.SecurityException;
}
