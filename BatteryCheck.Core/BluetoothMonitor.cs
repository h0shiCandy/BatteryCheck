using System.Collections.Concurrent;
using System.Threading.Channels;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;
using Cccd = Windows.Devices.Bluetooth.GenericAttributeProfile.GattClientCharacteristicConfigurationDescriptorValue;

namespace BatteryCheck;

internal static partial class BluetoothScan
{
    // Start on the UI context required by BluetoothLEDevice.FromIdAsync. Watcher and
    // notification callbacks only signal this single consumer, never mutate UI state.
    private sealed class BluetoothMonitor(bool detectVr, Action<IReadOnlyList<Reading>> publish, CancellationToken token)
    {
        private const string Connected = "System.Devices.Aep.IsConnected";
        private readonly Channel<bool> wake = Channel.CreateBounded<bool>(1);
        private readonly DeviceWatcher?[] watchers = new DeviceWatcher?[3];
        private readonly ConcurrentDictionary<string, byte> removed = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, BatteryLink> links = new();
        private readonly Dictionary<string, Reading> rows = new();
        private int refreshRequested;

        internal async Task RunAsync()
        {
            Reading[]? previous = null;
            long periodic = 0;
            long earliest = 0;
            try
            {
                while (!token.IsCancellationRequested)
                {
                    long now = Environment.TickCount64;
                    if (previous == null || now >= periodic ||
                        (Volatile.Read(ref refreshRequested) != 0 && now >= earliest))
                    {
                        if (previous == null || now >= periodic) EnsureWatchers();
                        Interlocked.Exchange(ref refreshRequested, 0);
                        await RefreshAsync();
                        token.ThrowIfCancellationRequested();
                        now = Environment.TickCount64;
                        earliest = now + 1_000;
                        // Reconcile missed Windows events, newly available adapters and
                        // failed sessions without polling a notifying characteristic.
                        periodic = now + (rows.Values.Any(r => r.Kind == "bluetooth") ? 30_000 : 12_000);
                    }

                    var current = rows.Values.Select(r => links.TryGetValue(r.Id, out var link)
                            ? link.Merge(r) : r)
                        .OrderByDescending(r => r.DefaultVisible)
                        .ThenBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase)
                        .ThenBy(r => r.Id, StringComparer.Ordinal).ToArray();
                    if (previous == null || !previous.SequenceEqual(current))
                    {
                        token.ThrowIfCancellationRequested();
                        publish(current);
                        previous = current;
                    }

                    var due = Volatile.Read(ref refreshRequested) == 0 ? periodic : Math.Min(periodic, earliest);
                    using var timer = CancellationTokenSource.CreateLinkedTokenSource(token);
                    timer.CancelAfter(TimeSpan.FromMilliseconds(Math.Max(1, due - Environment.TickCount64)));
                    try { await wake.Reader.ReadAsync(timer.Token); }
                    catch (OperationCanceledException) when (!token.IsCancellationRequested) { }
                }
            }
            catch (Exception) when (token.IsCancellationRequested) { }
            finally
            {
                wake.Writer.TryComplete();
                foreach (var watcher in watchers) Stop(watcher);
                await Task.WhenAll(links.Values.Select(link => link.CloseAsync()));
            }
        }

        private void Signal() => wake.Writer.TryWrite(true);

        private void Rescan()
        {
            Interlocked.Exchange(ref refreshRequested, 1);
            Signal();
        }

        private void Added(DeviceWatcher sender, DeviceInformation device) => Rescan();

        private void Removed(DeviceWatcher sender, DeviceInformationUpdate change)
        {
            // A fast disconnect/reconnect may reuse the same endpoint ID.
            try { removed[change.Id] = 0; }
            catch (Exception) { /* A removed device can already be unavailable. */ }
            Rescan();
        }

        private void Updated(DeviceWatcher sender, DeviceInformationUpdate change)
        {
            // Ignore unrelated, frequently changing properties such as signal strength.
            try
            {
                if (change.Properties.Keys.Any(key => key is Connected or "System.ItemNameDisplay" ||
                    Keys.Contains(key, StringComparer.OrdinalIgnoreCase))) Rescan();
            }
            catch (Exception) { Rescan(); }
        }

        private void EnsureWatchers()
        {
            for (int i = 0; i < watchers.Length; i++)
            {
                try
                {
                    if (watchers[i]?.Status is DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted)
                        continue;
                    Stop(watchers[i]);
                    var watcher = watchers[i] = i == 2
                        ? DeviceInformation.CreateWatcher(BluetoothAdapter.GetDeviceSelector())
                        : DeviceInformation.CreateWatcher(ConnectedSelector(i == 1),
                            [.. Keys, Connected], DeviceInformationKind.AssociationEndpoint);
                    watcher.Added += Added;
                    watcher.Updated += Updated;
                    watcher.Removed += Removed;
                    watcher.Start();
                }
                catch (Exception)
                {
                    Stop(watchers[i]);
                    watchers[i] = null; // Use periodic enumeration until the watcher can start again.
                }
            }
        }

        private void Stop(DeviceWatcher? watcher)
        {
            if (watcher == null) return;
            try
            {
                watcher.Added -= Added;
                watcher.Updated -= Updated;
                watcher.Removed -= Removed;
                if (watcher.Status is DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted)
                    watcher.Stop();
            }
            catch (Exception) { /* Adapter removed while stopping. */ }
        }

        private async Task RefreshAsync()
        {
            var leIds = new Dictionary<string, string>();
            var disconnected = removed.Keys.Where(id => removed.TryRemove(id, out _))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            rows.Clear();
            void Report(string message)
            {
                var row = Diagnostic(message);
                rows[row.Id] = row;
            }

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            try
            {
                var adapter = await BluetoothAdapter.GetDefaultAsync().AsTask(timeout.Token).WaitAsync(timeout.Token);
                if (adapter == null) Report("활성 어댑터 없음");
                else
                {
                    foreach (bool le in new[] { false, true })
                    {
                        try
                        {
                            var devices = await DeviceInformation.FindAllAsync(ConnectedSelector(le), [.. Keys, Connected],
                                DeviceInformationKind.AssociationEndpoint).AsTask(timeout.Token).WaitAsync(timeout.Token);
                            foreach (var device in devices)
                            {
                                if (device.Properties.TryGetValue(Connected, out var state) && state is false) continue;
                                if (Endpoint(device, le, detectVr) is not { } row) continue;
                                rows[row.Id] = row;
                                if (le) leIds[row.Id] = device.Id;
                            }
                        }
                        catch (Exception e) when (!token.IsCancellationRequested)
                        {
                            Report(e is OperationCanceledException ? "응답 시간 초과" : "일부 장치 조회 실패");
                        }
                    }
                    if (rows.Count == 0) Report("연결된 장치 없음");
                }
            }
            catch (Exception e) when (!token.IsCancellationRequested)
            {
                Report(e is OperationCanceledException ? "응답 시간 초과" : "어댑터 조회 실패");
            }

            var closing = new List<Task>();
            foreach (var (key, link) in links.ToArray())
            {
                if (!link.Invalid && leIds.TryGetValue(key, out var id) && !disconnected.Contains(id)) continue;
                links.Remove(key);
                closing.Add(link.CloseAsync(disconnected.Contains(link.EndpointId)));
            }
            await Task.WhenAll(closing);
            token.ThrowIfCancellationRequested();

            var updates = new List<Task>();
            foreach (var (key, id) in leIds)
            {
                if (removed.ContainsKey(id)) continue;
                if (!links.TryGetValue(key, out var link))
                    links[key] = link = new BatteryLink(id, Signal, Rescan);
                updates.Add(link.RefreshAsync(rows[key].Percent.HasValue, token));
            }
            await Task.WhenAll(updates);
        }
    }

    // One live subscription per connected LE endpoint. Do not use MaintainConnection,
    // initiate pairing, or open unrelated services from this passive monitor.
    private sealed class BatteryLink(string id, Action signal, Action rescan)
    {
        private BluetoothLEDevice? device;
        private GattDeviceService? service;
        private GattCharacteristic? subscribed;
        private long retryAt;
        private int latest = -1;
        private volatile bool invalid;
        private bool failed;
        internal bool Invalid => invalid;
        internal string EndpointId => id;

        internal Reading Merge(Reading row)
        {
            int level = Volatile.Read(ref latest);
            if (!invalid && level >= 0 && (subscribed != null || !row.Percent.HasValue))
                return row with { Percent = level, Status = row.IsCharging == true ? "충전 중" : "배터리 서비스" };
            return failed && !row.Percent.HasValue ? row with { Status = "배터리 서비스 조회 실패" } : row;
        }

        private void Changed(BluetoothLEDevice sender, object args)
        {
            invalid = true;
            rescan();
        }

        private void Notified(GattCharacteristic sender, GattValueChangedEventArgs args)
        {
            try
            {
                if (!invalid && BatteryLevel(args.CharacteristicValue) is int value &&
                    Interlocked.Exchange(ref latest, value) != value) signal();
            }
            catch (Exception) { /* Ignore invalidated WinRT buffers during disconnect. */ }
        }

        internal async Task RefreshAsync(bool windowsLevel, CancellationToken token)
        {
            if (Environment.TickCount64 < retryAt) return;
            if (subscribed != null && (windowsLevel || Volatile.Read(ref latest) >= 0)) return;
            retryAt = Environment.TickCount64 + 30_000;
            failed = false;
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(4));
            var ct = timeout.Token;
            try
            {
                // Retry a failed initial read without replacing a working subscription.
                if (subscribed != null)
                {
                    await ReadLevelAsync(subscribed, ct);
                    return;
                }
                Interlocked.Exchange(ref latest, -1);
                ct.ThrowIfCancellationRequested();
                device = await AcquireAsync(BluetoothLEDevice.FromIdAsync(id).AsTask(ct), ct, d => d?.Dispose());
                if (device == null) { failed = true; retryAt = Environment.TickCount64 + 180_000; return; }
                if (device.ConnectionStatus != BluetoothConnectionStatus.Connected) return;
                var result = await AcquireAsync(device.GetGattServicesForUuidAsync(GattServiceUuids.Battery).AsTask(ct),
                    ct, late => { foreach (var item in late.Services) item.Dispose(); });
                var candidates = result.Services.ToArray();
                try
                {
                    if (result.Status != GattCommunicationStatus.Success) { failed = true; return; }
                    if (candidates.Length == 0) retryAt = Environment.TickCount64 + 180_000;
                    foreach (var candidate in candidates)
                    {
                        ct.ThrowIfCancellationRequested();
                        if (device.ConnectionStatus != BluetoothConnectionStatus.Connected) return;
                        var chars = await candidate.GetCharacteristicsForUuidAsync(GattCharacteristicUuids.BatteryLevel)
                            .AsTask(ct).WaitAsync(ct);
                        if (chars.Status != GattCommunicationStatus.Success) { failed = true; continue; }
                        foreach (var ch in chars.Characteristics)
                        {
                            ct.ThrowIfCancellationRequested();
                            if (device.ConnectionStatus != BluetoothConnectionStatus.Connected) return;
                            var properties = ch.CharacteristicProperties;
                            var mode = properties.HasFlag(GattCharacteristicProperties.Notify) ? Cccd.Notify :
                                properties.HasFlag(GattCharacteristicProperties.Indicate) ? Cccd.Indicate : Cccd.None;
                            if (mode != Cccd.None && await SubscribeAsync(ch, mode, ct))
                            {
                                service = candidate;
                                device.ConnectionStatusChanged += Changed;
                                device.GattServicesChanged += Changed;
                            }
                            if (!windowsLevel) await ReadLevelAsync(ch, ct);
                            if (subscribed != null || Volatile.Read(ref latest) >= 0) return;
                        }
                    }
                }
                finally
                {
                    foreach (var candidate in candidates)
                        if (!ReferenceEquals(service, candidate)) candidate.Dispose();
                }
            }
            catch (UnauthorizedAccessException) { failed = true; retryAt = Environment.TickCount64 + 180_000; }
            catch (Exception) when (!token.IsCancellationRequested) { failed = true; }
            finally
            {
                if (subscribed == null) await CloseAsync();
            }
        }

        // A driver can complete discovery after WinRT cancellation. Never block shutdown
        // on it or retain the handles it returns after this monitor has gone away.
        private static async Task<T> AcquireAsync<T>(Task<T> request, CancellationToken ct, Action<T> release)
        {
            try { return await request.WaitAsync(ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                _ = ReleaseLateAsync();
                throw;
            }

            async Task ReleaseLateAsync()
            {
                try { release(await request.ConfigureAwait(false)); }
                catch (Exception) { /* No live resources if discovery was cancelled. */ }
            }
        }

        private async Task ReadLevelAsync(GattCharacteristic ch, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            if (invalid || !ch.CharacteristicProperties.HasFlag(GattCharacteristicProperties.Read) ||
                device?.ConnectionStatus != BluetoothConnectionStatus.Connected) return;
            var read = await ch.ReadValueAsync(BluetoothCacheMode.Uncached).AsTask(ct).WaitAsync(ct);
            if (read.Status == GattCommunicationStatus.Success && BatteryLevel(read.Value) is int level)
                Interlocked.CompareExchange(ref latest, level, -1); // A newer notification wins.
            else failed = true;
        }

        private async Task<bool> SubscribeAsync(GattCharacteristic ch, Cccd mode, CancellationToken ct)
        {
            ch.ValueChanged += Notified;
            try
            {
                var status = await ch.WriteClientCharacteristicConfigurationDescriptorAsync(mode).AsTask(ct).WaitAsync(ct);
                if (status != GattCommunicationStatus.Success) return false;
                subscribed = ch;
                return true;
            }
            catch (Exception) when (!ct.IsCancellationRequested) { return false; }
            finally
            {
                if (subscribed == null) ch.ValueChanged -= Notified;
            }
        }

        internal async Task CloseAsync(bool disconnected = false)
        {
            if (subscribed is { } ch)
            {
                subscribed = null;
                try { ch.ValueChanged -= Notified; } catch (Exception) { }
                try
                {
                    if (device != null)
                    {
                        device.ConnectionStatusChanged -= Changed;
                        device.GattServicesChanged -= Changed;
                        if (!disconnected && !invalid && device.ConnectionStatus == BluetoothConnectionStatus.Connected)
                        {
                            using var limit = new CancellationTokenSource(TimeSpan.FromMilliseconds(800));
                            await ch.WriteClientCharacteristicConfigurationDescriptorAsync(Cccd.None)
                                .AsTask(limit.Token).WaitAsync(limit.Token);
                        }
                    }
                }
                catch (Exception) { /* The peripheral may have disappeared during cleanup. */ }
            }
            try { service?.Dispose(); } catch (Exception) { }
            try { device?.Dispose(); } catch (Exception) { }
            service = null;
            device = null;
        }
    }
}
