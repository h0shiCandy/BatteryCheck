using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using BatteryCheck;
using BatteryCheck.Desktop;

internal static partial class Program
{
    private static void CheckUpdateIndicator(string directory)
    {
        var current = ReleaseUpdater.CurrentVersion;
        var newer = new Version(current.Major, current.Minor, current.Build + 1);
        string file = Path.Combine(directory, Path.GetRandomFileName());
        foreach (var version in new[] { current, new Version(0, 0, 0), newer })
        {
            using var client = UpdateChecks.Client(version);
            var preferences = new WidgetSettings { Topmost = false, ShowManualRefresh = true };
            Check(preferences.Save(file), "save indicator test preferences");
            var widget = new MainWindow(file, new ReleaseUpdater(client, directory), monitorDevices: false)
                { ShowActivated = false, ShowInTaskbar = false, Opacity = 0 };
            Exception? error = null;
            widget.Loaded += async (_, _) =>
            {
                try
                {
                    await Task.Yield();
                    var icon = widget.UpdateIndicator;
                    Check(icon.IsVisible == (version > current), "only a newer release shows the header icon");
                    Check(widget.ScheduledUpdateInterval == TimeSpan.FromHours(1), "hourly update check by default");
                    if (version <= current) return;
                    Check(AutomationProperties.GetName(icon) == Loc.F("OpenUpdate", newer), "accessible update action");
                    Check(widget.DownloadGlyph.HasAnimatedProperties == SystemParameters.ClientAreaAnimation,
                        "pulse follows the Windows animation preference");

                    widget.Notice.Visibility = Visibility.Collapsed;
                    static MainWindow.DisplayRow Device(string name, string kind, int level) =>
                        new(new DeviceSetting(), new Reading(name, "", level, "") { Kind = kind, Traits = DeviceTraits.Radio24 }, true);
                    widget.Batteries.ItemsSource = new[] { Device("헤드셋", "headset", 66), Device("마우스", "mouse", 70) };
                    Snapshot(widget, Path.Combine(directory, "update-indicator.png"));

                    static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    void Edit(Button button, bool enabled, int? interval = null)
                    {
                        _ = widget.Dispatcher.InvokeAsync(() =>
                        {
                            var dialog = widget.OwnedWindows.OfType<SettingsWindow>().Single();
                            try
                            {
                                if (button == icon) Check(dialog.OtherTab.IsChecked == true, "icon opens Other options");
                                else dialog.OtherTab.IsChecked = true;
                                dialog.ShowUpdateIndicator.IsChecked = enabled;
                                if (interval.HasValue) dialog.UpdateInterval.SelectedValue = interval.Value;
                                Click(dialog.SaveButton);
                            }
                            catch (Exception ex) { error = ex; dialog.Close(); }
                        });
                        Click(button);
                        if (error != null) throw error;
                    }
                    Edit(icon, true, 15);
                    Check(widget.ScheduledUpdateInterval == TimeSpan.FromMinutes(15), "saving reschedules without restart");
                    Edit(icon, false);
                    Check(widget.ScheduledUpdateInterval == null, "disable stops update checks");
                    Check(!icon.IsVisible && !widget.DownloadGlyph.HasAnimatedProperties, "disable hides and stops pulse");
                    Edit(widget.Options, true);
                    await Task.Yield();
                    Check(icon.IsVisible, "enable rechecks the release");
                    Check(widget.ScheduledUpdateInterval == TimeSpan.FromMinutes(15), "re-enable retains update frequency");
                }
                catch (Exception ex) { error = ex; }
                finally { widget.Close(); }
            };
            widget.ShowDialog();
            if (error != null) throw error;
        }
        File.Delete(file);
        Console.WriteLine("Widget update indicator, reduced motion, navigation and opt-out passed.");
    }
}
