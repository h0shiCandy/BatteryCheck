using System.Text.RegularExpressions;

namespace BatteryCheck.Desktop;

internal static partial class Loc
{
    // Keep scanner results and saved identities in their original form. Only
    // match labels produced by the providers when presenting a device.
    private static class DeviceLabels
    {
        internal static readonly Dictionary<string, string> Names = new(StringComparer.Ordinal);
        internal static readonly Dictionary<string, string> Status = new(StringComparer.Ordinal);
    }

    private static void AddDevices(Dictionary<string, Translation> t)
    {
        void Name(string key, string ko, string en, string ja, string zh)
        {
            DeviceLabels.Names.Add(ko, key);
            t.Add(key, new(ko, en, ja, zh));
        }
        void Status(string key, string ko, string en, string ja, string zh)
        {
            DeviceLabels.Status.Add(ko, key);
            t.Add(key, new(ko, en, ja, zh));
        }

        t.Add("DvBluetooth", new("블루투스", "Bluetooth", "Bluetooth", "蓝牙"));
        t.Add("DvRadio", new("2.4GHz 무선", "2.4 GHz wireless", "2.4 GHz ワイヤレス", "2.4 GHz 无线"));
        t.Add("DvWired", new("유선", "Wired", "有線", "有线"));
        t.Add("DvUsb", new("USB", "USB", "USB", "USB"));
        t.Add("DvNetwork", new("Wi-Fi / 로컬 네트워크", "Wi-Fi / local network", "Wi-Fi / ローカルネットワーク", "Wi-Fi / 局域网"));
        t.Add("DvVr", new("VR 주변기기", "VR accessory", "VR 周辺機器", "VR 外设"));

        Name("DvGamepad", "게임패드", "Gamepad", "ゲームパッド", "游戏手柄");
        Name("DvUsbInput", "USB 입력 장치", "USB input device", "USB 入力デバイス", "USB 输入设备");
        Name("DvVxeMouse", "VXE 마우스", "VXE mouse", "VXE マウス", "VXE 鼠标");
        Name("DvAdapter", "Bluetooth 어댑터", "Bluetooth adapter", "Bluetooth アダプター", "蓝牙适配器");
        Name("DvUnnamed", "이름 없는 장치", "Unnamed device", "名前のないデバイス", "未命名设备");
        Name("DvNare", "나래 페이셜", "Nare Facial", "Nare Facial", "Nare Facial");
        Name("DvDirect", "Wi-Fi Direct 장치", "Wi-Fi Direct device", "Wi-Fi Direct デバイス", "Wi-Fi Direct 设备");
        Name("DvUpnp", "UPnP 장치", "UPnP device", "UPnP デバイス", "UPnP 设备");
        Name("DvWsd", "WSD 장치", "WSD device", "WSD デバイス", "WSD 设备");
        Name("DvHeadset", "VR 헤드셋", "VR headset", "VR ヘッドセット", "VR 头显");
        Name("DvController", "VR 컨트롤러", "VR controller", "VR コントローラー", "VR 控制器");
        Name("DvQuestController", "Quest 2 컨트롤러", "Quest 2 controller", "Quest 2 コントローラー", "Quest 2 控制器");
        Name("DvTracker", "VR 트래커", "VR tracker", "VR トラッカー", "VR 追踪器");
        t.Add("DvLeft", new("{0} 왼쪽", "{0} (left)", "{0}（左）", "{0}（左）"));
        t.Add("DvRight", new("{0} 오른쪽", "{0} (right)", "{0}（右）", "{0}（右）"));
        Name("DvLeftFoot", "VIVE 트래커 · 왼발", "VIVE Tracker · Left foot", "VIVE トラッカー · 左足", "VIVE 追踪器 · 左脚");
        Name("DvRightFoot", "VIVE 트래커 · 오른발", "VIVE Tracker · Right foot", "VIVE トラッカー · 右足", "VIVE 追踪器 · 右脚");
        Name("DvWaist", "VIVE 트래커 · 허리", "VIVE Tracker · Waist", "VIVE トラッカー · 腰", "VIVE 追踪器 · 腰部");
        Name("DvChest", "VIVE 트래커 · 가슴", "VIVE Tracker · Chest", "VIVE トラッカー · 胸", "VIVE 追踪器 · 胸部");
        Name("DvLeftElbow", "VIVE 트래커 · 왼쪽 팔꿈치", "VIVE Tracker · Left elbow", "VIVE トラッカー · 左肘", "VIVE 追踪器 · 左肘");
        Name("DvRightElbow", "VIVE 트래커 · 오른쪽 팔꿈치", "VIVE Tracker · Right elbow", "VIVE トラッカー · 右肘", "VIVE 追踪器 · 右肘");
        Name("DvLeftKnee", "VIVE 트래커 · 왼쪽 무릎", "VIVE Tracker · Left knee", "VIVE トラッカー · 左膝", "VIVE 追踪器 · 左膝");
        Name("DvRightKnee", "VIVE 트래커 · 오른쪽 무릎", "VIVE Tracker · Right knee", "VIVE トラッカー · 右膝", "VIVE 追踪器 · 右膝");
        Name("DvUnassigned", "VIVE 트래커 · 역할 미지정", "VIVE Tracker · Unassigned", "VIVE トラッカー · 役割未設定", "VIVE 追踪器 · 未分配");

        Status("DvEnumFailed", "장치 열거 실패", "Could not list devices", "デバイス一覧の取得に失敗", "无法列出设备");
        Status("DvNoInfo", "배터리 정보 없음", "No battery information", "バッテリー情報なし", "无电池信息");
        Status("DvUnknownWireless", "무선 여부 및 잔량 미확인", "Wireless status and charge unknown", "無線接続と残量が不明", "无线状态和电量未知");
        Status("DvAsWired", "유선으로 인식", "Detected as wired", "有線として認識", "识别为有线设备");
        Status("DvUsbPad", "USB 감지 · 잔량 미제공", "USB detected · Battery unavailable", "USB 検出 · 残量情報なし", "已检测到 USB · 无电量信息");
        Status("DvEmpty", "방전", "Empty", "電池切れ", "电量耗尽");
        Status("DvLow", "낮음", "Low", "低", "低");
        Status("DvMedium", "보통", "Medium", "中", "中");
        Status("DvFull", "충분", "High", "高", "高");
        Status("DvLevelUnknown", "단계 확인 불가", "Charge level unavailable", "残量レベルを取得できません", "无法获取电量级别");
        Status("DvTypeUnknown", "배터리 유형 미확인", "Unknown battery type", "バッテリーの種類が不明", "电池类型未知");
        Status("DvNoAdapter", "활성 어댑터 없음", "No active adapter", "有効なアダプターなし", "没有可用的适配器");
        Status("DvTimeout", "응답 시간 초과", "Request timed out", "応答タイムアウト", "响应超时");
        Status("DvPartial", "일부 장치 조회 실패", "Some devices did not respond", "一部のデバイスの照会に失敗", "部分设备查询失败");
        Status("DvNone", "연결된 장치 없음", "No devices connected", "接続中のデバイスなし", "未连接设备");
        Status("DvAdapterFailed", "어댑터 조회 실패", "Could not query adapter", "アダプターの照会に失敗", "适配器查询失败");
        Status("DvByWindows", "Windows 보고값", "Reported by Windows", "Windows の報告値", "由 Windows 提供");
        Status("DvBatteryService", "배터리 서비스", "Battery service", "バッテリーサービス", "电池服务");
        Status("DvServiceFailed", "배터리 서비스 조회 실패", "Could not read battery service", "バッテリーサービスの読み取りに失敗", "无法读取电池服务");
        Status("DvNoResponse", "응답 없음", "No response", "応答なし", "无响应");
        Status("DvConnected", "연결됨", "Connected", "接続済み", "已连接");
        Status("DvConnectedUnknown", "연결됨 · 잔량 미확인", "Connected · Charge unknown", "接続済み · 残量不明", "已连接 · 电量未知");
        Status("DvReceiver", "USB 무선 수신기", "USB wireless receiver", "USB ワイヤレスレシーバー", "USB 无线接收器");
        Status("DvSteamOff", "SteamVR 꺼짐 · VR 장치 잔량 미확인", "SteamVR off · VR battery unknown", "SteamVR 停止中 · VR 機器の残量不明", "SteamVR 已关闭 · VR 设备电量未知");
        Status("DvVrFailed", "OpenVR 조회 실패", "OpenVR query failed", "OpenVR の照会に失敗", "OpenVR 查询失败");
        Status("DvSteamPath", "SteamVR 설치 경로 미확인", "SteamVR installation not found", "SteamVR のインストール先が不明", "找不到 SteamVR 安装路径");
        Status("DvVrLibrary", "OpenVR 라이브러리 로드 실패", "Could not load OpenVR library", "OpenVR ライブラリの読み込みに失敗", "无法加载 OpenVR 库");
        Status("DvVrInterface", "OpenVR 인터페이스 미지원", "Unsupported OpenVR interface", "未対応の OpenVR インターフェイス", "不支持此 OpenVR 接口");
        Status("DvNoVr", "연결된 VR 장치 없음", "No VR devices connected", "接続中の VR 機器なし", "未连接 VR 设备");
        Status("DvUnsupported", "배터리 정보 미지원", "Battery reporting not supported", "バッテリー情報非対応", "不支持电池信息上报");
        Status("DvUnknownCharge", "배터리 잔량 미확인", "Charge unknown", "バッテリー残量不明", "电池电量未知");
        Status("DvCharging", "충전 중", "Charging", "充電中", "充电中");
        Status("DvNotCharging", "충전 안 함", "Not charging", "充電していません", "未充电");
        Status("DvOnBattery", "배터리 사용 중", "On battery", "バッテリー駆動中", "电池供电中");
        Status("DvMeasured", "잔량 확인", "Charge reported", "残量取得済み", "已获取电量");
        Status("DvChargingSignal", "충전 신호 감지", "Charging detected", "充電を検出", "检测到充电信号");
        Status("DvWireless", "무선 연결", "Wireless connection", "ワイヤレス接続", "无线连接");
        Status("DvMouseOffline", "마우스 연결 안 됨 또는 절전 중", "Mouse disconnected or asleep", "マウス未接続またはスリープ中", "鼠标未连接或处于休眠状态");
        Status("DvMouseLink", "마우스 연결 상태 오류", "Invalid mouse connection status", "マウス接続状態エラー", "鼠标连接状态异常");
        Status("DvMousePower", "마우스 잔량 응답 오류", "Invalid mouse battery response", "マウス残量の応答エラー", "鼠标电量响应异常");
        Status("DvA20Partial", "불완전한 A20 X 응답", "Incomplete A20 X response", "A20 X の応答が不完全", "A20 X 响应不完整");
        Status("DvBridge", "무선 브리지 미지원", "Wireless bridge not supported", "ワイヤレスブリッジ非対応", "不支持无线桥接");
        Status("DvHeadsetOffline", "수신기 연결 · 헤드셋 미연결", "Receiver connected · Headset offline", "レシーバー接続済み · ヘッドセット未接続", "接收器已连接 · 耳机未连接");
        Status("DvNoBatteryFeature", "배터리 기능 미지원", "Battery feature not supported", "バッテリー機能非対応", "不支持电池功能");
        Status("DvHeadsetPower", "헤드셋 잔량 응답 오류", "Invalid headset battery response", "ヘッドセット残量の応答エラー", "耳机电量响应异常");
        Status("DvInterface", "지원되지 않는 인터페이스입니다.", "Unsupported interface.", "未対応のインターフェイスです。", "不支持此接口。");
        Status("DvListChanged", "장치 목록이 변경되었습니다. 다시 검색하세요.", "Device list changed. Scan again.", "デバイス一覧が変更されました。再検索してください。", "设备列表已更改。请重新搜索。");

        // Error codes and driver-supplied messages remain intact.
        Status("DvFailed", "조회 실패", "Query failed", "照会失敗", "查询失败");
        Status("DvHidCount", "HID 목록 크기 조회 실패", "HID list size query failed", "HID 一覧のサイズ取得に失敗", "无法获取 HID 列表大小");
        Status("DvHidList", "HID 목록 조회 실패", "HID list query failed", "HID 一覧の取得に失敗", "无法获取 HID 列表");
        Status("DvA20Refused", "A20 X 요청 거절", "A20 X request rejected", "A20 X が要求を拒否", "A20 X 拒绝了请求");
        Status("DvVrInit", "OpenVR 초기화 실패", "OpenVR initialization failed", "OpenVR の初期化に失敗", "OpenVR 初始化失败");
        Status("DvVrQuery", "OpenVR 인터페이스 조회 실패", "OpenVR interface query failed", "OpenVR インターフェイスの照会に失敗", "OpenVR 接口查询失败");
        t.Add("DvError", new("조회 오류 {0}", "Query error {0}", "照会エラー {0}", "查询错误 {0}"));
        t.Add("DvVrCount", new("VR 장치 {0}개 연결됨", "Connected VR devices · {0}", "VR 機器 {0} 台接続中", "已连接 {0} 台 VR 设备"));
        t.Add("DvVxeError", new("VXE 응답 검증 실패 ({0}, 상태 {1}, 길이 {2})",
            "Invalid VXE response ({0}, status {1}, length {2})", "VXE 応答の検証に失敗（{0}、状態 {1}、長さ {2}）",
            "VXE 响应校验失败（{0}，状态 {1}，长度 {2}）"));
    }

    internal static string DeviceName(string original, string? id = null)
    {
        if (Language == "ko" || string.IsNullOrEmpty(original)) return original;
        if (id?.StartsWith("network:", StringComparison.Ordinal) == true && id != "network:nare" &&
            original is not ("UPnP 장치" or "Wi-Fi Direct 장치" or "WSD 장치")) return original;

        // OpenVR and the paired-device list may append a duplicate index.
        int suffix = original.LastIndexOf(' ');
        if (suffix < 0 || !int.TryParse(original.AsSpan(suffix + 1), out _)) suffix = original.Length;
        var model = original[..suffix];
        if (id?.StartsWith("bluetooth:", StringComparison.Ordinal) == true && model != "이름 없는 장치") return original;
        const string left = " 왼쪽", right = " 오른쪽";
        string? hand = null;
        if (model.EndsWith(left, StringComparison.Ordinal)) { hand = "DvLeft"; model = model[..^left.Length]; }
        else if (model.EndsWith(right, StringComparison.Ordinal)) { hand = "DvRight"; model = model[..^right.Length]; }
        if (DeviceLabels.Names.TryGetValue(model, out var key)) model = T(key);
        if (hand != null) model = F(hand, model);
        return model + original[suffix..];
    }

    internal static string DeviceText(string original)
    {
        if (Language == "ko" || string.IsNullOrEmpty(original)) return original;
        if (DeviceLabels.Status.TryGetValue(original, out var key)) return T(key);
        const string failure = "조회 실패 · ", error = "조회 오류 ", vr = "VR 장치 ", connected = "개 연결됨";
        if (original.StartsWith(failure, StringComparison.Ordinal))
            return T("DvFailed") + " · " + DeviceText(original[failure.Length..]);
        if (original.StartsWith(error, StringComparison.Ordinal)) return F("DvError", original[error.Length..]);
        if (original.StartsWith(vr, StringComparison.Ordinal) && original.EndsWith(connected, StringComparison.Ordinal))
            return F("DvVrCount", original[vr.Length..^connected.Length]);
        int suffix = original.IndexOf(" (", StringComparison.Ordinal);
        if (suffix > 0 && DeviceLabels.Status.TryGetValue(original[..suffix], out key)) return T(key) + original[suffix..];
        if (original.StartsWith("VXE 응답 검증 실패", StringComparison.Ordinal) &&
            Regex.Match(original, @"^VXE 응답 검증 실패 \(([0-9A-F]+), 상태 (\d+), 길이 (\d+)\)$") is { Success: true } match)
            return F("DvVxeError", match.Groups[1].Value, match.Groups[2].Value, match.Groups[3].Value);
        return original;
    }
}
