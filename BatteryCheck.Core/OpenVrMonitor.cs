using System.Runtime.InteropServices;

namespace BatteryCheck;

internal static partial class OpenVrScan
{
    // A replacement monitor waits for the old one to completely detach, but
    // one-shot scans can still use the active session between event batches.
    private static readonly SemaphoreSlim MonitorGate = new(1, 1);

    internal static Task MonitorAsync(int watchman, Action<IReadOnlyList<Reading>> publish, CancellationToken token) =>
        Task.Run(async () =>
        {
            try { await MonitorGate.WaitAsync(token).ConfigureAwait(false); }
            catch (OperationCanceledException) { return; }
            try
            {
                IReadOnlyList<Reading>? previous = null;
                long due = 0;
                while (!token.IsCancellationRequested)
                {
                    IReadOnlyList<Reading>? next;
                    int delay;
                    lock (Session)
                    {
                        token.ThrowIfCancellationRequested();
                        try { next = Update(watchman, ref due); }
                        catch (Exception e) when (IsRuntimeError(e))
                        {
                            Detach();
                            next = WithStatus([], watchman, "OpenVR 조회 실패");
                        }
                        delay = active is null ? 4000 : 500;
                    }

                    // The first empty snapshot also completes the widget's initial scan.
                    if (next != null && !token.IsCancellationRequested &&
                        (previous is null || !previous.SequenceEqual(next)))
                    {
                        previous = next;
                        publish(next);
                    }
                    await Task.Delay(delay, token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            finally
            {
                try { lock (Session) Detach(); }
                finally { MonitorGate.Release(); }
            }
        });

    private static void Detach()
    {
        var runtime = active;
        active = null;
        runtime?.Dispose();
    }

    private static IReadOnlyList<Reading>? Update(int watchman, ref long due)
    {
        if (active is null)
        {
            var (runtime, status) = Open(probe: false);
            if (runtime is null) return WithStatus([], watchman, status);
            active = runtime;
            due = 0;
        }

        var signal = active.Exited ? Signal.Disconnect : DrainEvents(active.Table);
        if (signal is Signal.Quit or Signal.Disconnect)
        {
            // Only the actual VREvent_Quit calls for acknowledgement. Detach
            // immediately, before publishing or waiting for the next server.
            if (signal == Signal.Quit) Slot<AcknowledgeQuit>(active.Table, 44)?.Invoke();
            Detach();
            return WithStatus([], watchman, Offline);
        }

        // Some drivers quietly change properties. Reconcile every ten seconds
        // and coalesce any burst of device events into just one snapshot.
        long now = Environment.TickCount64;
        if (signal != Signal.Refresh && now < due) return null;
        due = now + 10_000;
        var rows = new List<Reading>();
        return WithStatus(rows, watchman, ReadTable(active.Table, rows, probe: false));
    }

    // IVRSystem_023 slots 29 (PollNextEvent) and 44 (AcknowledgeQuit_Exiting).
    // https://github.com/ValveSoftware/openvr/blob/v2.12.14/headers/openvr_api.cs#L19-L235
    private static T? Slot<T>(nint table, int index) where T : Delegate
    {
        var pointer = Marshal.ReadIntPtr(table, index * IntPtr.Size);
        return pointer == 0 ? null : Marshal.GetDelegateForFunctionPointer<T>(pointer);
    }

    private static Signal DrainEvents(nint table)
    {
        var poll = Slot<PollNextEvent>(table, 29);
        if (poll is null) return Signal.Ignore;
        var result = Signal.Ignore;
        // Bound work in case of a busy controller input queue. Ignore input payloads.
        for (int i = 0; i < 256 && poll(out var item, EventSize); i++)
        {
            var signal = Classify(item.Type, item.ChangedProperty);
            if (signal is Signal.Quit or Signal.Disconnect) return signal;
            if (signal == Signal.Refresh) result = signal;
        }
        return result;
    }

    internal enum Signal { Ignore, Refresh, Quit, Disconnect }

    internal static Signal Classify(uint type, int property) => type switch
    {
        100 or 101 or 102 or 106 or 107 or 108 or 112 or 113 => Signal.Refresh,
        111 when (Property)property is Property.Model or Property.Serial or Property.Dongle or Property.Wireless
            or Property.Charging or Property.Battery or Property.ProvidesBattery or Property.RoleHint => Signal.Refresh,
        700 => Signal.Quit,
        704 or 705 => Signal.Disconnect,
        _ => Signal.Ignore
    };

    // On Windows the 48-byte VREvent_Data_t union starts at offset 16,
    // VREvent_Property_t.prop follows its 64-bit container handle.
    // https://github.com/ValveSoftware/openvr/blob/v2.12.14/headers/openvr.h#L1175-L1365
    private const int EventSize = 64;
    [StructLayout(LayoutKind.Explicit, Size = EventSize)]
    internal struct NativeEvent
    {
        [FieldOffset(0)] internal uint Type;
        [FieldOffset(24)] internal int ChangedProperty;
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.I1)]
    private delegate bool PollNextEvent(out NativeEvent item, uint size);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate void AcknowledgeQuit();
}
