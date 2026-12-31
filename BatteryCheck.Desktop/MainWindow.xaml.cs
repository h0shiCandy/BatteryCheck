using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Interop;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace BatteryCheck.Desktop;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<DisplayRow> visible = [];
    private BatteryMonitor? monitor;
    private CancellationTokenSource? lifetime;
    private Task running = Task.CompletedTask;
    private SettingsWindow? options;
    private HwndSource? source;
    private readonly WidgetPlacement placement;
    internal WidgetPlacement Placement => placement;
    internal bool IsRefreshing { get; private set; }
    internal int CompletedRefreshes { get; private set; }
    internal Task Monitoring => running;
    private readonly string? settingsFile;
    private readonly ReleaseUpdater? updater;
    private WidgetSettings settings;
    private IReadOnlyList<Reading> readings = [];
    internal IReadOnlyList<Reading> Readings => readings;
    private bool closed;
    private bool stopping;
    private bool deleteDataOnExit;

    public MainWindow() : this(null, new ReleaseUpdater()) { }

    internal MainWindow(string? settingsFile, ReleaseUpdater? updater = null, bool monitorDevices = true)
    {
        this.settingsFile = settingsFile;
        this.updater = updater;
        settings = WidgetSettings.Load(settingsFile);
        Loc.Apply(settings.Language);
        Theme.Apply(settings);
        InitializeComponent();
        if (monitorDevices) Loaded += (_, _) => RestartMonitoring();
        placement = new WidgetPlacement(this);
        var scale = settings.ScalePercent / 100d;
        WidgetScale.ScaleX = WidgetScale.ScaleY = scale;
        var area = SystemParameters.WorkArea;
        Width = Math.Min(342 * scale, area.Width);
        MaxHeight = Math.Min(740 * scale, area.Height);
        Left = settings.Left ?? (area.Right - Width - 20);
        Top = settings.Top ?? (area.Top + 20);
        ApplyOptions();
        Batteries.ItemsSource = visible;
        Closing += WindowClosing;
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.F5 && settings.ShowManualRefresh && !IsRefreshing) RestartMonitoring();
        };
    }

    private void ScreensChanged()
    {
        if (closed) return;
        var screens = WidgetPlacement.Screens();
        bool unlocked = settings.ValidateDisplay(screens);
        placement.Apply(settings);
        if (unlocked)
        {
            placement.Capture(settings);
            Persist();
        }
        options?.UpdateScreens(screens, placement.Current());
    }

    private void WindowLoaded(object sender, RoutedEventArgs e)
    {
        placement.ScreensChanged += ScreensChanged;
        placement.Attach();
        ScreensChanged();
        source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
        source?.AddHook(WindowMessage);
        SetUpdateNotifications(settings.ShowUpdateIndicator);
    }

    private nint WindowMessage(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        const int deviceChange = 0x219, nodesChanged = 7, powerBroadcast = 0x218, resumeAutomatic = 18;
        if (message == deviceChange && wParam == nodesChanged) monitor?.DevicesChanged();
        if (message == powerBroadcast && wParam == resumeAutomatic)
            Dispatcher.InvokeAsync(RestartMonitoring);
        return 0;
    }

    private async void WindowClosing(object? sender, CancelEventArgs e)
    {
        if (stopping) { e.Cancel = true; return; }
        if (closed) return;
        closed = true;
        SetUpdateNotifications(false);
        placement.Dispose();
        source?.RemoveHook(WindowMessage);
        lifetime?.Cancel();
        // The session and callbacks can no longer save a device snapshot after deletion.
        if (deleteDataOnExit && !AppDataFiles.DeleteUserData(settingsFile))
            MessageBox.Show(this, Loc.T("DeleteIncomplete"), Loc.T("LocalData"),
                MessageBoxButton.OK, MessageBoxImage.Warning);
        if (!running.IsCompleted)
        {
            e.Cancel = true;
            stopping = true;
            await Task.Yield();
            Hide();
            await FinishSession(running, lifetime);
            stopping = false;
            Close();
        }
        else lifetime?.Dispose();
    }

    private static async Task FinishSession(Task work, CancellationTokenSource? scope)
    {
        try { await work.WaitAsync(TimeSpan.FromSeconds(5)); }
        catch (TimeoutException) when (!work.IsCompleted)
        {
            // The old session cannot publish. Let the other devices resume even if
            // one driver stalls, and keep its token alive until it finally exits.
            _ = work.ContinueWith(_ => scope?.Dispose(), TaskScheduler.Default);
            return;
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
        scope?.Dispose();
    }

    private void RefreshClicked(object sender, RoutedEventArgs e)
    {
        if (settings.ShowManualRefresh && !IsRefreshing) RestartMonitoring();
    }
    private void CloseClicked(object sender, RoutedEventArgs e) => Close();

    private void ToggleTheme(object sender, RoutedEventArgs e)
    {
        settings.IsDark = !settings.IsDark;
        Theme.Apply(settings);
        ApplyOptions();
        Persist();
    }

    private void DragHeader(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed) return;
        DragMove();
        placement.Capture(settings);
        Persist();
    }

    private void OptionsClicked(object sender, RoutedEventArgs e)
    {
        if (options != null || closed) return;
        placement.Capture(settings);
        var copy = settings.Copy();
        var dialog = new SettingsWindow(copy, readings, settingsFile, placement.Current(), updater)
            { Owner = this, Topmost = Topmost, Opacity = Opacity, ShowActivated = ShowActivated };
        options = dialog;
        dialog.ReleaseChecked += ReleaseChecked;
        if (sender == UpdateIndicator) dialog.OpenUpdates();
        dialog.RefreshRequested += RestartMonitoring;
        dialog.PlacementChanged += () => placement.Apply(copy);
        dialog.ArtworkChanged += () => Wallpaper.Apply(copy);
        dialog.SetRefreshing(IsRefreshing);
        bool wasVrEnabled = settings.DetectVr;
        bool wasPollingNare = settings.EnableNarePolling;
        bool privacySaveFailed = false;
        int previousInterval = settings.UpdateIntervalMinutes;
        try
        {
            if (dialog.ShowDialog() == true)
            {
                if (dialog.DeleteDataRequested)
                {
                    deleteDataOnExit = true;
                    Close();
                    return;
                }
                settings = dialog.ResetAllRequested ? new WidgetSettings() : copy;
                if (dialog.ResetAllRequested) settings.Remember(readings);
                if (settings.Language != Loc.Language)
                {
                    Loc.Apply(settings.Language);
                    visible.Clear();
                }
                settings.ValidateDisplay(WidgetPlacement.Screens());
                placement.Apply(settings, dialog.ResetPosition || dialog.ResetAllRequested);
                if (!dialog.ResetAllRequested) placement.Capture(settings);
                readings = readings.Where(d => settings.AllowsDevice(d.Id, d.Traits)).ToArray();
                RenderRows();
                bool saved = Persist();
                if (!saved && (wasVrEnabled && wasPollingNare) != (settings.DetectVr && settings.EnableNarePolling))
                {
                    // Never start HTTP polling on an unsaved opt-in. An opt-out still
                    // stops the current session even when the disk is not writable.
                    settings.EnableNarePolling = false;
                    privacySaveFailed = true;
                }
                if (saved && dialog.VerifiedInstaller is { } installer && OpenInstaller(installer))
                {
                    Close();
                    return;
                }
            }
        }
        finally
        {
            dialog.RefreshRequested -= RestartMonitoring;
            dialog.ReleaseChecked -= ReleaseChecked;
            options = null;
            if (!closed)
            {
                Theme.Apply(settings);
                ApplyOptions();
                SetUpdateNotifications(settings.ShowUpdateIndicator, previousInterval != settings.UpdateIntervalMinutes);
                if (dialog.DialogResult != true) placement.Apply(settings);
            }
        }
        if (lifetime != null && (wasVrEnabled != settings.DetectVr ||
            (settings.DetectVr && wasPollingNare != settings.EnableNarePolling)))
            RestartMonitoring();
        if (privacySaveFailed)
            MessageBox.Show(this, Loc.T("NareSaveFailed"), Loc.T("NarePolling"),
                MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private bool OpenInstaller(ReleaseUpdater.DownloadedInstaller installer)
    {
        try
        {
            installer.OpenVerified(static path =>
            {
                // Keep the normal Windows shell and security prompts.
                using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path)
                {
                    UseShellExecute = true, Verb = "open", ErrorDialog = false
                });
            });
            return true;
        }
        catch (Exception e) when (e is System.IO.InvalidDataException or System.IO.IOException or
                                    UnauthorizedAccessException or System.Security.Cryptography.CryptographicException)
        {
            MessageBox.Show(this, Loc.T("VerificationFailed"), Loc.T("Updates"),
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException)
        {
            MessageBox.Show(this, Loc.F("LaunchFailed", installer.Path), Loc.T("Updates"),
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
    }

    private bool Persist()
    {
        if (deleteDataOnExit) return false;
        if (settings.Save(settingsFile)) return true;
        ShowNotice(Loc.T("SaveFailed"));
        return false;
    }

    private void ApplyOptions()
    {
        Wallpaper.Apply(settings);
        Topmost = settings.Topmost;
        ThemeToggle.Visibility = settings.ShowThemeToggle ? Visibility.Visible : Visibility.Collapsed;
        ThemeSymbol.SetResourceReference(System.Windows.Shapes.Path.DataProperty, settings.IsDark ? "SunIcon" : "MoonIcon");
        ThemeToggle.ToolTip = Loc.T(settings.IsDark ? "SwitchLight" : "SwitchDark");
        System.Windows.Automation.AutomationProperties.SetName(ThemeToggle, (string)ThemeToggle.ToolTip);
        Refresh.Visibility = settings.ShowManualRefresh ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SetRefreshing(bool value)
    {
        IsRefreshing = value;
        Refresh.IsEnabled = !value;
        options?.SetRefreshing(value);
    }

    private async void RestartMonitoring()
    {
        if (closed) return;
        var previous = lifetime;
        var scope = lifetime = new CancellationTokenSource();
        SetRefreshing(true);
        previous?.Cancel();
        await FinishSession(running, previous);
        if (closed || lifetime != scope) return;

        // Keep the current snapshot visible until a replacement session has answered.
        bool replacing = readings.Count > 0;
        monitor = new BatteryMonitor(settings.DetectVr, (snapshot, ready) =>
        {
            if (scope.IsCancellationRequested) return;
            Dispatcher.InvokeAsync(() =>
            {
                if (closed || scope != lifetime || (!ready && replacing)) return;
                if (ready && IsRefreshing)
                {
                    CompletedRefreshes++;
                    SetRefreshing(false);
                }
                if (!ready && !snapshot.Any(WidgetSettings.HasBattery)) return;
                readings = snapshot;
                bool changed = settings.Remember(readings);
                RenderRows();
                options?.UpdateReadings(readings);
                if (changed) Persist();
            });
        }, settings.EnableNarePolling);
        running = monitor.RunAsync(scope.Token);
    }

    private void RenderRows()
    {
        // Preserve unaffected items, scroll position and progress bars across updates.
        int index = 0;
        var selected = settings.VisibleReadings(readings).ToArray();
        var ids = selected.Select(row => row.Device.Id).ToHashSet();
        for (int i = visible.Count - 1; i >= 0; i--)
            if (!ids.Contains(visible[i].Device.Id)) visible.RemoveAt(i);
        foreach (var (preference, device) in selected)
        {
            int at = index;
            while (at < visible.Count && visible[at].Device.Id != device.Id) at++;
            if (at == visible.Count)
                visible.Insert(index, new DisplayRow(preference, device, settings.ShowDeviceTraits));
            else
            {
                if (at != index) visible.Move(at, index);
                var current = visible[index];
                if (current.Device != device || current.Alias != preference.Alias ||
                    current.ShowDeviceTraits != settings.ShowDeviceTraits)
                    visible[index] = new DisplayRow(preference, device, settings.ShowDeviceTraits);
            }
            index++;
        }
        Notice.Visibility = Visibility.Collapsed;
        if (!Batteries.HasItems)
            ShowNotice(settings.Devices.Any(d => d.Visible && settings.AllowsDevice(d.Id, d.Traits))
                ? Loc.T("NoBattery") : Loc.T("ChooseDevices"));
    }

    private void ShowNotice(string message)
    {
        Notice.Text = message;
        Notice.Visibility = Visibility.Visible;
    }

    internal sealed class DisplayRow(DeviceSetting preference, Reading device, bool showDeviceTraits)
    {
        public Reading Device => device;
        public string Alias { get; } = preference.Alias;
        public string Name => string.IsNullOrWhiteSpace(Alias) ? Loc.DeviceName(device.Name, device.Id) : Alias;
        public bool ShowDeviceTraits => showDeviceTraits;
        public IEnumerable<TraitBadge> Badges => TraitBadge.For(device.Traits);
        public string Detail => $"{Loc.DeviceName(device.Name, device.Id)}  ·  {Loc.DeviceText(device.Connection)}\n{Loc.DeviceText(device.Status)}";
        public string Label => $"{Amount}%";
        public int Amount => device.Percent!.Value;
        public Visibility Charging => device.IsCharging == true ? Visibility.Visible : Visibility.Collapsed;
        public bool Low => Amount <= 25;
        public bool Critical => Amount <= 10;
        public Geometry Icon => Geometry.Parse(device.Kind switch
        {
            "mouse" => "M 10,1 C 5,1 3,4 3,9 L 3,12 C 3,22 17,22 17,12 L 17,9 C 17,4 15,1 10,1 Z M 10,5 V 8",
            "headset" => "M 2,13 V 9 A 8,8 0 0 1 18,9 V 13 M 2,10 H 6 V 17 H 4 Q 2,17 2,15 Z M 18,10 H 14 V 17 H 16 Q 18,17 18,15 Z",
            "nare" => "M 2,3 Q 2,1 5,1 H 15 Q 18,1 18,3 V 11 Q 18,15 10,19 Q 2,15 2,11 Z M 5,7 L 8,8 M 15,7 L 12,8 M 8,13 Q 10,14 12,13",
            "vr" => "M 4,4 H 16 Q 19,4 19,7 V 13 Q 19,16 16,16 H 13 L 10,13 L 7,16 H 4 Q 1,16 1,13 V 7 Q 1,4 4,4 Z M 5,9 H 8 M 12,9 H 15",
            "tracker" => "M 10,1 A 9,9 0 1 1 9.99,1 M 10,6 A 4,4 0 1 1 9.99,6 M 10,1 V 4 M 2,14 L 5,12 M 18,14 L 15,12",
            "controller" => "M 10,1 A 7,6 0 1 1 9.99,1 M 6,12 L 4,17 Q 4,20 9,18 L 12,13 M 7,6 H 9 M 12,8 H 13",
            "bluetooth" => "M 4,5 L 15,15 9,19 9,1 15,5 4,15",
            "network" => "M 1,6 Q 10,-1 19,6 M 4,10 Q 10,5 16,10 M 7,14 Q 10,11 13,14 M 10,17 V 18",
            "gamepad" => "M 5,4 H 15 Q 18,4 19,13 Q 19,18 15,15 L 13,13 H 7 L 5,15 Q 1,18 1,13 Q 2,4 5,4 Z M 4,9 H 8 M 6,7 V 11 M 13,10 H 13.5 M 15,8 H 15.5",
            _ => "M 2,4 H 18 Q 19,4 19,5 V 15 Q 19,16 18,16 H 2 Q 1,16 1,15 V 5 Q 1,4 2,4 Z M 7,19 H 13 M 10,16 V 19"
        });
    }
}
