using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Shapes;
using System.Windows.Threading;
using Windows.Devices.Radios;
using static BatteryCheck.BluetoothManager;

namespace BatteryCheck.Desktop;

public partial class BluetoothPanel : UserControl
{
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(4) };
    private CancellationTokenSource? lifetime;
    private Snapshot? snapshot;
    private string? pending;
    private Row[] rows = [];
    private bool detectVr = true;

    internal bool DetectVr
    {
        get => detectVr;
        set
        {
            if (detectVr == value) return;
            detectVr = value;
            DisplayDevices();
        }
    }

    internal bool IsMonitoring => timer.IsEnabled;
    internal bool IsRefreshing { get; private set; }

    public BluetoothPanel()
    {
        InitializeComponent();
        Loaded += (_, _) => UpdateVisibility();
        IsVisibleChanged += (_, _) => UpdateVisibility();
        Unloaded += (_, _) => Stop();
        timer.Tick += async (_, _) => await RefreshAsync();
    }

    private void UpdateVisibility()
    {
        if (!IsLoaded || !IsVisible) { Stop(); return; }
        if (lifetime != null) return;
        lifetime = new();
        timer.Start();
        _ = RefreshAsync();
    }

    private void Stop()
    {
        timer.Stop();
        lifetime?.Cancel();
        lifetime?.Dispose();
        lifetime = null;
        pending = null;
        IsRefreshing = false;
        // GATT requests belong to the application, not the lifetime of this view.
    }

    private async void RefreshClicked(object sender, RoutedEventArgs e)
    {
        Notify("");
        await RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        if (lifetime is not { } scope || IsRefreshing) return;
        IsRefreshing = true;
        RefreshButton.IsEnabled = false;
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(scope.Token);
        limit.CancelAfter(TimeSpan.FromSeconds(8));
        try
        {
            var result = await QueryAsync(limit.Token);
            if (scope.IsCancellationRequested) return;
            snapshot = result;
            ScanTime.Text = result.Incomplete ? Loc.T("BtIncomplete") : Loc.F("BtCheckedAt", DateTime.Now);
            DisplayAdapter(result.Adapter, result.Incomplete);
            DisplayDevices();
        }
        catch (Exception ex)
        {
            if (scope.IsCancellationRequested) return;
            ScanTime.Text = ex is OperationCanceledException ? Loc.T("BtTimeout") : Loc.T("BtFailed");
            if (snapshot == null)
            {
                DisplayAdapter(null, true);
                DisplayEmpty(Loc.T("BtDevicesUnavailable"), Loc.T("BtCheckWindows"));
            }
            else ScanTime.Text += Loc.T("BtShowPrevious");
        }
        finally
        {
            if (scope == lifetime)
            {
                IsRefreshing = false;
                RefreshButton.IsEnabled = true;
            }
        }
    }

    private void DisplayAdapter(Adapter? adapter, bool incomplete)
    {
        AdapterName.Text = adapter == null
            ? Loc.T(incomplete ? "BtUnknownAdapter" : "BtNoAdapter")
            : Loc.DeviceName(adapter.Name);
        PowerDot.SetResourceReference(Shape.FillProperty,
            adapter?.Power == RadioState.On ? "AccentBrush" : "SwitchOffBrush");
        Power.Text = adapter?.Power switch
        {
            RadioState.On => Loc.T("BtPowerOn"), RadioState.Off => Loc.T("BtPowerOff"), RadioState.Disabled => Loc.T("BtDisabled"),
            null when !incomplete => Loc.T("BtNotDetected"), _ => Loc.T("BtPowerUnknown")
        };
        if (adapter == null)
        {
            Capabilities.Text = Loc.T("BtAdapterHint");
            return;
        }

        static string Support(bool? supported) => Loc.T(supported switch
        {
            true => "BtSupported", false => "BtUnsupported", _ => "BtUnknown"
        });
        var modes = new List<string>
        {
            $"Classic {Support(adapter.Classic)}", $"LE {Support(adapter.LowEnergy)}"
        };
        if (adapter.CoreVersion != null) modes.Insert(0, $"Bluetooth {adapter.CoreVersion}");
        if (adapter.Central == true) modes.Add(Loc.T("BtCentral"));
        if (adapter.Peripheral == true) modes.Add(Loc.T("BtPeripheral"));
        if (adapter.ExtendedAdvertising == true) modes.Add(Loc.T("BtExtendedAdvertising"));
        Capabilities.Text = string.Join("  ·  ", modes);
    }

    private void DisplayDevices()
    {
        if (snapshot == null) return;
        var adapter = snapshot.Adapter;
        bool enabled = adapter is { Power: not (RadioState.Off or RadioState.Disabled),
            LowEnergy: true, Central: true };
        var updated = snapshot.Devices.Select(d => new Row(d, State(d), enabled, pending == d.Key, pending != null))
            .Where(row => DetectVr || row.Session != AppConnection.None || !row.Traits.HasFlag(DeviceTraits.Vr))
            .ToArray();
        if (!rows.SequenceEqual(updated))
        {
            rows = updated;
            PairedDevices.ItemsSource = rows;
        }
        Count.Text = rows.Length.ToString();
        if (rows.Length > 0) { Empty.Visibility = Visibility.Collapsed; return; }
        if (!DetectVr && snapshot.Devices.Count > 0)
            DisplayEmpty(Loc.T("BtNothingToShow"), Loc.T("BtVrHint"));
        else if (snapshot.Incomplete)
            DisplayEmpty(Loc.T("BtListUnavailable"), Loc.T("BtPermissionsHint"));
        else if (adapter == null)
            DisplayEmpty(Loc.T("BtNothingToShow"), Loc.T("BtConnectAdapter"));
        else if (adapter.Power is RadioState.Off or RadioState.Disabled)
            DisplayEmpty(Loc.T("BtOff"), Loc.T("BtEnableHint"));
        else
            DisplayEmpty(Loc.T("BtNoPairs"), Loc.T("BtPairHint"));
    }

    private void DisplayEmpty(string title, string detail)
    {
        EmptyTitle.Text = title;
        EmptyDetail.Text = detail;
        Empty.Visibility = Visibility.Visible;
    }

    private void Notify(string message)
    {
        Notice.Text = message;
        Notice.Visibility = message.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OpenSettings(object sender, RoutedEventArgs e)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("ms-settings:bluetooth") { UseShellExecute = true });
        }
        catch (Exception) { Notify(Loc.T("BtOpenFailed")); }
    }

    private async void DeviceAction(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: Row row } || lifetime is not { } scope) return;
        Notify("");
        if (!row.Entry.LowEnergy) { OpenSettings(sender, e); return; }
        if (row.Session != AppConnection.None)
        {
            Disconnect(row.Entry);
            DisplayDevices();
            await RefreshAsync();
            return;
        }
        if (pending != null || !row.Enabled) return;
        pending = row.Entry.Key;
        DisplayDevices();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(scope.Token);
        limit.CancelAfter(TimeSpan.FromSeconds(12));
        try
        {
            if (!await ConnectAsync(row.Entry, limit.Token) && !scope.IsCancellationRequested)
                Notify(Loc.T("BtRequestFailed"));
        }
        catch (Exception ex)
        {
            if (!scope.IsCancellationRequested)
                Notify(ex is OperationCanceledException ? Loc.T("BtRequestTimeout")
                    : Loc.T("BtConnectFailed"));
        }
        finally
        {
            if (scope == lifetime)
            {
                pending = null;
                DisplayDevices();
            }
        }
    }

    private sealed record Row(Device Entry, AppConnection Session, bool CanConnect, bool Pending, bool Busy)
    {
        public DeviceTraits Traits => Entry.Traits;
        public string Protocol => Entry.LowEnergy ? "LE" : "Classic";
        public string Status => Loc.T(Entry.Connected switch
        {
            true => "BtConnected", false => "BtDisconnected", _ => "BtUnknownState"
        });
        public string Caption => Session switch
        {
            AppConnection.Waiting => Loc.T("BtPendingGatt"),
            AppConnection.Active => Loc.T("BtActiveGatt"),
            _ => (Traits & (DeviceTraits.Gamepad | DeviceTraits.Vr)) switch
            {
                DeviceTraits.Gamepad => Loc.T("BtGamepad"),
                DeviceTraits.Vr => Loc.T("BtVrDevice"),
                _ => ""
            }
        };
        public string Action => !Entry.LowEnergy ? Loc.T("BtWindowsAction") : Pending ? Loc.T("BtRequesting")
            : Session != AppConnection.None ? Loc.T("BtDisconnect") : Loc.T("BtConnect");
        public string DisplayName => Loc.DeviceName(Entry.DisplayName);
        public string ActionName => Loc.F("BtActionName", DisplayName, Action);
        public bool Enabled => !Entry.LowEnergy || Session != AppConnection.None || (CanConnect && !Busy);
        public string Help => !Entry.LowEnergy ? Loc.T("BtClassicHelp")
            : Session != AppConnection.None ? Loc.T("BtDisconnectHelp")
            : !CanConnect ? Loc.T("BtEnableHelp")
            : Loc.T("BtConnectHelp");
    }
}
