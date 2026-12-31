using System.IO;
using System.Windows;
using System.Windows.Controls;
using BatteryCheck;
using BatteryCheck.Desktop;

internal static partial class Program
{
    private static void CheckLocalFiles(string directory)
    {
        var tracker = new Reading("Nare", "Wi-Fi", 85, "") { Id = "network:nare", Traits = DeviceTraits.Vr };
        var settings = new WidgetSettings();
        settings.Remember([tracker]);
        Check(!settings.VisibleReadings([tracker]).Any(), "do not show stale Nare data without opt-in");
        settings.EnableNarePolling = true;
        Check(settings.VisibleReadings([tracker]).Single().Device == tracker, "Nare opt-in");
        settings.DetectVr = false;
        Check(!settings.VisibleReadings([tracker]).Any(), "VR opt-out overrides Nare");

        string root = Directory.CreateDirectory(Path.Combine(directory, "privacy", Path.GetRandomFileName())).FullName;
        string file = Path.Combine(root, "SETTINGS.JSON");
        string assets = Directory.CreateDirectory(Path.Combine(root, "assets")).FullName;
        string updates = Directory.CreateDirectory(Path.Combine(root, "Updates")).FullName;
        string child = Directory.CreateDirectory(Path.Combine(assets, "unrelated")).FullName;
        string original = Path.Combine(root, "original.png");
        string[] keep = [original, Path.Combine(child, "other.jpg"), Path.Combine(assets, "notes.txt"),
            Path.Combine(updates, "other.msi"), Path.Combine(updates, "other.partial"), Path.Combine(root, "settings.old.tmp")];
        string[] remove = [file, file + ".tmp", Path.Combine(root, $"settings.{Guid.NewGuid():N}.tmp"),
            Path.Combine(assets, "saved.PNG"), Path.Combine(updates, "BatteryCheck-1.1.41-win-x64.msi"),
            Path.Combine(updates, $"{Guid.NewGuid():N}.partial")];
        foreach (string path in keep.Concat(remove)) File.WriteAllText(path, "sample");
        File.WriteAllText(file, """{"EnableNarePolling":false,"EnableNarePolling":true}""");
        Check(!WidgetSettings.Load(file).EnableNarePolling, "ambiguous settings cannot enable HTTP");
        Check(new WidgetSettings { WidgetImage = new Artwork { Path = original } }.Save(file), "prepare deletion");
        Check(!AppDataFiles.DeleteUserData(original) && keep.Concat(remove).All(File.Exists),
            "reject unexpected settings filename without deleting data");
        foreach (string invalid in new[] { "relative", @"\\example.invalid\share\BatteryCheck", @"\\?\C:\test" })
        {
            try { AppDataFiles.EnsureLocalDirectory(invalid); }
            catch (IOException) { continue; }
            throw new InvalidOperationException("Expected rejection of non-local or device directory");
        }
        using (var locked = File.OpenRead(file))
            Check(!AppDataFiles.DeleteUserData(file) && File.Exists(file), "report incomplete cleanup when locked");
        Check(AppDataFiles.DeleteUserData(file) && remove.All(path => !File.Exists(path)) && keep.All(File.Exists),
            "only app-owned files removed, external images and subdirectories untouched");
        Check(AppDataFiles.DeleteUserData(file), "repeated cleanup is safe");
        Console.WriteLine("Local app data paths, partial deletion, retry and preservation checks passed.");
    }

    private static void CheckDeleteAndExit(string directory)
    {
        string root = Directory.CreateDirectory(Path.Combine(directory, "privacy", Path.GetRandomFileName())).FullName;
        string file = Path.Combine(root, "settings.json");
        Check(new WidgetSettings { Topmost = false, ShowUpdateIndicator = false }.Save(file), "create isolated settings");
        var widget = new MainWindow(file, monitorDevices: false)
            { ShowInTaskbar = false, ShowActivated = false, Opacity = 0 };
        Exception? error = null;
        static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        widget.Loaded += (_, _) =>
        {
            _ = widget.Dispatcher.InvokeAsync(() =>
            {
                var dialog = widget.OwnedWindows.OfType<SettingsWindow>().Single();
                try
                {
                    dialog.OtherTab.IsChecked = true;
                    Click(dialog.DeleteDataButton);
                    Check(File.Exists(file), "confirmation required before deletion");
                    Click(dialog.ConfirmResetButton);
                    Check(dialog.DeleteDataRequested && !dialog.ResetAllRequested, "deletion is separate from reset");
                }
                catch (Exception ex) { error = ex; dialog.Close(); }
            });
            Click(widget.Options);
            if (widget.IsVisible)
            {
                error ??= new InvalidOperationException("The widget did not close after deleting user data.");
                widget.Close();
            }
        };
        widget.ShowDialog();
        if (error != null) throw error;
        Check(!File.Exists(file), "confirmed delete and exit does not recreate settings");
        Console.WriteLine("Confirmed app data deletion and exit passed.");
    }
}
