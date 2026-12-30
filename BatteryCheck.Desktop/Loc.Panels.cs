namespace BatteryCheck.Desktop;

internal static partial class Loc
{
    private static void AddPanels(Dictionary<string, Translation> t)
    {
        t.Add("BtChecking", new("확인 중", "Checking", "確認中", "正在检查"));
        t.Add("BtAdapter", new("Bluetooth 어댑터", "Bluetooth adapter", "Bluetooth アダプター", "蓝牙适配器"));
        t.Add("BtCheckCapabilities", new("지원 기능을 확인하고 있습니다.", "Checking supported features…", "対応機能を確認しています。", "正在检查支持的功能。"));
        t.Add("BtOpenSettings", new("Windows Bluetooth 설정 열기", "Open Bluetooth settings in Windows", "Windows の Bluetooth 設定を開く", "打开 Windows 蓝牙设置"));
        t.Add("BtSettings", new("Windows 설정", "Windows settings", "Windows 設定", "Windows 设置"));
        t.Add("BtRefreshNow", new("지금 새로 고침", "Refresh now", "今すぐ更新", "立即刷新"));
        t.Add("BtRefreshDevices", new("Bluetooth 목록 새로 고침", "Refresh Bluetooth devices", "Bluetooth デバイスの一覧を更新", "刷新蓝牙设备列表"));
        t.Add("BtPaired", new("페어링된 장치", "Paired devices", "ペアリング済みのデバイス", "已配对的设备"));
        t.Add("BtCheckPaired", new("페어링된 장치 확인 중", "Checking paired devices…", "ペアリング済みのデバイスを確認中", "正在检查已配对的设备"));
        t.Add("BtGattNote", new("앱 연결은 Bluetooth LE의 GATT 연결만 유지하며, 이 화면을 닫아도 앱을 종료할 때까지 계속됩니다.", "App connections use Bluetooth LE (GATT) and stay active after you close this window until you quit Battery Check.", "アプリ接続は Bluetooth LE の GATT 接続のみを使用します。この画面を閉じてもアプリを終了するまで接続が続きます。", "应用连接仅使用低功耗蓝牙（GATT）。关闭此窗口后，连接将一直保持到退出应用。"));
        t.Add("BtWindowsNote", new("다른 앱의 연결은 유지됩니다. 오디오와 입력 장치 등 시스템 전체의 연결과 해제는 Windows 설정에서 관리하세요.", "Other apps stay connected. Use Windows settings to manage system connections for audio, input and other devices.", "他のアプリの接続には影響しません。オーディオ機器や入力機器などのシステム全体の接続と切断は、Windows の設定で管理してください。", "其他应用的连接不受影响。请在 Windows 设置中管理音频设备、输入设备等的系统连接。"));

        t.Add("BtIncomplete", new("일부 정보 미확인", "Some details unavailable", "一部の情報を取得できません", "部分信息不可用"));
        t.Add("BtCheckedAt", new("{0:HH:mm:ss} 확인", "Checked at {0:HH:mm:ss}", "{0:HH:mm:ss} に確認", "上次检查 {0:HH:mm:ss}"));
        t.Add("BtTimeout", new("응답 시간 초과", "Timed out", "タイムアウト", "响应超时"));
        t.Add("BtFailed", new("조회 실패", "Check failed", "取得失敗", "查询失败"));
        t.Add("BtDevicesUnavailable", new("장치를 확인할 수 없습니다", "Couldn’t check devices", "デバイスを確認できません", "无法检查设备"));
        t.Add("BtCheckWindows", new("Windows 설정에서 Bluetooth 상태를 확인하세요.", "Check Bluetooth in Windows settings.", "Windows の設定で Bluetooth の状態を確認してください。", "请在 Windows 设置中检查蓝牙状态。"));
        t.Add("BtShowPrevious", new("  ·  이전 정보 표시 중", "  ·  Showing previous results", "  ·  前回の情報を表示中", "  ·  正在显示上次的结果"));
        t.Add("BtUnknownAdapter", new("Bluetooth 어댑터 미확인", "Bluetooth adapter unavailable", "Bluetooth アダプターを確認できません", "无法确认蓝牙适配器"));
        t.Add("BtNoAdapter", new("Bluetooth 어댑터 없음", "No Bluetooth adapter", "Bluetooth アダプターがありません", "无蓝牙适配器"));
        t.Add("BtPowerOn", new("전원 켜짐", "On", "オン", "已开启"));
        t.Add("BtPowerOff", new("전원 꺼짐", "Off", "オフ", "已关闭"));
        t.Add("BtDisabled", new("사용 중지", "Disabled", "無効", "已禁用"));
        t.Add("BtNotDetected", new("미감지", "Not detected", "未検出", "未检测到"));
        t.Add("BtPowerUnknown", new("전원 미확인", "Power unknown", "電源状態不明", "电源状态未知"));
        t.Add("BtAdapterHint", new("Windows에서 어댑터와 드라이버 상태를 확인하세요.", "Check the adapter and driver in Windows.", "Windows でアダプターとドライバーの状態を確認してください。", "请在 Windows 中检查适配器和驱动程序的状态。"));
        t.Add("BtSupported", new("지원", "supported", "対応", "支持"));
        t.Add("BtUnsupported", new("미지원", "unsupported", "非対応", "不支持"));
        t.Add("BtUnknown", new("미확인", "unknown", "不明", "未知"));
        t.Add("BtCentral", new("중앙 역할", "Central role", "セントラル機能", "中心设备角色"));
        t.Add("BtPeripheral", new("주변 장치 역할", "Peripheral role", "ペリフェラル機能", "外围设备角色"));
        t.Add("BtExtendedAdvertising", new("확장 광고", "Extended advertising", "拡張アドバタイジング", "扩展广播"));
        t.Add("BtNothingToShow", new("표시할 장치가 없습니다", "No devices to show", "表示するデバイスがありません", "没有可显示的设备"));
        t.Add("BtVrHint", new("VR 장치 감지를 켜면 페어링된 VR 장치도 표시됩니다.", "Turn on VR detection to include paired VR devices.", "VR デバイスの検出をオンにすると、ペアリング済みの VR デバイスも表示されます。", "开启 VR 设备检测，即可显示已配对的 VR 设备。"));
        t.Add("BtListUnavailable", new("장치 목록을 확인할 수 없습니다", "Device list unavailable", "デバイス一覧を取得できません", "无法获取设备列表"));
        t.Add("BtPermissionsHint", new("Windows의 Bluetooth 상태와 접근 권한을 확인하세요.", "Check Bluetooth and access permissions in Windows.", "Windows で Bluetooth の状態とアクセス許可を確認してください。", "请在 Windows 中检查蓝牙状态和访问权限。"));
        t.Add("BtConnectAdapter", new("Bluetooth 어댑터를 연결하면 장치 목록이 자동으로 갱신됩니다.", "The list updates automatically when you connect a Bluetooth adapter.", "Bluetooth アダプターを接続すると、デバイス一覧が自動で更新されます。", "连接蓝牙适配器后，设备列表会自动更新。"));
        t.Add("BtOff", new("Bluetooth가 꺼져 있습니다", "Bluetooth is off", "Bluetooth がオフです", "蓝牙已关闭"));
        t.Add("BtEnableHint", new("Windows 설정에서 Bluetooth를 켜면 연결 상태를 확인할 수 있습니다.", "Turn on Bluetooth in Windows settings to see connection status.", "Windows の設定で Bluetooth をオンにすると、接続状態を確認できます。", "请在 Windows 设置中开启蓝牙以查看连接状态。"));
        t.Add("BtNoPairs", new("페어링된 장치가 없습니다", "No paired devices", "ペアリング済みのデバイスがありません", "暂无已配对的设备"));
        t.Add("BtPairHint", new("Windows 설정에서 Bluetooth 장치를 추가하면 여기에 표시됩니다.", "Bluetooth devices you add in Windows settings appear here.", "Windows の設定で Bluetooth デバイスを追加すると、ここに表示されます。", "在 Windows 设置中添加蓝牙设备后，设备会显示在这里。"));
        t.Add("BtOpenFailed", new("설정을 열지 못했습니다. Windows 설정에서 Bluetooth를 검색하세요.", "Couldn’t open settings. Search for Bluetooth in Windows settings.", "設定を開けませんでした。Windows の設定で Bluetooth を検索してください。", "无法打开设置。请在 Windows 设置中搜索蓝牙。"));
        t.Add("BtRequestFailed", new("이 장치의 앱 연결을 요청할 수 없습니다. Windows 설정에서 페어링과 연결 상태를 확인하세요.", "Couldn’t request an app connection. Check pairing and connection status in Windows settings.", "このデバイスへのアプリ接続を要求できません。Windows の設定でペアリングと接続の状態を確認してください。", "无法请求应用连接。请在 Windows 设置中检查配对和连接状态。"));
        t.Add("BtRequestTimeout", new("앱 연결 요청 시간이 초과되었습니다.", "The app connection request timed out.", "アプリ接続の要求がタイムアウトしました。", "应用连接请求超时。"));
        t.Add("BtConnectFailed", new("앱 연결에 실패했습니다. 장치의 전원과 Windows 접근 권한을 확인하세요.", "The app couldn’t connect. Check the device’s power and access permissions in Windows.", "アプリ接続に失敗しました。デバイスの電源と Windows のアクセス許可を確認してください。", "应用连接失败。请检查设备电源和 Windows 访问权限。"));

        t.Add("BtConnected", new("연결됨", "Connected", "接続済み", "已连接"));
        t.Add("BtDisconnected", new("연결 안 됨", "Not connected", "未接続", "未连接"));
        t.Add("BtUnknownState", new("상태 미확인", "Status unknown", "状態不明", "状态未知"));
        t.Add("BtPendingGatt", new("앱 GATT 연결 대기 중", "Waiting for the app’s GATT connection", "アプリの GATT 接続を待機中", "正在等待应用建立 GATT 连接"));
        t.Add("BtActiveGatt", new("앱 GATT 연결 유지 중", "App GATT connection active", "アプリの GATT 接続を維持中", "应用正在保持 GATT 连接"));
        t.Add("BtGamepad", new("게임 패드", "Gamepad", "ゲームパッド", "游戏手柄"));
        t.Add("BtVrDevice", new("VR 장치", "VR device", "VR デバイス", "VR 设备"));
        t.Add("BtWindowsAction", new("Windows 설정 ↗", "Settings ↗", "Windows 設定 ↗", "Windows 设置 ↗"));
        t.Add("BtRequesting", new("요청 중…", "Requesting…", "要求中…", "正在请求…"));
        t.Add("BtDisconnect", new("앱 연결 해제", "Disconnect app", "アプリ接続を解除", "断开应用连接"));
        t.Add("BtConnect", new("앱 연결", "Connect app", "アプリ接続", "应用连接"));
        t.Add("BtActionName", new("{0} {1}", "{1} · {0}", "{0} の{1}", "{0} · {1}"));
        t.Add("BtClassicHelp", new("Windows 설정에서 Classic 장치의 연결을 관리합니다.", "Manage Bluetooth Classic connections in Windows settings.", "Bluetooth Classic デバイスの接続は Windows の設定で管理します。", "在 Windows 设置中管理经典蓝牙设备的连接。"));
        t.Add("BtDisconnectHelp", new("Battery Check가 요청한 GATT 연결만 해제합니다.", "Release only the GATT connection requested by Battery Check.", "Battery Check が要求した GATT 接続だけを解除します。", "仅断开 Battery Check 请求的 GATT 连接。"));
        t.Add("BtEnableHelp", new("Bluetooth를 켜고 LE 중앙 역할을 지원하는 어댑터를 확인하세요.", "Turn on Bluetooth and check that the adapter supports the LE central role.", "Bluetooth をオンにし、アダプターが LE セントラル機能に対応しているか確認してください。", "请开启蓝牙，并确认适配器支持低功耗蓝牙中心设备角色。"));
        t.Add("BtConnectHelp", new("장치가 통신 범위에 들어오면 Battery Check의 GATT 연결을 유지합니다.", "Keep Battery Check’s GATT connection active when this device is in range.", "デバイスが通信範囲内にあるときに Battery Check の GATT 接続を維持します。", "设备进入通信范围后，保持 Battery Check 的 GATT 连接。"));

        t.Add("ScLock", new("한 화면에 위젯 고정", "Keep widget on one display", "ウィジェットを 1 つの画面に固定", "将小组件固定在一个屏幕上"));
        t.Add("ScConnected", new("연결된 화면", "Connected displays", "接続中のディスプレイ", "已连接的显示器"));
        t.Add("ScCurrent", new("  ·  위젯 위치", "  ·  Widget here", "  ·  ウィジェットの位置", "  ·  小组件位置"));
        t.Add("ScResetHelp", new("100%로 복원", "Reset to 100%", "100% に戻す", "恢复到 100%"));
        t.Add("ScResetSize", new("위젯 크기 100%로 복원", "Reset widget size to 100%", "ウィジェットのサイズを 100% に戻す", "将小组件大小恢复到 100%"));
        t.Add("ScDefaultSize", new("기본 크기", "Default size", "標準サイズ", "默认大小"));
        t.Add("ScSize", new("위젯 크기", "Widget size", "ウィジェットのサイズ", "小组件大小"));
        t.Add("ScSizeHint", new("글자와 아이콘, 배터리 막대의 크기를 함께 조절합니다.", "Resize the text, icons and battery bars together.", "文字、アイコン、バッテリーバーのサイズをまとめて調整します。", "同时调整文字、图标和电量条的大小。"));
        t.Add("ScReduce", new("5% 줄이기", "Reduce by 5%", "5% 縮小", "缩小 5%"));
        t.Add("ScSmaller", new("위젯 크기 줄이기", "Make widget smaller", "ウィジェットを縮小", "缩小小组件"));
        t.Add("ScEnlarge", new("5% 키우기", "Increase by 5%", "5% 拡大", "放大 5%"));
        t.Add("ScLarger", new("위젯 크기 키우기", "Make widget larger", "ウィジェットを拡大", "放大小组件"));
        t.Add("ScSingle", new("화면을 두 개 이상 연결하면 위젯을 한 화면에 고정할 수 있습니다.", "Connect at least two displays to keep the widget on a single display.", "ディスプレイを 2 台以上接続すると、ウィジェットを 1 つの画面に固定できます。", "连接两台或更多显示器后，即可将小组件固定在一个屏幕上。"));
        t.Add("ScLocked", new("아래에서 화면을 선택하세요. 위젯은 선택한 화면 안에서만 움직입니다.", "Choose a display below. The widget stays within that display.", "下の一覧から画面を選択してください。ウィジェットは選択した画面内でのみ移動できます。", "请在下方选择屏幕。小组件只能在所选屏幕内移动。"));
        t.Add("ScFree", new("위젯을 다른 화면으로 자유롭게 옮길 수 있습니다.", "You can move the widget freely between displays.", "ウィジェットを別の画面に自由に移動できます。", "你可以在不同屏幕之间自由移动小组件。"));
        t.Add("ScPrimary", new("{0}  ·  주 화면", "{0}  ·  Main display", "{0}  ·  メイン", "{0}  ·  主屏幕"));
        t.Add("ScDisplay", new("디스플레이 {0}", "Display {0}", "ディスプレイ {0}", "显示器 {0}"));
    }
}
