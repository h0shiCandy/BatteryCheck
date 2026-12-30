using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;
using Windows.Storage.Streams;

namespace BatteryCheck;

internal static partial class BluetoothScan
{
    private const string Model = "System.Devices.Aep.ModelName";
    private const string Container = "System.Devices.Aep.ContainerId";
    private const string Charging = "System.Devices.ChargingState";
    private const string BatteryPlusCharging = "System.Devices.BatteryPlusCharging";
    private const string Major = "System.Devices.Aep.Bluetooth.Cod.Major";
    private const string Minor = "System.Devices.Aep.Bluetooth.Cod.Minor";
    private const string Appearance = "System.Devices.Aep.Bluetooth.Le.Appearance";
    private static readonly string[] BatteryKeys = ["System.Devices.BatteryLife", "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2"];
    internal static readonly string[] TraitKeys = [Model, Major, Minor, Appearance];
    private static readonly string[] Keys = [.. BatteryKeys, .. TraitKeys, Container, Charging, BatteryPlusCharging];

    internal static Task MonitorAsync(bool detectVr, Action<IReadOnlyList<Reading>> publish, CancellationToken token)
        => new BluetoothMonitor(detectVr, publish, token).RunAsync();

    private static Reading Diagnostic(string status) =>
        new("Bluetooth", "Windows", null, status) { Traits = DeviceTraits.Bluetooth };

    private static string ConnectedSelector(bool le) => le
        ? BluetoothLEDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected)
        : BluetoothDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected);

    private static Reading? Endpoint(DeviceInformation device, bool le, bool detectVr)
    {
        var connection = le ? "Bluetooth LE" : "Bluetooth";
        var name = string.IsNullOrWhiteSpace(device.Name) ? connection : device.Name;
        var id = Reading.Key("bluetooth", device.Id);
        var traits = Identify(device, id, name);
        // Filter before opening any LE service on a recognized VR peripheral.
        if (!detectVr && traits.HasFlag(DeviceTraits.Vr)) return null;
        int? level = WindowsBattery(device);
        device.Properties.TryGetValue(Charging, out var state);
        device.Properties.TryGetValue(BatteryPlusCharging, out var combined);
        bool? charging = WindowsCharging(state, combined);
        return new(name, connection, level, charging == true ? "충전 중" : level.HasValue ? "Windows 보고값" : "배터리 정보 없음")
        {
            Id = id, Kind = "bluetooth", DefaultVisible = true, Traits = traits, IsCharging = charging,
            ContainerId = device.Properties.TryGetValue(Container, out var value) && value is Guid group
                ? group : Guid.Empty
        };
    }

    internal static bool? WindowsCharging(object? state, object? combined) => state switch
    {
        byte value when value <= 1 => value == 1,
        _ when combined is byte value && value is >= 101 and <= 200 => true,
        _ => null
    };

    internal static async Task<IReadOnlyList<Reading>> QueryAsync(bool detectVr)
    {
        var readings = new List<Reading>();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(9));
        var token = timeout.Token;
        try
        {
            var adapter = await BluetoothAdapter.GetDefaultAsync().AsTask(token);
            if (adapter == null)
                return [Diagnostic("활성 어댑터 없음")];

            // A paired but disconnected device may have a cached percentage. Only ask
            // Windows for endpoints currently connected, never scan or initiate pairing.
            foreach (var le in new[] { false, true })
            {
                var devices = await DeviceInformation.FindAllAsync(ConnectedSelector(le), Keys,
                    DeviceInformationKind.AssociationEndpoint).AsTask(token);
                foreach (var d in devices)
                {
                    if (Endpoint(d, le, detectVr) is not { } reading) continue;
                    if (le && !reading.Percent.HasValue)
                    {
                        try
                        {
                            if (await ReadBatteryServiceAsync(d.Id, token) is int level)
                                reading = reading with { Percent = level, Status = reading.IsCharging == true ? "충전 중" : "배터리 서비스" };
                        }
                        catch (Exception e) when (e is not OperationCanceledException)
                        {
                            reading = reading with { Status = "배터리 서비스 조회 실패" };
                        }
                    }
                    readings.Add(reading);
                }
            }
            if (readings.Count == 0) readings.Add(Diagnostic("연결된 장치 없음"));
        }
        catch (Exception e)
        {
            readings.Add(Diagnostic(e is OperationCanceledException ? "응답 시간 초과" : $"조회 실패 (0x{e.HResult:X8})"));
        }
        return readings;
    }

    internal static DeviceTraits Identify(DeviceInformation device, string id, string name)
    {
        var traits = Reading.Lookup(id, name);
        if (device.Properties.TryGetValue(Model, out var model) && model is string modelName)
            traits |= Reading.Lookup(id, modelName);
        if (IsGamepad(device)) traits |= DeviceTraits.Gamepad;
        return traits;
    }

    private static bool IsGamepad(DeviceInformation device)
    {
        // Bluetooth SIG Appearance 0x03C4 = HID gamepad.
        var properties = device.Properties;
        return (properties.TryGetValue(Appearance, out var appearance) && appearance is ushort code && code == 0x03C4) ||
               (properties.TryGetValue(Major, out var major) && major is ushort category && category == (ushort)BluetoothMajorClass.Peripheral &&
                properties.TryGetValue(Minor, out var minor) && minor is ushort type && type == (ushort)BluetoothMinorClass.PeripheralGamepad);
    }

    private static int? WindowsBattery(DeviceInformation device)
    {
        foreach (var key in BatteryKeys)
        {
            if (!device.Properties.TryGetValue(key, out var value)) continue;
            int level = value switch { byte b => b, ushort s => s, int i => i, uint u when u <= 100 => (int)u, _ => -1 };
            if (level is >= 0 and <= 100) return level;
        }
        return null;
    }

    private static async Task<int?> ReadBatteryServiceAsync(string id, CancellationToken token)
    {
        using var device = await BluetoothLEDevice.FromIdAsync(id).AsTask(token);
        if (device?.ConnectionStatus != BluetoothConnectionStatus.Connected) return null;
        var services = await device.GetGattServicesForUuidAsync(GattServiceUuids.Battery).AsTask(token);
        try
        {
            if (services.Status != GattCommunicationStatus.Success) return null;
            foreach (var service in services.Services)
            {
                var chars = await service.GetCharacteristicsForUuidAsync(GattCharacteristicUuids.BatteryLevel).AsTask(token);
                if (chars.Status != GattCommunicationStatus.Success) continue;
                foreach (var ch in chars.Characteristics)
                {
                    if (!ch.CharacteristicProperties.HasFlag(GattCharacteristicProperties.Read)) continue;
                    var result = await ch.ReadValueAsync(BluetoothCacheMode.Uncached).AsTask(token);
                    if (result.Status == GattCommunicationStatus.Success && BatteryLevel(result.Value) is int level)
                        return level;
                }
            }
            return null;
        }
        finally { foreach (var service in services.Services) service.Dispose(); }
    }

    private static int? BatteryLevel(IBuffer? buffer)
    {
        if (buffer?.Length != 1) return null;
        using var reader = DataReader.FromBuffer(buffer);
        int level = reader.ReadByte();
        return level <= 100 ? level : null;
    }
}
