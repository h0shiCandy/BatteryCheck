using System.Globalization;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;

namespace BatteryCheck.Desktop;

// Settings use short stable codes; visible language choices use their native names.
internal static partial class Loc
{
    private sealed record Translation(string Ko, string En, string Ja, string Zh)
    {
        internal string Current => Language switch { "en" => En, "ja" => Ja, "zh" => Zh, _ => Ko };
    }

    internal static string Language { get; private set; } = "ko";
    internal static string Normalize(string? language) => language is "zh" or "ja" or "en" ? language : "ko";
    private static readonly Dictionary<string, Translation> Labels = Build();

    internal static string T(string key) => Labels[key].Current;
    internal static string F(string key, params object[] values) =>
        string.Format(CultureInfo.GetCultureInfo(CultureName), T(key), values);

    private static string CultureName => Language switch
    {
        "zh" => "zh-CN", "ja" => "ja-JP", "en" => "en-US", _ => "ko-KR"
    };

    internal static void Apply(string code)
    {
        var resources = Application.Current.Resources;
        var next = Normalize(code);
        if (Language == next && resources.Contains("AppLanguage")) return;
        Language = next;
        resources["AppLanguage"] = XmlLanguage.GetLanguage(CultureName);
        resources["AppFont"] = new FontFamily(Language switch
        {
            "ja" => "Segoe UI, Yu Gothic UI, Meiryo, Malgun Gothic",
            "zh" => "Segoe UI, Microsoft YaHei UI, Microsoft YaHei, Malgun Gothic",
            _ => "Segoe UI, Malgun Gothic, Yu Gothic UI, Microsoft YaHei UI"
        });
        foreach (var (key, label) in Labels)
            resources["L." + key] = label.Current;
    }

    private static Dictionary<string, Translation> Build()
    {
        var t = new Dictionary<string, Translation>(StringComparer.Ordinal);
        t.Add("OptionsTitle", new("Battery Check 옵션", "Battery Check Options", "Battery Check オプション", "Battery Check 选项"));
        t.Add("Options", new("옵션", "Options", "オプション", "选项"));
        t.Add("WidgetTab", new("위젯 설정", "Widget", "ウィジェット", "小组件"));
        t.Add("BluetoothTab", new("블루투스 정보", "Bluetooth", "Bluetooth 情報", "蓝牙信息"));
        t.Add("AppearanceTab", new("커스터마이징", "Appearance", "カスタマイズ", "个性化"));
        t.Add("ScreenTab", new("화면 옵션", "Display", "画面設定", "显示设置"));
        t.Add("OtherTab", new("기타 옵션", "Other", "その他", "其他选项"));
        t.Add("Close", new("닫기", "Close", "閉じる", "关闭"));
        t.Add("Cancel", new("취소", "Cancel", "キャンセル", "取消"));
        t.Add("Save", new("저장", "Save", "保存", "保存"));
        t.Add("Reset", new("초기화", "Reset", "リセット", "重置"));
        t.Add("Refresh", new("새로 고침", "Refresh", "更新", "刷新"));
        t.Add("RefreshF5", new("새로 고침 (F5)", "Refresh (F5)", "更新 (F5)", "刷新 (F5)"));
        t.Add("Quit", new("종료", "Exit", "終了", "退出"));
        t.Add("Charging", new("충전 중", "Charging", "充電中", "充电中"));
        t.Add("CheckingDevices", new("장치를 확인하는 중…", "Checking devices…", "デバイスを確認中…", "正在检查设备…"));
        t.Add("Order", new("순서", "Order", "順序", "顺序"));
        t.Add("Alias", new("표시 이름", "Display name", "表示名", "显示名称"));
        t.Add("Traits", new("속성", "Properties", "属性", "属性"));
        t.Add("Devices", new("장치 표시", "Show devices", "デバイスの表示", "显示设备"));
        t.Add("VisibleTip", new("배터리 잔량을 확인할 수 있을 때 위젯에 표시", "Show in the widget when a battery level is available", "バッテリー残量が取得できたときに表示", "可获取电量时在小组件中显示"));
        t.Add("DefaultName", new("기본 이름", "Default name", "既定の名前", "默认名称"));
        t.Add("RestoreName", new("기본 이름으로 복원", "Restore default name", "既定の名前に戻す", "恢复默认名称"));
        t.Add("MoveUp", new("위로 이동", "Move up", "上へ移動", "上移"));
        t.Add("MoveDown", new("아래로 이동", "Move down", "下へ移動", "下移"));
        t.Add("Topmost", new("항상 위에 표시", "Always on top", "常に手前に表示", "窗口置顶"));
        t.Add("ShowRefresh", new("수동 새로고침 버튼 표시", "Show refresh button", "更新ボタンを表示", "显示手动刷新按钮"));
        t.Add("ShowRefreshTip", new("위젯 상단과 이 설정 화면에 새로고침 버튼을 표시합니다. 상시 모니터링은 계속됩니다.", "Show refresh buttons here and in the widget. Monitoring stays active.", "この画面とウィジェット上部に更新ボタンを表示します。常時監視は継続します。", "在此处和小组件顶部显示刷新按钮。后台监控将继续运行。"));
        t.Add("RefreshNow", new("지금 새로고침", "Refresh now", "今すぐ更新", "立即刷新"));
        t.Add("DetectVr", new("VR 주변기기 감지", "Detect VR accessories", "VR 周辺機器を検出", "检测 VR 外设"));
        t.Add("DetectVrTip", new("끄면 SteamVR과 나래 페이셜 등 VR 장치의 검색을 중단합니다.", "Turn off to stop checking SteamVR, Nare Facial and other VR devices.", "オフにすると SteamVR や Nare Facial などの VR 機器の検出を停止します。", "关闭后停止检测 SteamVR、Nare Facial 等 VR 设备。"));
        t.Add("Unknown", new("배터리 미확인 장치 표시", "Show devices without battery data", "残量不明のデバイスを表示", "显示电量未知的设备"));
        t.Add("UnknownTip", new("배터리 잔량을 읽지 못한 장치와 연결이 끊긴 장치를 이 목록에만 표시합니다.", "Show disconnected devices and devices without battery data in this list only.", "切断中のデバイスや残量不明のデバイスをこの一覧にのみ表示します。", "仅在此列表中显示已断开或无法读取电量的设备。"));
        t.Add("ResetPosition", new("저장 시 위젯을 오른쪽 위로 이동", "Move widget to the top right on save", "保存時にウィジェットを右上へ移動", "保存时将小组件移至右上角"));
        t.Add("ConnectionNote", new("연결과 해제는 즉시 적용됩니다.", "Connections and disconnections take effect immediately.", "接続と切断はすぐに反映されます。", "连接和断开操作立即生效。"));
        t.Add("Checking", new("확인 중…", "Checking…", "確認中…", "检查中…"));
        t.Add("EmptyUnknown", new("배터리 잔량이 확인된 장치가 없습니다.\n아래에서 ‘배터리 미확인 장치 표시’를 켜면 숨겨진 장치를 볼 수 있습니다.", "No battery levels are available.\nTurn on “Show devices without battery data” to see hidden devices.", "バッテリー残量を取得できたデバイスはありません。\n下の「残量不明のデバイスを表示」をオンにすると、非表示のデバイスを確認できます。", "没有可获取电量的设备。\n打开下方的“显示电量未知的设备”即可查看隐藏的设备。"));
        t.Add("EmptyList", new("연결된 장치를 찾으면 이곳에 표시됩니다.", "Connected devices will appear here.", "接続されたデバイスがここに表示されます。", "检测到的已连接设备将显示在此处。"));
        t.Add("ImageSaveFailed", new("‘{0}’ 저장 실패. 원본, 폴더 권한과 이미지 저장 한도(256 MiB)를 확인하세요.", "Could not save “{0}”. Check the source, permissions and the 256 MiB image storage limit.", "「{0}」を保存できません。元のファイル、権限、画像の保存上限（256 MiB）を確認してください。", "无法保存“{0}”。请检查原文件、权限和 256 MiB 的图片存储上限。"));
        t.Add("ShowDevice", new("{0} 위젯에 표시", "Show {0} in the widget", "{0} をウィジェットに表示", "在小组件中显示 {0}"));
        t.Add("AliasFor", new("{0} 표시 이름", "Display name for {0}", "{0} の表示名", "{0} 的显示名称"));
        t.Add("NotDetected", new("이번 검색에서 발견되지 않음", "Not detected this time", "今回の検索では未検出", "本次未检测到"));
        t.Add("SaveFailed", new("설정 저장 실패. 파일 크기(최대 2 MiB)와 폴더 권한을 확인하세요.", "Could not save settings. Check the file size (2 MiB limit) and folder permissions.", "設定を保存できません。ファイルサイズ（上限 2 MiB）とフォルダーの権限を確認してください。", "无法保存设置。请检查文件大小（上限 2 MiB）和文件夹权限。"));
        t.Add("SwitchLight", new("라이트 모드로 전환", "Switch to light mode", "ライトモードに切り替え", "切换到浅色模式"));
        t.Add("SwitchDark", new("다크 모드로 전환", "Switch to dark mode", "ダークモードに切り替え", "切换到深色模式"));
        t.Add("NoBattery", new("선택한 장치의 배터리 잔량을 확인할 수 없습니다.", "No battery data for the selected devices.", "選択したデバイスのバッテリー残量を取得できません。", "无法获取所选设备的电量。"));
        t.Add("ChooseDevices", new("위젯 설정에서 표시할 장치를 선택하세요.", "Choose devices in Widget settings.", "ウィジェット設定で表示するデバイスを選択してください。", "请在小组件设置中选择要显示的设备。"));
        t.Add("AppLanguage", new("앱 언어", "App language", "アプリの言語", "应用语言"));
        t.Add("LanguageHint", new("저장하면 선택한 언어가 위젯과 옵션 창에 적용됩니다.", "Save to use this language in the widget and options.", "保存すると、ウィジェットとオプションに選んだ言語が反映されます。", "保存后，小组件和选项窗口将使用所选语言。"));
        t.Add("ResetTitle", new("모든 옵션 초기화", "Reset all settings", "すべての設定をリセット", "重置所有设置"));
        t.Add("ResetHint", new("장치 표시와 별칭, 위젯 위치와 크기, 언어, 테마 및 이미지 설정을 처음 상태로 되돌립니다.", "Restore defaults for device visibility, names, position, size, language, theme and images.", "デバイスの表示と別名、位置、サイズ、言語、テーマ、画像の設定を初期状態に戻します。", "将设备显示、别名、位置、大小、语言、主题和图片设置恢复为默认值。"));
        t.Add("ResetConfirm", new("모든 옵션을 초기화할까요?", "Reset all settings?", "すべての設定をリセットしますか？", "确定要重置所有设置吗？"));
        t.Add("ResetDetails", new("저장한 설정과 편집 중인 내용이 사라집니다. Windows 자동 시작이 꺼지고 앱 언어는 한국어로 돌아갑니다. 초기화는 즉시 적용되며 되돌릴 수 없습니다.", "Saved settings and pending changes will be lost. Windows startup will be turned off and the language will return to Korean. This takes effect immediately and cannot be undone.", "保存した設定と編集中の変更が失われます。自動起動がオフになり、言語は韓国語に戻ります。すぐに反映され、元に戻せません。", "已保存的设置和未保存的更改都将丢失。自动启动将关闭，语言将恢复为韩语。此操作立即生效，无法撤销。"));
        t.Add("ResetPreserve", new("이미지 파일과 Windows의 장치 페어링은 유지됩니다.", "Image files and Windows device pairings are kept.", "画像ファイルと Windows のペアリング情報は保持されます。", "图片文件和 Windows 设备配对信息将保留。"));
        AddUpdates(t);
        AddPrivacy(t);
        AddAppearance(t);
        AddArtworkLimits(t);
        AddPanels(t);
        AddDevices(t);
        return t;
    }
}
