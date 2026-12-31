using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

namespace BatteryCheck.Desktop;

public partial class SettingsWindow : Window
{
    private readonly WidgetSettings settings;
    private readonly string? settingsFile;
    private readonly HashSet<string> existingImages;
    private readonly ObservableCollection<DeviceRow> rows = [];
    private readonly ListCollectionView activeRows;

    public bool ResetPosition { get; private set; }
    internal bool ResetAllRequested { get; private set; }
    internal bool DeleteDataRequested { get; private set; }
    private bool confirmingDeletion;
    internal event Action? RefreshRequested;
    internal event Action? PlacementChanged;
    internal event Action? ArtworkChanged;

    internal SettingsWindow(WidgetSettings settings, IReadOnlyList<Reading> devices,
        string? settingsFile = null, DisplayInfo? currentScreen = null,
        ReleaseUpdater? updater = null, StartupRegistration? startup = null)
    {
        this.settings = settings;
        this.settingsFile = settingsFile;
        existingImages = settings.Images.Select(a => a.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        InitializeComponent();
        this.updater = updater;
        this.startup = startup ?? StartupRegistration.CurrentUser;
        ShowUpdateIndicator.IsChecked = settings.ShowUpdateIndicator;
        InitializeOtherOptions();
        LanguageChoices.SelectedValue = settings.Language;
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            if (DownloadPanel.IsVisible) download?.Cancel();
            else if (ResetConfirmation.IsVisible) DismissReset();
            else return;
            e.Handled = true;
        };
        Width = Math.Min(Width, SystemParameters.WorkArea.Width - 24);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height - 24);
        AppearanceView.Initialize(settings);
        OptionsWallpaper.Apply(settings.OptionsImage);
        AppearanceView.ArtworkChanged += () =>
        {
            OptionsWallpaper.Apply(settings.OptionsImage);
            SaveError.Visibility = Visibility.Collapsed;
            ArtworkChanged?.Invoke();
        };
        ScreenView.Initialize(settings, WidgetPlacement.Screens(), currentScreen);
        ScreenView.Changed += () => PlacementChanged?.Invoke();

        var current = devices.ToLookup(device => device.Id, StringComparer.OrdinalIgnoreCase);
        foreach (var setting in settings.Devices)
            rows.Add(new DeviceRow(setting, current[setting.Id].FirstOrDefault()));

        activeRows = new ListCollectionView(rows);
        DeviceList.ItemsSource = activeRows;
        DetectVr.IsChecked = settings.DetectVr;
        NarePolling.IsChecked = settings.EnableNarePolling;
        ShowUnknownDevices.IsChecked = settings.ShowUnknownDevices;
        ShowActiveRows();
        KeepOnTop.IsChecked = settings.Topmost;
        ShowManualRefresh.IsChecked = settings.ShowManualRefresh;
    }

    internal void UpdateScreens(IReadOnlyList<DisplayInfo> screens, DisplayInfo? current)
    {
        ScreenView.UpdateScreens(screens, current);
        PlacementChanged?.Invoke();
    }

    private void ManualRefreshChanged(object sender, RoutedEventArgs e) =>
        AppearanceView.PreviewRefresh.Visibility = ShowManualRefresh.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;

    private void RefreshClicked(object sender, RoutedEventArgs e)
    {
        if (ShowManualRefresh.IsChecked == true && RefreshNow.IsEnabled) RefreshRequested?.Invoke();
    }

    internal void SetRefreshing(bool busy)
    {
        RefreshNow.IsEnabled = !busy;
        RefreshLabel.Text = Loc.T(busy ? "Checking" : "RefreshNow");
    }

    // Keep each editor's draft and the user's ordering while the monitor runs.
    internal void UpdateReadings(IReadOnlyList<Reading> devices)
    {
        var current = devices.ToDictionary(d => d.Id);
        bool refreshFilter = settings.Remember(devices);
        var existing = rows.Select(r => r.Setting.Id).ToHashSet();
        foreach (var setting in settings.Devices)
            if (!existing.Contains(setting.Id))
                rows.Add(new DeviceRow(setting, current.GetValueOrDefault(setting.Id)));
        foreach (var row in rows)
            refreshFilter |= row.Update(current.GetValueOrDefault(row.Setting.Id));
        if (refreshFilter) ShowActiveRows();
    }

    private void FilterChanged(object sender, RoutedEventArgs e) => ShowActiveRows();

    private void ShowActiveRows()
    {
        BluetoothView.DetectVr = DetectVr.IsChecked == true;
        bool Eligible(DeviceRow row) => (DetectVr.IsChecked == true || !row.Setting.Traits.HasFlag(DeviceTraits.Vr))
            && (row.Setting.Id != "network:nare" || (DetectVr.IsChecked == true && NarePolling.IsChecked == true));
        bool Include(DeviceRow row) => Eligible(row) && (ShowUnknownDevices.IsChecked == true || row.HasBattery);
        // Rebuilding an unchanged view discards the editor (and any IME composition)
        // when a device temporarily stops reporting while the options window is open.
        if (activeRows.Filter == null) activeRows.Filter = item => item is DeviceRow row && Include(row);
        else if (!activeRows.Cast<DeviceRow>().SequenceEqual(rows.Where(Include))) activeRows.Refresh();
        EmptyNotice.Visibility = activeRows.IsEmpty ? Visibility.Visible : Visibility.Collapsed;
        if (activeRows.IsEmpty)
            EmptyNotice.Text = ShowUnknownDevices.IsChecked != true && rows.Any(Eligible)
                ? Loc.T("EmptyUnknown") : Loc.T("EmptyList");
        UpdateOrder();
    }

    private void DragHeader(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed) DragMove();
    }

    private void ResetAlias(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: TextBox editor }) return;
        editor.Clear();
        editor.Focus();
    }

    private void MoveUp(object sender, RoutedEventArgs e) => MoveRow(sender, -1);
    private void MoveDown(object sender, RoutedEventArgs e) => MoveRow(sender, 1);

    private void MoveRow(object sender, int offset)
    {
        if (sender is not Button { DataContext: DeviceRow row }) return;
        int index = activeRows.IndexOf(row);
        int target = index + offset;
        if (index < 0 || target < 0 || target >= activeRows.Count) return;
        var adjacent = (DeviceRow)activeRows.GetItemAt(target);
        rows.Move(rows.IndexOf(row), rows.IndexOf(adjacent));
        UpdateOrder();
        DeviceList.UpdateLayout();
        if (DeviceList.ItemContainerGenerator.ContainerFromItem(row) is FrameworkElement item)
            item.BringIntoView();
    }

    private void UpdateOrder()
    {
        for (int i = 0; i < activeRows.Count; i++)
            ((DeviceRow)activeRows.GetItemAt(i)).SetMovement(i > 0, i + 1 < activeRows.Count);
    }

    private void Cancel(object sender, RoutedEventArgs e) => DialogResult = false;

    private void RequestReset(object sender, RoutedEventArgs e) => AskForReset(deleteData: false);
    private void RequestDeleteData(object sender, RoutedEventArgs e) => AskForReset(deleteData: true);

    private void AskForReset(bool deleteData)
    {
        confirmingDeletion = deleteData;
        ResetHeading.Text = Loc.T(deleteData ? "DeleteConfirm" : "ResetConfirm");
        ResetDetails.Text = Loc.T(deleteData ? "DeleteDetails" : "ResetDetails");
        if (deleteData && startupEnabled != false)
            ResetDetails.Text += "\n" + Loc.T(startupEnabled == true ? "DeleteStartup" : "StartupUnavailable");
        ResetPreserve.Text = Loc.T(deleteData ? "DeletePreserve" : "ResetPreserve");
        ConfirmResetButton.Content = Loc.T(deleteData ? "DeleteAndExit" : "Reset");
        SettingsBody.IsEnabled = false;
        ResetConfirmation.Visibility = Visibility.Visible;
        CancelResetButton.Focus();
    }

    private void CancelReset(object sender, RoutedEventArgs e) => DismissReset();

    private void DismissReset()
    {
        ResetConfirmation.Visibility = Visibility.Collapsed;
        SettingsBody.IsEnabled = true;
        (confirmingDeletion ? DeleteDataButton : ResetAllButton).Focus();
        confirmingDeletion = false;
    }

    private void ConfirmReset(object sender, RoutedEventArgs e)
    {
        if (!ResetConfirmation.IsVisible) return;
        if (!ApplyStartup(false))
        {
            DismissReset();
            return;
        }
        DeleteDataRequested = confirmingDeletion;
        ResetAllRequested = !confirmingDeletion;
        DialogResult = true;
    }

    private void Save(object sender, RoutedEventArgs e) => SaveOptions();

    private void SaveOptions(ReleaseUpdater.DownloadedInstaller? installer = null)
    {
        if (!TryReadUpdateInterval(out int intervalMinutes)) return;
        // Only import new files on Save. Reusing an image in multiple layers needs one copy.
        var imports = settings.Images.Where(a => a.Path.Length > 0 && !existingImages.Contains(a.Path))
            .GroupBy(a => a.Path, StringComparer.OrdinalIgnoreCase).ToList();
        foreach (var group in imports)
        {
            var image = group.First();
            if (!ArtworkFiles.TryImport(image, settingsFile))
            {
                SaveError.Text = Loc.F("ImageSaveFailed", System.IO.Path.GetFileName(group.Key));
                SaveError.Visibility = Visibility.Visible;
                return;
            }
            foreach (var layer in group) layer.Path = image.Path;
            existingImages.Add(image.Path);
        }
        if (!ApplyStartup(StartWithWindows.IsChecked == true)) return;
        settings.Language = (string)LanguageChoices.SelectedValue;
        settings.DetectVr = DetectVr.IsChecked == true;
        settings.EnableNarePolling = NarePolling.IsChecked == true;
        settings.ShowUnknownDevices = ShowUnknownDevices.IsChecked == true;
        foreach (var row in rows)
            row.Setting.Alias = row.Setting.Alias?.Trim() ?? "";
        settings.Devices = rows.Select(row => row.Setting).ToList();
        settings.ShowManualRefresh = ShowManualRefresh.IsChecked == true;
        settings.ShowUpdateIndicator = ShowUpdateIndicator.IsChecked == true;
        settings.UpdateIntervalMinutes = intervalMinutes;
        settings.Topmost = KeepOnTop.IsChecked == true;
        ResetPosition = ResetOnSave.IsChecked == true;
        VerifiedInstaller = installer;
        DialogResult = true;
    }

    private sealed class DeviceRow(DeviceSetting setting, Reading? reading) : INotifyPropertyChanged
    {
        public DeviceSetting Setting { get; } = setting;
        public string Name => Loc.DeviceName(Setting.Name, Setting.Id);
        public IEnumerable<TraitBadge> Badges => TraitBadge.For(Setting.Traits);
        public string VisibilityLabel => Loc.F("ShowDevice", Name);
        public string AliasLabel => Loc.F("AliasFor", Name);
        public bool HasBattery => WidgetSettings.HasBattery(reading);
        public string Level => HasBattery ? $"{reading!.Percent}%   " : "";
        public string Status => reading == null ? Loc.T("NotDetected") : Loc.DeviceText(reading.Status);
        public string Description => $"{Name}\n{Level}{Status}";
        public bool CanMoveUp { get; private set; }
        public bool CanMoveDown { get; private set; }
        public event PropertyChangedEventHandler? PropertyChanged;

        public bool Update(Reading? latest)
        {
            if (reading == latest) return false;
            bool measured = HasBattery;
            bool metadata = reading?.Name != latest?.Name || reading?.Traits != latest?.Traits;
            reading = latest;
            if (metadata) PropertyChanged?.Invoke(this, new(string.Empty));
            else
            {
                PropertyChanged?.Invoke(this, new(nameof(Level)));
                PropertyChanged?.Invoke(this, new(nameof(Status)));
                PropertyChanged?.Invoke(this, new(nameof(Description)));
            }
            return measured != HasBattery;
        }

        public void SetMovement(bool up, bool down)
        {
            if (CanMoveUp == up && CanMoveDown == down) return;
            CanMoveUp = up;
            CanMoveDown = down;
            PropertyChanged?.Invoke(this, new(nameof(CanMoveUp)));
            PropertyChanged?.Invoke(this, new(nameof(CanMoveDown)));
        }
    }
}
