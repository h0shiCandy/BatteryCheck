namespace BatteryCheck.Desktop;

internal static partial class Loc
{
    private static void AddUpdates(Dictionary<string, Translation> t)
    {
        t.Add("StartWithWindows", new("Windows 시작 앱에 추가", "Start with Windows", "Windows のスタートアップに追加", "添加到 Windows 启动应用"));
        t.Add("StartupHint", new("켜고 저장하면 이 계정으로 Windows에 로그인할 때 위젯이 자동으로 열립니다.", "Turn on and save to open the widget when you sign in to Windows.", "オンにして保存すると、このアカウントで Windows にサインインしたときにウィジェットが開きます。", "开启并保存后，使用此帐户登录 Windows 时将自动打开小组件。"));
        t.Add("StartupUnavailable", new("시작 앱 등록을 확인할 수 없습니다. 실행 경로와 Windows 설정을 확인해 주세요.", "Startup registration is unavailable. Check the app path and Windows settings.", "自動起動の登録を確認できません。実行パスと Windows の設定を確認してください。", "无法检查启动项。请检查应用路径和 Windows 设置。"));
        t.Add("StartupFailed", new("시작 앱을 변경하지 못했습니다. Windows 설정과 권한을 확인해 주세요.", "Could not change startup registration. Check your Windows settings and permissions.", "自動起動を変更できません。Windows の設定と権限を確認してください。", "无法更改启动项。请检查 Windows 设置和权限。"));
        t.Add("Updates", new("앱 업데이트", "App updates", "アプリの更新", "应用更新"));
        t.Add("UpdateInterval", new("자동 확인 주기", "Check every", "自動確認の間隔", "自动检查间隔"));
        t.Add("IntervalMinutes", new("{0}분", "{0} minutes", "{0} 分", "{0} 分钟"));
        t.Add("IntervalOneHour", new("1시간", "1 hour", "1 時間", "1 小时"));
        t.Add("IntervalHours", new("{0}시간", "{0} hours", "{0} 時間", "{0} 小时"));
        t.Add("CustomInterval", new("직접 입력", "Custom", "直接入力", "自定义"));
        t.Add("IntervalRange", new("분 ({0}~{1})", "minutes ({0}–{1})", "分（{0}～{1}）", "分钟（{0}–{1}）"));
        t.Add("InvalidInterval", new("확인 주기는 {0}~{1}분 사이의 정수로 입력해 주세요.", "Enter a whole number from {0} to {1} minutes.", "確認間隔は {0}～{1} 分の整数で入力してください。", "请输入 {0} 到 {1} 之间的整数分钟数。"));
        t.Add("ShowUpdateIndicator", new("새 버전이 있으면 위젯에 다운로드 아이콘 표시", "Show a download icon on the widget when an update is available", "新しいバージョンがあるときにウィジェットにダウンロードアイコンを表示", "有新版本时在小组件上显示下载图标"));
        t.Add("OpenUpdate", new("새 버전 v{0} 업데이트 보기", "View update to v{0}", "新しいバージョン v{0} の更新情報を表示", "查看新版本 v{0} 的更新信息"));
        t.Add("CheckUpdate", new("업데이트 확인", "Check for updates", "更新を確認", "检查更新"));
        t.Add("CheckingUpdates", new("GitHub에서 최신 버전을 확인하는 중…", "Checking GitHub for updates…", "GitHub で最新バージョンを確認中…", "正在从 GitHub 检查最新版本…"));
        t.Add("CheckFailed", new("GitHub에서 버전을 확인하지 못했습니다. 잠시 후 다시 시도해 주세요.", "Could not check GitHub for updates. Try again later.", "GitHub で更新を確認できません。しばらくしてから再試行してください。", "无法从 GitHub 检查更新。请稍后重试。"));
        t.Add("UpToDate", new("최신 버전을 사용하고 있습니다.", "You're up to date.", "最新バージョンです。", "已是最新版本。"));
        t.Add("AheadOfRelease", new("현재 버전이 최신 공개 버전(v{0})보다 높습니다.", "This build is newer than the latest release (v{0}).", "現在のバージョンは最新の公開版（v{0}）より新しいものです。", "当前版本比最新公开版本（v{0}）更新。"));
        t.Add("UpdateAvailable", new("새 버전 v{0}으로 업데이트하는 것을 권장합니다.", "We recommend updating to v{0}.", "v{0} への更新をおすすめします。", "建议更新到新版本 v{0}。"));
        t.Add("InstallUpdate", new("저장 후 업데이트", "Save and update", "保存して更新", "保存并更新"));
        t.Add("InstallHint", new("검증 후 옵션을 저장하고 위젯을 닫습니다. 업데이트를 마치고 ‘마침’을 누르면 위젯이 다시 열립니다.", "After verification, settings are saved and the widget closes. Click Finish after the update to reopen it.", "検証後に設定を保存し、ウィジェットを閉じます。更新後に「完了」を押すと自動で再起動します。", "验证后将保存设置并关闭小组件。更新成功后，点击“完成”即可自动重新打开小组件。"));
        t.Add("Downloading", new("v{0} 설치 파일 다운로드 중 · {1}%", "Downloading v{0} · {1}%", "v{0} をダウンロード中 · {1}%", "正在下载 v{0} · {1}%"));
        t.Add("DownloadFailed", new("다운로드하지 못했습니다. 인터넷 연결과 저장 공간을 확인한 뒤 다시 시도해 주세요.", "Download failed. Check your connection and free space, then retry.", "ダウンロードに失敗しました。接続と空き容量を確認して再試行してください。", "下载失败。请检查网络连接和可用空间，然后重试。"));
        t.Add("VerificationFailed", new("설치 파일을 검증하지 못해 실행을 중단했습니다. 업데이트를 다시 확인해 주세요.", "Installer verification failed. Nothing was launched. Check for updates again.", "検証に失敗したためインストーラーを起動しませんでした。更新を再確認してください。", "安装包验证失败，已停止启动。请重新检查更新。"));
        t.Add("LaunchFailed", new("설치 파일을 열지 못했습니다. 위젯을 닫고 다음 파일을 실행해 주세요.\n\n{0}", "Could not start the installer. Close the widget and open this file.\n\n{0}", "インストーラーを起動できません。ウィジェットを閉じ、次のファイルを開いてください。\n\n{0}", "无法启动安装程序。请关闭小组件并打开以下文件。\n\n{0}"));
    }
}
