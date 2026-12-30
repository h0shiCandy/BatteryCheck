using System.ComponentModel;
using System.Runtime.InteropServices;

namespace BatteryCheck;

// One session per validated vendor collection. The session owns its handle
// and serializes command replies and idle notifications on a single reader.
internal sealed class ReceiverQueries : IDisposable
{
    private readonly HidEndpoint endpoint;
    private readonly CancellationToken token;
    private readonly bool mouse;
    private Reading device;
    private bool modelChecked;
    private FileStream? headset;
    private byte bridge, soc;
    private bool? connectionEvent;

    internal static bool IsVxe(HidEndpoint d) =>
        d.Is("VID_373B&PID_1085&MI_01") && d.Caps is { Page: 0xFF02, Usage: 2, InputBytes: 17, OutputBytes: 17 };

    internal static bool IsA20(HidEndpoint d) =>
        d.Is("VID_046D&PID_0B35&MI_05") && d.Caps is { Page: 0xFFA0, Usage: 1, InputBytes: 64, OutputBytes: 64 };

    private ReceiverQueries(HidEndpoint d, CancellationToken token)
    {
        endpoint = d;
        this.token = token;
        mouse = IsVxe(d);
        if (!mouse && !IsA20(d)) throw new ArgumentException("지원되지 않는 인터페이스입니다.");
        device = mouse
            ? new Reading("VXE 마우스", "VXE Mouse 1K Dongle", null, "")
            : new Reading("Logitech A20 X", "USB 무선 수신기", null, "");
        device = device with
        {
            Id = Reading.Key("hid", d.Path), Kind = mouse ? "mouse" : "headset", DefaultVisible = true,
            Traits = DeviceTraits.Usb | DeviceTraits.Radio24, ContainerId = d.ContainerId
        };
    }

    internal static async Task<Reading> QueryAsync(HidEndpoint d)
    {
        using var session = new ReceiverQueries(d, CancellationToken.None);
        return await session.ReadAsync();
    }

    internal static async Task MonitorAsync(HidEndpoint endpoint, Action<Reading> publish, CancellationToken token)
    {
        using var session = new ReceiverQueries(endpoint, token);
        const int activeSeconds = 12;
        int seconds = activeSeconds;
        while (!token.IsCancellationRequested)
        {
            var result = await session.ReadAsync();
            token.ThrowIfCancellationRequested();
            publish(result);
            if (result.Percent.HasValue) seconds = activeSeconds;
            await session.WaitAsync(TimeSpan.FromSeconds(seconds), result.Percent.HasValue);
            if (session.connectionEvent is bool connected && connected != result.Percent.HasValue)
            {
                // A changed link invalidates the previous headset's feature index
                // and ends backoff even if the first reconnect query times out.
                session.soc = 0;
                seconds = activeSeconds;
            }
            else if (!result.Percent.HasValue) seconds = Math.Min(60, seconds * 2);
        }
    }

    public void Dispose() => CloseHeadset();

    private void CloseHeadset()
    {
        headset?.Dispose();
        headset = null;
        bridge = soc = 0;
        connectionEvent = null;
    }

    private static bool IsDeviceError(Exception e) =>
        e is IOException or Win32Exception or InvalidDataException or UnauthorizedAccessException;

    private async Task<Reading> ReadAsync()
    {
        token.ThrowIfCancellationRequested();
        try
        {
            if (mouse)
            {
                // VXE has no verified battery event. Don't leave a mouse handle open
                // between requests or process unrelated reports while idle.
                using var file = Hid.OpenForQuery(endpoint);
                return await ReadMouse(file);
            }
            connectionEvent = null;
            headset ??= Hid.OpenForQuery(endpoint);
            return await ReadHeadset(headset);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            CloseHeadset();
            return device with { Status = "응답 시간 초과" };
        }
        catch (Exception e) when (IsDeviceError(e))
        {
            CloseHeadset();
            token.ThrowIfCancellationRequested();
            return device with { Status = $"조회 실패 · {e.Message}" };
        }
    }

    private async Task WaitAsync(TimeSpan delay, bool online)
    {
        if (headset == null)
        {
            await Task.Delay(delay, token);
            return;
        }

        // Only a confirmed bridge power transition shortens the polling interval.
        // A response from G HUB or another client is not a battery notification.
        long started = Environment.TickCount64;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(delay);
        try
        {
            var packet = new byte[64];
            while (!connectionEvent.HasValue || connectionEvent.Value == online)
                await ReceiveHeadsetFrame(headset, packet, timeout.Token);
            await Task.Delay(350, timeout.Token); // let the wireless link settle
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { }
        catch (Exception e) when (IsDeviceError(e))
        {
            CloseHeadset();
            var remaining = delay - TimeSpan.FromMilliseconds(Environment.TickCount64 - started);
            if (remaining > TimeSpan.Zero) await Task.Delay(remaining, token);
        }
    }

    // CompX V1. Only request receiver status, battery and model. No setting reports.
    private async Task<byte[]> MouseRequest(FileStream file, byte command)
    {
        token.ThrowIfCancellationRequested();
        if (command is not (3 or 4 or 0x10)) throw new ArgumentOutOfRangeException(nameof(command));
        var packet = new byte[17];
        packet[0] = 8;
        packet[1] = command;
        packet[^1] = (byte)(0x55 - 8 - command);
        if (Hid.HidD_SetOutputReport(file.SafeFileHandle, packet, packet.Length) == 0)
            throw new Win32Exception(Marshal.GetLastWin32Error());
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(950);
        while (true)
        {
            int n = await file.ReadAsync(packet, timeout.Token);
            if (n == 0) throw new EndOfStreamException();
            if (n != 17 || packet[0] != 8 || packet[1] != command) continue;
            if ((packet.Sum(b => (int)b) & 255) != 0x55 || packet[2] != 0 || packet[5] is 0 or > 10)
                throw new InvalidDataException($"VXE 응답 검증 실패 ({command:X2}, 상태 {packet[2]}, 길이 {packet[5]})");
            return packet;
        }
    }

    private async Task<Reading> ReadMouse(FileStream file)
    {
        var online = await MouseRequest(file, 3);
        if (online[6] == 0)
        {
            modelChecked = false;
            return device with { Status = "마우스 연결 안 됨 또는 절전 중" };
        }
        if (online[6] != 1) throw new InvalidDataException("마우스 연결 상태 오류");
        var power = await MouseRequest(file, 4);
        if (power[6] > 100 || power[7] > 1) throw new InvalidDataException("마우스 잔량 응답 오류");
        var status = power[5] >= 2 && power[7] == 1 ? "충전 신호 감지" : "무선 연결";
        if (power[5] >= 4) status += $" · {(power[8] * 256 + power[9]) / 1000.0:F3} V";
        if (!modelChecked)
        {
            modelChecked = true;
            try
            {
                var model = await MouseRequest(file, 0x10);
                if (model[5] >= 2)
                    device = device with { Name = model[6] == 2 && model[7] == 11 ? "VXE R1" : "VXE 마우스" };
            }
            catch (Exception e) when (!token.IsCancellationRequested && (IsDeviceError(e) || e is OperationCanceledException))
            {
                // Model lookup is optional and must not discard a verified reading.
            }
        }
        return device with { Percent = power[6], Status = status, IsCharging = power[5] >= 2 ? power[7] == 1 : null };
    }

    private async Task<int> ReceiveHeadsetFrame(FileStream file, byte[] packet, CancellationToken deadline)
    {
        while (true)
        {
            int n = await file.ReadAsync(packet, deadline);
            if (n == 0) throw new EndOfStreamException();
            if (n < 6 || packet[0] != 0x50 || packet[1] != 0x23) continue;
            int end = packet[2] + 3;
            if (end > n || end < 6 || packet[3] != 0) continue;
            // Centurion bridge connection event: [bridge, 0x00, 0x00, connected].
            // https://github.com/Sapd/HeadsetControl/blob/master/lib/devices/protocols/logitech_centurion_protocol.hpp#L258-L271
            // Preserve an event even if it arrives between a request and its reply.
            if (end >= 8 && bridge != 0 && packet[4] == bridge && packet[5] == 0 &&
                packet[6] == 0 && packet[7] <= 1)
                connectionEvent = packet[7] == 1;
            return end;
        }
    }

    private async Task<byte[]> HeadsetRequest(FileStream file, byte[] request, byte[] expected, int dataBytes)
    {
        var packet = new byte[64];
        packet[0] = 0x50;
        packet[1] = 0x23;
        packet[2] = (byte)(1 + request.Length);
        request.CopyTo(packet, 4);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(1400);
        await file.WriteAsync(packet, timeout.Token);
        while (true)
        {
            int end = await ReceiveHeadsetFrame(file, packet, timeout.Token);
            if (packet[4] == 0xFF && end >= 8 && packet[5] == request[0] && packet[6] == request[1])
                throw new InvalidDataException($"A20 X 요청 거절 ({packet[7]:X2})");
            if (!packet.AsSpan(4, end - 4).StartsWith(expected)) continue; // Skip bridge ACKs.
            int start = 4 + expected.Length;
            if (end - start < dataBytes) throw new InvalidDataException("불완전한 A20 X 응답");
            return packet[start..end];
        }
    }

    private async Task<Reading> ReadHeadset(FileStream file)
    {
        // The bridge belongs to this receiver. The battery feature belongs to
        // the remote headset and must be rediscovered after a wireless disconnect.
        if (bridge == 0)
            bridge = (await HeadsetRequest(file, [0, 1, 0, 3], [0, 1], 1))[0];
        if (bridge is 0 or 255) throw new InvalidDataException("무선 브리지 미지원");
        var status = await HeadsetRequest(file, [bridge, 1], [bridge, 1], 4);
        if (status[2] == 0 && status[3] == 0)
        {
            soc = 0;
            return device with { Status = "수신기 연결 · 헤드셋 미연결" };
        }

        if (soc == 0)
            soc = (await HeadsetRequest(file, [bridge, 0x11, 0, 5, 0, 0, 1, 1, 4],
                [bridge, 0x10, 0, 6, 0, 0, 1], 3))[0];
        if (soc is 0 or 255) throw new InvalidDataException("배터리 기능 미지원");
        var power = await HeadsetRequest(file, [bridge, 0x11, 0, 3, 0, soc, 1],
            [bridge, 0x10, 0, 6, 0, soc, 1], 3);
        if (power[0] > 100) throw new InvalidDataException("헤드셋 잔량 응답 오류");
        return device with
        {
            Percent = power[0],
            IsCharging = power[2] switch { 0 => false, 1 or 2 => true, _ => null },
            Status = power[2] switch { 0 => "배터리 사용 중", 1 or 2 => "충전 중", _ => "무선 연결" }
        };
    }
}
