namespace BatteryCheck.Desktop;

internal static partial class Loc
{
    private static void AddPrivacy(Dictionary<string, Translation> t)
    {
        t.Add("NarePolling", new("나래 페이셜 배터리 조회", "Check Nare Facial battery", "Nare Facial の電池残量を取得", "查询 Nare Facial 电量"));
        t.Add("NareHint", new(
            "VR 감지 시 Baballonia에 등록된 기기에 암호화되지 않은 HTTP로 연결합니다. 신뢰하는 네트워크에서만 켜세요.",
            "With VR detection on, this contacts the device in Baballonia over unencrypted HTTP. Use only on trusted networks.",
            "VR 検出時に Baballonia の登録機器へ暗号化されていない HTTP で接続します。信頼できるネットワークでのみ有効にしてください。",
            "启用 VR 检测后，将通过未加密的 HTTP 连接 Baballonia 中的设备。请仅在可信网络中开启。"));
        t.Add("NareSaveFailed", new(
            "설정을 저장하지 못해 이번 실행에서는 나래 페이셜 조회를 끕니다. 앱을 다시 시작하면 이전 설정이 적용될 수 있습니다.",
            "Settings could not be saved. Nare Facial checks are off for this session. Your previous setting may return on restart.",
            "設定を保存できないため、今回は Nare Facial の取得を停止します。再起動後は以前の設定に戻る場合があります。",
            "无法保存设置。本次运行已关闭 Nare Facial 查询。重启后可能恢复原来的设置。"));
        t.Add("LocalData", new("로컬 데이터", "Local data", "ローカルデータ", "本地数据"));
        t.Add("DeleteTitle", new("앱 데이터 삭제", "Delete app data", "アプリデータを削除", "删除应用数据"));
        t.Add("DeleteHint", new(
            "설정, 장치 기록, 앱에 복사한 이미지와 업데이트 파일을 삭제하고 종료합니다.",
            "Delete settings, device history, imported images and downloaded updates, then exit.",
            "設定、機器の履歴、コピーした画像、更新ファイルを削除して終了します。",
            "删除设置、设备记录、导入的图片和下载的更新文件，然后退出。"));
        t.Add("DeleteConfirm", new("앱 데이터를 삭제하고 종료할까요?", "Delete app data and exit?", "アプリデータを削除して終了しますか？", "确定要删除应用数据并退出吗？"));
        t.Add("DeleteDetails", new(
            "설정과 장치 기록, 앱의 assets 폴더 안에 있는 지원 이미지 전체, 다운로드한 업데이트 파일을 삭제합니다. 이 작업은 되돌릴 수 없습니다.",
            "This permanently deletes settings, device history, all supported images in the app’s assets folder and downloaded updates.",
            "設定、機器の履歴、アプリの assets フォルダー内の対応画像すべて、ダウンロードした更新を削除します。元に戻せません。",
            "将永久删除设置、设备记录、应用 assets 文件夹下的所有受支持图片和下载的更新文件。此操作无法撤销。"));
        t.Add("DeleteStartup", new("Windows 자동 시작도 꺼집니다.", "Windows startup will also be disabled.",
            "Windows の自動起動もオフになります。", "同时关闭 Windows 自动启动。"));
        t.Add("DeletePreserve", new(
            "폴더 밖의 원본 이미지, Windows 장치 페어링과 설치된 앱은 유지됩니다.",
            "Originals outside that folder, Windows device pairings and the installed app are kept.",
            "フォルダー外の元画像、Windows のペアリング、インストール済みのアプリは残ります。",
            "保留该文件夹外的原图、Windows 设备配对和已安装的应用。"));
        t.Add("DeleteAndExit", new("삭제 후 종료", "Delete and exit", "削除して終了", "删除并退出"));
        t.Add("DeleteIncomplete", new(
            "일부 데이터를 삭제할 수 없어 앱을 종료합니다. %LOCALAPPDATA%\\BatteryCheck 폴더의 남은 파일과 접근 권한을 확인하세요.",
            "Some files could not be deleted. The app will exit. Check the remaining files and permissions in %LOCALAPPDATA%\\BatteryCheck.",
            "一部のファイルを削除できないため終了します。%LOCALAPPDATA%\\BatteryCheck の残りのファイルとアクセス権を確認してください。",
            "部分数据无法删除，应用将退出。请检查 %LOCALAPPDATA%\\BatteryCheck 中的剩余文件和访问权限。"));
    }
}
