using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;

namespace BatteryCheck.Desktop;

public partial class SettingsWindow
{
    private readonly StartupRegistration startup;
    private bool? startupEnabled;
    private readonly ReleaseUpdater? updater;
    private ReleaseUpdater.Release? available;
    private CancellationTokenSource? checking;
    private CancellationTokenSource? download;
    internal ReleaseUpdater.DownloadedInstaller? VerifiedInstaller { get; private set; }
    internal event Action<Version>? ReleaseChecked;

    internal void OpenUpdates()
    {
        OtherTab.IsChecked = true;
        Loaded += (_, _) => UpdateStatus.BringIntoView();
    }

    private void InitializeOtherOptions()
    {
        try { StartWithWindows.IsChecked = startupEnabled = startup.IsEnabled(); }
        catch (InvalidOperationException)
        {
            StartWithWindows.IsEnabled = false;
            StartupHint.Text = Loc.T("StartupUnavailable");
        }

        InitializeUpdateInterval();
        CurrentVersion.Text = $"v{ReleaseUpdater.CurrentVersion}";
        CheckUpdateButton.IsEnabled = updater != null;
        OtherTab.Checked += FirstVisit;
        Closed += (_, _) =>
        {
            checking?.Cancel();
            download?.Cancel();
        };

        void FirstVisit(object sender, RoutedEventArgs e)
        {
            OtherTab.Checked -= FirstVisit;
            CheckForUpdate(sender, e);
        }
    }

    private void InitializeUpdateInterval()
    {
        int[] presets = [5, 15, 30, 60, 180, 360, 720, 1440];
        foreach (int minutes in presets)
        {
            string label = minutes switch
            {
                < 60 => Loc.F("IntervalMinutes", minutes),
                60 => Loc.T("IntervalOneHour"),
                _ => Loc.F("IntervalHours", minutes / 60)
            };
            UpdateInterval.Items.Add(new ComboBoxItem { Tag = minutes, Content = label });
        }
        UpdateInterval.Items.Add(new ComboBoxItem { Tag = 0, Content = Loc.T("CustomInterval") });
        IntervalRange.Text = Loc.F("IntervalRange", WidgetSettings.MinUpdateMinutes, WidgetSettings.MaxUpdateMinutes);
        CustomIntervalMinutes.Text = settings.UpdateIntervalMinutes.ToString(CultureInfo.InvariantCulture);
        UpdateInterval.SelectionChanged += (_, _) =>
        {
            CustomIntervalPanel.Visibility = UpdateInterval.SelectedValue is 0 ? Visibility.Visible : Visibility.Collapsed;
            ClearIntervalError();
        };
        CustomIntervalMinutes.TextChanged += (_, _) => ClearIntervalError();
        ShowUpdateIndicator.Unchecked += (_, _) => ClearIntervalError();
        UpdateInterval.SelectedValue = presets.Contains(settings.UpdateIntervalMinutes) ? settings.UpdateIntervalMinutes : 0;

        void ClearIntervalError()
        {
            if (SaveError.Text == IntervalError) SaveError.Visibility = Visibility.Collapsed;
        }
    }

    private static string IntervalError => Loc.F("InvalidInterval", WidgetSettings.MinUpdateMinutes, WidgetSettings.MaxUpdateMinutes);

    private bool TryReadUpdateInterval(out int minutes)
    {
        minutes = UpdateInterval.SelectedValue is int preset ? preset : 0;
        if (minutes > 0) return true;
        if (int.TryParse(CustomIntervalMinutes.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out minutes)
            && minutes is >= WidgetSettings.MinUpdateMinutes and <= WidgetSettings.MaxUpdateMinutes) return true;
        if (ShowUpdateIndicator.IsChecked != true)
        {
            minutes = settings.UpdateIntervalMinutes;
            return true;
        }
        OtherTab.IsChecked = true;
        SaveError.Text = IntervalError;
        SaveError.Visibility = Visibility.Visible;
        CustomIntervalMinutes.BringIntoView();
        CustomIntervalMinutes.Focus();
        CustomIntervalMinutes.SelectAll();
        return false;
    }

    private bool ApplyStartup(bool enabled)
    {
        // The reset confirmation disables the controls, including the switch.
        if (startupEnabled == null || enabled == startupEnabled) return true;
        try
        {
            startup.SetEnabled(enabled);
            return true;
        }
        catch (InvalidOperationException)
        {
            SaveError.Text = Loc.T("StartupFailed");
            SaveError.Visibility = Visibility.Visible;
            return false;
        }
    }

    private void SetUpdateStatus(string text, string color = "MutedBrush")
    {
        UpdateStatus.Text = text;
        UpdateStatus.SetResourceReference(ForegroundProperty, color);
    }

    private async void CheckForUpdate(object sender, RoutedEventArgs e)
    {
        if (updater == null || checking != null || download != null) return;
        using var request = checking = new CancellationTokenSource();
        available = null;
        CheckUpdateButton.IsEnabled = false;
        InstallHint.Visibility = InstallUpdateButton.Visibility = Visibility.Collapsed;
        SetUpdateStatus(Loc.T("CheckingUpdates"));
        try
        {
            var release = await updater.CheckAsync(request.Token);
            if (request.IsCancellationRequested) return;
            ReleaseChecked?.Invoke(release.Version);
            if (release.Version > ReleaseUpdater.CurrentVersion)
            {
                available = release;
                SetUpdateStatus(Loc.F("UpdateAvailable", release.Version), "AccentBrush");
                InstallHint.Visibility = InstallUpdateButton.Visibility = Visibility.Visible;
            }
            else SetUpdateStatus(release.Version == ReleaseUpdater.CurrentVersion
                ? Loc.T("UpToDate") : Loc.F("AheadOfRelease", release.Version));
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidDataException or OperationCanceledException)
        {
            if (!request.IsCancellationRequested) SetUpdateStatus(Loc.T("CheckFailed"), "CautionBrush");
        }
        finally
        {
            checking = null;
            CheckUpdateButton.IsEnabled = true;
        }
    }

    private void CancelDownload(object sender, RoutedEventArgs e) => download?.Cancel();

    private async void InstallUpdate(object sender, RoutedEventArgs e)
    {
        if (updater == null || available is not { } release || download != null) return;
        if (!TryReadUpdateInterval(out _)) return;
        using var request = download = new CancellationTokenSource();
        SettingsBody.IsEnabled = false;
        DownloadPanel.Visibility = Visibility.Visible;
        CancelDownloadButton.Focus();
        void Report(int value)
        {
            if (download != request) return;
            DownloadProgress.Value = value;
            DownloadLabel.Text = Loc.F("Downloading", release.Version, value);
        }
        Report(0);
        ReleaseUpdater.DownloadedInstaller installer;
        try
        {
            installer = await updater.DownloadAsync(release, request.Token, new Progress<int>(Report));
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidDataException or
                                   UnauthorizedAccessException or OperationCanceledException or NotSupportedException)
        {
            if (!request.IsCancellationRequested)
                SetUpdateStatus(Loc.T(ex is InvalidDataException ? "VerificationFailed" : "DownloadFailed"), "CautionBrush");
            return;
        }
        finally
        {
            download = null;
            DownloadPanel.Visibility = Visibility.Collapsed;
            SettingsBody.IsEnabled = true;
            if (IsVisible) InstallUpdateButton.Focus();
        }
        if (!request.IsCancellationRequested && IsVisible) SaveOptions(installer);
    }
}
