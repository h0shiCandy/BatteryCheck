using System.Collections.Concurrent;
using System.Diagnostics;

namespace BatteryCheck;

// A session owns its watchers until shutdown, a VR settings change or a manual refresh.
public sealed class BatteryMonitor(bool detectVr, Action<IReadOnlyList<Reading>, bool> changed,
    bool enableNarePolling = false)
{
    private readonly MonitorFeed feed = new(detectVr, changed);
    private readonly SemaphoreSlim usbChange = new(0, 1);
    private static readonly ConcurrentDictionary<string, byte> ActiveReceivers = new(StringComparer.OrdinalIgnoreCase);
    private volatile HidCollection? usbGamepad;

    // WM_DEVICECHANGE can arrive in bursts during a single USB insertion.
    public void DevicesChanged()
    {
        try { usbChange.Release(); }
        catch (SemaphoreFullException) { /* A reconciliation is already pending. */ }
    }

    public async Task RunAsync(CancellationToken token)
    {
        feed.Expect("hid");
        if (detectVr && enableNarePolling) feed.Expect("nare");
        // Start Bluetooth from the UI context for Windows GATT access prompts.
        var jobs = new List<Task>
        {
            SuperviseAsync("bluetooth", t => BluetoothScan.MonitorAsync(detectVr,
                rows => feed.Set("bluetooth", rows), t), token),
            Task.Run(() => SuperviseAsync("network", t => NetworkDevices.MonitorAsync(
                rows => feed.Set("network", rows), t), token)),
            Task.Run(() => SuperviseAsync("usb", WatchUsbAsync, token)),
            Task.Run(() => SuperviseAsync("pads", WatchControllersAsync, token))
        };
        if (detectVr && enableNarePolling)
            jobs.Add(Task.Run(() => SuperviseAsync("nare", WatchNareAsync, token)));

        // A slow driver must not keep a manual refresh pending indefinitely.
        using var deadline = new Timer(_ =>
        {
            if (!token.IsCancellationRequested) feed.EndStartup();
        }, null, TimeSpan.FromSeconds(12), Timeout.InfiniteTimeSpan);
        await Task.WhenAll(jobs).ConfigureAwait(false);
    }

    // Failure in one radio or driver cannot stop monitoring other devices.
    private async Task SuperviseAsync(string source, Func<CancellationToken, Task> run, CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                try { await run(token); }
                catch (Exception ex) when (!token.IsCancellationRequested) { Debug.WriteLine(ex); }
                if (token.IsCancellationRequested) break;
                feed.Set(source, []);
                await Task.Delay(TimeSpan.FromSeconds(15), token);
            }
        }
        catch (Exception) when (token.IsCancellationRequested) { }
    }

    private async Task WatchNareAsync(CancellationToken token)
    {
        int wait = 10;
        while (!token.IsCancellationRequested)
        {
            var tracker = await NareTracker.QueryAsync(token);
            token.ThrowIfCancellationRequested();
            feed.Set("nare", tracker == null ? [] : [tracker]);
            wait = tracker?.Percent != null ? 10 : Math.Min(60, wait * 2);
            await Task.Delay(TimeSpan.FromSeconds(wait), token);
        }
    }

    private async Task WatchControllersAsync(CancellationToken token)
    {
        bool initialize = true;
        while (!token.IsCancellationRequested)
        {
            var batteries = await GamingInput.ReadAsync(initialize, token);
            initialize = false;
            token.ThrowIfCancellationRequested();
            feed.Set("pads", BatteryScanner.Controllers(usbGamepad), batteries);
            await Task.Delay(TimeSpan.FromSeconds(4), token);
        }
    }

    private sealed record Worker(CancellationTokenSource Scope, Task Work);

    private async Task WatchHidBatteriesAsync(HidCollection[] catalog, HashSet<Guid> receivers, CancellationToken token)
    {
        var candidates = await HidBatterySource.CandidatesAsync(catalog, token);
        while (!token.IsCancellationRequested)
        {
            var primary = feed.PrimarySnapshot();
            // A vendor receiver can publish later than its HID interface. Wait for
            // its existing identity so no transient duplicate is saved in preferences.
            var eligible = candidates.Where(d => !receivers.Contains(d.ContainerId) ||
                primary.Any(r => r.ContainerId == d.ContainerId)).ToArray();
            var rows = await HidBatterySource.QueryAsync(eligible, primary, token);
            feed.Set("hid", rows);
            await Task.Delay(TimeSpan.FromSeconds(candidates.Length > 0 ? 20 : 60), token);
            if (candidates.Length == 0)
                candidates = await HidBatterySource.CandidatesAsync(catalog, token);
        }
    }

    // Synchronous HID feature requests may remain inside a slow driver after
    // cancellation. Never send conflicting commands from a replacement session.
    private async Task WatchReceiverAsync(HidEndpoint receiver, CancellationToken token)
    {
        if (!ActiveReceivers.TryAdd(receiver.Path, 0)) return;
        try
        {
            await ReceiverQueries.MonitorAsync(receiver, row =>
            {
                if (!token.IsCancellationRequested) feed.Set(receiver.Path, [row]);
            }, token);
        }
        finally { ActiveReceivers.TryRemove(receiver.Path, out _); }
    }

    private async Task WatchUsbAsync(CancellationToken token)
    {
        var workers = new Dictionary<string, Worker>(StringComparer.OrdinalIgnoreCase);
        int previousCount = -1;
        HidCollection[]? previousHid = null;
        void Start(string id, Func<CancellationToken, Task> work)
        {
            var scope = CancellationTokenSource.CreateLinkedTokenSource(token);
            feed.Expect(id);
            workers.Add(id, new Worker(scope, Task.Run(() => SuperviseAsync(id, work, scope.Token))));
        }
        async Task Stop(string id)
        {
            if (!workers.Remove(id, out var worker)) return;
            using (worker.Scope)
            {
                worker.Scope.Cancel();
                await worker.Work;
            }
            if (!token.IsCancellationRequested) feed.Remove(id);
        }

        try
        {
            while (!token.IsCancellationRequested)
            {
                var catalog = await HidBatterySource.DiscoverAsync(detectVr, token);
                var hid = HidBatterySource.Identify(Hid.Enumerate(detectVr, knownOnly: true), catalog);
                var receivers = hid.Where(d => ReceiverQueries.IsA20(d) || ReceiverQueries.IsVxe(d))
                    .ToDictionary(d => d.Path, StringComparer.OrdinalIgnoreCase);
                foreach (string id in workers.Keys.Where(id => id is not ("vr" or "hid") && !receivers.ContainsKey(id)).ToArray())
                    await Stop(id);
                foreach (var (id, receiver) in receivers)
                {
                    if (!workers.ContainsKey(id))
                        Start(id, t => WatchReceiverAsync(receiver, t));
                }
                if (detectVr)
                {
                    int count = hid.Count(d => d.Is("VID_28DE&PID_2101"));
                    if (count != previousCount)
                    {
                        await Stop("vr");
                        Start("vr", t => OpenVrScan.MonitorAsync(count, rows => feed.Set("vr", rows), t));
                        previousCount = count;
                    }
                }
                usbGamepad = await HidBatterySource.UsbGamepadAsync(catalog, token);
                feed.Set("usb", BatteryScanner.UsbDevices(hid).ToArray());
                if (previousHid == null || !previousHid.SequenceEqual(catalog))
                {
                    await Stop("hid");
                    var owned = receivers.Values.Select(r => r.ContainerId).ToHashSet();
                    Start("hid", t => WatchHidBatteriesAsync(catalog, owned, t));
                    previousHid = catalog;
                }

                // Reconcile missed Windows messages. Existing receiver sessions stay open.
                if (await usbChange.WaitAsync(TimeSpan.FromSeconds(90), token))
                {
                    await Task.Delay(350, token);
                    usbChange.Wait(0);
                }
            }
        }
        finally
        {
            foreach (string id in workers.Keys.ToArray()) await Stop(id);
        }
    }
}

// Only replace the reporting source. Other providers' readings and identities survive
// delayed responses, missing hardware, disconnections and repeated equal reports.
internal sealed class MonitorFeed(bool detectVr, Action<IReadOnlyList<Reading>, bool> changed)
{
    private readonly Lock gate = new();
    private readonly Dictionary<string, Reading[]> sources = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> pending = detectVr
        ? ["bluetooth", "usb", "vr", "network", "pads"]
        : ["bluetooth", "usb", "network", "pads"];
    private bool ready;
    private Reading[] last = [];
    private GamepadBattery[] gamepads = [];

    internal void Expect(string id)
    {
        lock (gate)
            if (!ready) pending.Add(id);
    }

    internal void Set(string id, IReadOnlyList<Reading> rows, IReadOnlyList<GamepadBattery>? batteries = null)
    {
        lock (gate)
        {
            bool padChange = id == "pads" && !gamepads.SequenceEqual(batteries ?? []);
            if (!padChange && sources.TryGetValue(id, out var old) && old.SequenceEqual(rows)) return;
            if (padChange) gamepads = batteries?.ToArray() ?? [];
            sources[id] = rows.ToArray();
            pending.Remove(id);
            Report();
        }
    }

    internal void Remove(string id)
    {
        lock (gate)
        {
            pending.Remove(id);
            sources.Remove(id);
            if (id == "pads") gamepads = [];
            Report();
        }
    }

    internal void EndStartup()
    {
        lock (gate)
        {
            if (ready) return;
            pending.Clear();
            Report();
        }
    }

    private IEnumerable<Reading> PrimaryReadings() =>
        GamingInput.Merge(sources.Where(s => s.Key != "hid").SelectMany(s => s.Value), gamepads);

    internal Reading[] PrimarySnapshot()
    {
        lock (gate) return PrimaryReadings().ToArray();
    }

    private void Report()
    {
        var all = HidBattery.Merge(PrimaryReadings(), sources.GetValueOrDefault("hid") ?? [])
            .Where(r => detectVr || !r.Traits.HasFlag(DeviceTraits.Vr))
            .DistinctBy(r => r.Id).OrderByDescending(r => r.DefaultVisible).ThenBy(r => r.Id, StringComparer.Ordinal)
            .ToArray();
        bool complete = pending.Count == 0;
        if (ready == complete && all.SequenceEqual(last)) return;
        ready = complete;
        last = all;
        changed(all, ready);
    }
}
