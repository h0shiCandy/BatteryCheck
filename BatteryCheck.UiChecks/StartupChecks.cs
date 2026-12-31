using BatteryCheck.Desktop;

internal static class StartupChecks
{
    private static void Reject(Action action)
    {
        try { action(); }
        catch (InvalidOperationException) { return; }
        throw new InvalidOperationException("Unsafe startup command accepted.");
    }

    internal static void Run()
    {
        const string path = @"C:\내 프로그램\Battery Check\BatteryCheck.exe";
        string command = StartupRegistration.CommandFor(path);
        if (command != $"\"{path}\"" || StartupRegistration.Matches(null, command) ||
            !StartupRegistration.Matches(command.ToLowerInvariant(), command))
            throw new InvalidOperationException("Startup path quoting or registration state failed.");

        Reject(() => StartupRegistration.CurrentUser.IsEnabled()); // UiChecks cannot act as the desktop app.
        foreach (var host in new[] { null, "BatteryCheck.exe", @"C:\dotnet.exe", @"C:\BatteryCheck.UiChecks.exe" })
            Reject(() => StartupRegistration.CommandFor(host));
        var limit = path.Insert(3, new string('x', 258 - path.Length));
        if (StartupRegistration.CommandFor(limit).Length != 260)
            throw new InvalidOperationException("Windows Run command length check failed.");
        Reject(() => StartupRegistration.CommandFor(limit.Insert(3, "x")));

        foreach (var other in new object[] { "", path, command + " /other", "\"D:\\BatteryCheck.exe\"", 42 })
            Reject(() => StartupRegistration.Matches(other, command));
        Console.WriteLine("Startup command, host and registration ownership checks passed.");
    }
}
