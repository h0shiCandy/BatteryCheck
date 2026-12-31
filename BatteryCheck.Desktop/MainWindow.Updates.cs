using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace BatteryCheck.Desktop;

public partial class MainWindow
{
    private DispatcherTimer? updateTimer;
    private CancellationTokenSource? updateRequest;
    private Version? availableUpdate;

    internal TimeSpan? ScheduledUpdateInterval => updateTimer is { IsEnabled: true } ? updateTimer.Interval : null;

    private void SetUpdateNotifications(bool enabled, bool intervalChanged = false)
    {
        if (!enabled || closed || updater == null)
        {
            updateTimer?.Stop();
            updateTimer = null;
            updateRequest?.Cancel();
            updateRequest = null;
            availableUpdate = null;
        }
        else if (updateTimer == null)
        {
            updateTimer = new DispatcherTimer(DispatcherPriority.Background);
            updateTimer.Tick += PollForUpdate;
            PollForUpdate(null, EventArgs.Empty);
        }
        else if (intervalChanged && updateTimer.IsEnabled)
        {
            ScheduleUpdateCheck();
        }
        RenderUpdateIndicator();
    }

    private void ScheduleUpdateCheck(bool retry = false)
    {
        if (updateTimer == null) return;
        int minutes = settings.UpdateIntervalMinutes;
        updateTimer.Stop();
        updateTimer.Interval = TimeSpan.FromMinutes(retry ? Math.Min(30, minutes) : minutes);
        updateTimer.Start();
    }

    private async void PollForUpdate(object? sender, EventArgs e)
    {
        if (updateTimer == null || updater == null || updateRequest != null) return;
        updateTimer.Stop();
        using var request = updateRequest = new CancellationTokenSource();
        try
        {
            var release = await updater.CheckAsync(request.Token);
            if (request.IsCancellationRequested) return;
            updateRequest = null;
            ReleaseChecked(release.Version);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidDataException or OperationCanceledException)
        {
            if (request.IsCancellationRequested || updateTimer == null) return;
            // Offline or rate limited. Retain the last confirmed result and retry quietly.
            ScheduleUpdateCheck(retry: true);
        }
        finally
        {
            if (updateRequest == request) updateRequest = null;
        }
    }

    private void ReleaseChecked(Version version)
    {
        if (updateTimer == null) return;
        // A check from the options dialog takes precedence over a pending background request.
        updateRequest?.Cancel();
        ScheduleUpdateCheck();
        availableUpdate = version > ReleaseUpdater.CurrentVersion ? version : null;
        RenderUpdateIndicator();
    }

    private void RenderUpdateIndicator()
    {
        UpdateIndicator.Visibility = availableUpdate == null ? Visibility.Collapsed : Visibility.Visible;
        var hint = availableUpdate == null ? "" : Loc.F("OpenUpdate", availableUpdate);
        UpdateIndicator.ToolTip = hint;
        AutomationProperties.SetName(UpdateIndicator, hint);
    }

    private void UpdateVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        DoubleAnimation? pulse = null;
        if (UpdateIndicator.IsVisible && SystemParameters.ClientAreaAnimation)
        {
            pulse = new DoubleAnimation(1, .4, TimeSpan.FromSeconds(1.2))
            {
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            };
            Timeline.SetDesiredFrameRate(pulse, 20);
        }
        DownloadGlyph.BeginAnimation(OpacityProperty, pulse);
    }
}
