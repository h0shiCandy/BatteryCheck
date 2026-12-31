namespace BatteryCheck;

// SteamVR and Baballonia are third-party installations. Check every directory
// before looking at its children, even when the path starts on a local volume.
internal static class LocalFile
{
    internal static bool IsDrivePath(string path) =>
        path.Length is >= 3 and < 32767 && char.IsAsciiLetter(path[0]) && path[1] == ':' && path[2] == '\\' &&
        !path.AsSpan(2).ContainsAny(':', '\0', '/');

    internal static bool IsRegular(string path)
    {
        try
        {
            if (!IsDrivePath(path) || !string.Equals(path, Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase) ||
                new DriveInfo(path[..3]).DriveType is not (DriveType.Fixed or DriveType.Removable))
                return false;
            for (int i = path.IndexOf('\\', 3); i >= 0; i = path.IndexOf('\\', i + 1))
                if ((File.GetAttributes(path[..i]) & FileAttributes.ReparsePoint) != 0) return false;
            return (File.GetAttributes(path) & (FileAttributes.ReparsePoint | FileAttributes.Directory)) == 0;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return false; }
    }
}
