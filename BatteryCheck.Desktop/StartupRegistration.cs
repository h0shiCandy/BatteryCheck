using System.IO;
using System.Reflection;
using System.Security;
using Microsoft.Win32;

namespace BatteryCheck.Desktop;

internal sealed record StartupRegistration(Func<bool> IsEnabled, Action<bool> SetEnabled)
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "BatteryCheck";

    // The Run value is the source of truth. Loading widget preferences must never
    // restore a registration the user removed outside Battery Check.
    internal static StartupRegistration CurrentUser { get; } = new(() => Access(null), enabled => Access(enabled));

    private static bool Access(bool? requested)
    {
        try
        {
            if (Assembly.GetEntryAssembly() != typeof(StartupRegistration).Assembly)
                throw new InvalidOperationException("Startup registration requires the desktop app.");
            string command = CommandFor(Environment.ProcessPath);
            using var key = requested == true
                ? Registry.CurrentUser.CreateSubKey(RunKey) ?? throw new IOException("Cannot create the Run key.")
                : Registry.CurrentUser.OpenSubKey(RunKey, writable: requested.HasValue);
            if (key == null) return false;

            bool current = Read(key, command);
            if (requested == null || requested == current) return current;
            if (requested.Value) key.SetValue(ValueName, command, RegistryValueKind.String);
            else key.DeleteValue(ValueName, throwOnMissingValue: false);
            if (Read(key, command) != requested)
                throw new InvalidOperationException("Windows did not apply the startup change.");
            return requested.Value;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException)
        {
            throw new InvalidOperationException("Cannot access Windows startup registration.", e);
        }
    }

    internal static string CommandFor(string? executable)
    {
        // Run commands, including both quotes, are limited to 260 characters.
        if (string.IsNullOrEmpty(executable) || executable.Length > 258 ||
            !Path.IsPathFullyQualified(executable) || executable.Contains('"') ||
            !string.Equals(Path.GetFileName(executable), "BatteryCheck.exe", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Unsupported startup executable.");
        return $"\"{executable}\"";
    }

    private static bool Read(RegistryKey key, string command)
    {
        // GetValue alone can return null even for an existing unsupported type.
        object? value = key.GetValue(ValueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        if (value == null && key.GetValueNames().Contains(ValueName, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("Cannot read the existing startup value.");
        return Matches(value, command);
    }

    internal static bool Matches(object? value, string command)
    {
        if (value == null) return false;
        if (value is string text && string.Equals(text, command, StringComparison.OrdinalIgnoreCase))
            return true;
        throw new InvalidOperationException("Another startup command already uses this name.");
    }
}
