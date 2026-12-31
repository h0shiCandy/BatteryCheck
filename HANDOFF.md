# Battery Check 인수인계

**공개 릴리스는 v1.0.0이며 v1.1.0은 로컬 빌드와 검증을 마친 상태다.** 사용자는 코드 서명 논의를 보류했다. 새 채팅에서는 사용자가 요청하는 다음 작업부터 진행한다.

## v1.1.0 변경 사항

- 설치 마법사에 앱 아이콘과 배너, 설치 전 파일별 경로와 바이트 수, 바탕화면과 시작 메뉴 체크박스를 추가했다. 처음에는 시작 메뉴만 선택한다. 설치 폴더에 항상 **Battery Check 제거** 바로가기를 만들며, 시작 메뉴를 선택하면 실행과 제거 바로가기를 함께 만든다. 기존 설치 경로의 자동 시작 등록은 업그레이드 시 이전하고 제거 시 정리한다.
- **기타 옵션**에서 Windows 로그인 시 자동 실행을 저장하거나 해제할 수 있다. 등록 여부는 `StartupRegistration.cs`가 현재 사용자의 Run 키에서 확인한다. 취소하면 변경하지 않으며 모든 옵션을 초기화하면 이 앱의 등록도 해제한다.
- 기타 옵션을 처음 열거나 **업데이트 확인**을 누르면 `ReleaseUpdater.cs`가 GitHub 최신 정식 릴리스를 조회한다. 태그 `vX.Y.Z`, `BatteryCheck-X.Y.Z-win-x64.msi`, `.msi.sha256`의 이름을 유지한다. 더 높은 버전일 때만 **저장 후 업데이트**를 표시한다. 다운로드한 파일의 크기와 SHA-256이 유효하면 옵션을 저장하고 MSI를 연 뒤 위젯을 종료한다. v1.0.0 사용자는 새 설치 파일을 직접 실행해야 한다.
- 로컬 결과물은 `dist/BatteryCheck-1.1.0-win-x64.msi`와 같은 이름의 `.sha256` 파일이다. 빌드 명령은 `pwsh -File .\installer\Build-Installer.ps1 -Version 1.1.0 -RuntimeVersion 10.0.16`이다. 새 빌드의 검사는 [README](README.md)의 `Test-Installer.ps1` 및 `--other-options`를 참고한다.
- 기본 검사, 네 언어의 기타 옵션과 모의 업데이트, 공개 v1.0.0 다운로드 검증, 새 MSI에 포함한 파일 405개의 해시 대조를 통과했다. 설치·업그레이드·제거는 별도 제품 코드와 테스트용 경로, 모의 자동 시작 키로 확인했다. 기존 사용자의 설치 버전은 바꾸지 않았다.

## 시작할 때 확인할 것

- [공개 저장소](https://github.com/h0shiCandy/BatteryCheck) · [v1.0.0 릴리스](https://github.com/h0shiCandy/BatteryCheck/releases/tag/v1.0.0) · [사용법과 지원 범위](README.md)
- 기준 브랜치는 `main`, 태그는 `v1.0.0`, 커밋은 `c2e8a7093e567b2c9b35f4d873aa3c97bedc3340`이다. 문서 작성 후 변경이 있을 수 있으므로 `git status --short --branch`와 `git log -1 --oneline`으로 현재 상태를 먼저 확인한다.
- Windows 데스크톱 전용 C# / .NET 10 / WPF 프로젝트다. 대상은 `net10.0-windows10.0.19041.0`이고 배포판은 Windows 10 버전 2004 이상 및 Windows 11용 x64다.
- 사용자는 한국어로 소통한다. **범용 장치 지원을 우선**하고 특정 모델 전용 구현은 그 모델과 인터페이스가 확인될 때만 적용한다. 배터리 값이나 충전 상태를 추정해서 표시하지 않는다.

## 구현한 기능과 유지할 동작

기본 위치는 주 모니터 오른쪽 위다. 제목을 드래그해 이동하고 위치를 저장한다. 장치별 잔량 막대와 백분율, 확인된 충전 신호를 표시한다. 변경 알림을 우선 처리하고, 알림이 없는 장치는 종류별 주기로 보완 조회한다. 위젯 하단의 확인 시간과 갱신 주기 표시는 제거했다.

| 옵션 메뉴 | 현재 동작 |
| --- | --- |
| 위젯 설정 | 장치 표시 여부, 별칭, 순서, 항상 위, 위치 복원, VR 감지, 미확인 장치 표시, 수동 새로고침을 설정한다. 수동 새로고침은 기본 꺼짐이며 켜면 설정과 위젯 상단 양쪽에 버튼이 나타난다. |
| 블루투스 정보 | 어댑터 지원 여부, 전원, 사양, 페어링 및 연결 상태를 확인한다. 지원되는 BLE 장치에서 앱의 연결 유지 요청을 시작하거나 해제할 수 있다. 시스템 전체 연결과 Classic 장치는 Windows 설정에서 관리한다. |
| 커스터마이징 | 라이트·다크 모드, 해·달 버튼, 강조색 팔레트와 HEX, 위젯의 속성 아이콘을 설정한다. 테마, 위젯 배경, 위젯 장식, 옵션 배경의 네 페이지가 있다. 투명 PNG, 여러 장식의 순서, 크기·위치·불투명도, 좌우·상하 반전, 0~360° 회전을 지원한다. 미리 보기의 예시 장치를 한 대씩 추가·제거할 수 있고 실제 장치 설정에는 저장하지 않는다. |
| 화면 옵션 | 자유 이동이 기본이다. 여러 모니터에서 한 화면에 고정할 수 있으며 단일 화면에서는 고정을 끄고 잠근다. 크기는 80~200% 범위에서 5%씩 조절한다. |
| 기타 옵션 | 한국어, 중국어 간체, 일본어, 영어를 지원한다. Windows 시작 앱 등록과 업데이트 확인 및 설치를 제공한다. 모든 옵션 초기화 버튼은 테마와 무관하게 빨간색이며 확인 후 적용한다. |

- 배터리 **미확인** 장치는 위젯에서 자동으로 숨긴다. 설정 목록에서도 기본적으로 숨기며 ‘배터리 미확인 장치 표시’를 켜면 확인할 수 있다. 실제 **0%는 표시**한다. 재연결해도 별칭과 표시 설정을 유지한다.
- 속성 아이콘은 배경 없이 해당 속성을 모두 표시한다. Bluetooth, `2.4`, 게임패드, 유선, USB, Wi-Fi, VR을 구분한다. 위젯에서는 이름 오른쪽에 작게 붙이며 표시를 끌 수 있다.
- 사용자가 확정한 프로그램 아이콘은 오른쪽으로 기울인 큰 배터리, 약 80%의 어두운 하늘색 내부, 민트색 Bluetooth 심볼이다. 실행 파일 아이콘으로 사용하고 앱 내부 UI에는 추가하지 않는다. 원본은 `artwork`, 적용 파일은 `BatteryCheck.Desktop/Assets/BatteryCheck.ico`에 있다.

## 장치 지원과 실기 확인 결과

| 대상 | 확인한 범위와 제한 |
| --- | --- |
| Bluetooth / BLE | Windows가 제공하는 값과 표준 BLE 배터리 서비스를 사용한다. 같은 장치의 여러 출처가 중복 표시되지 않도록 장치 그룹과 식별 정보를 대조한다. |
| EasySMX X05 Bluetooth 모드 | Windows에서 `Xbox Wireless Controller`로 표시되는 경우를 실기 테스트했다. 기존 Bluetooth 조회에서 누락된 잔량을 `Windows.Gaming.Input`으로 보완해 기존 한 행에 표시한다. 충전 신호는 잔량과 별도로 확인해야 한다. |
| EasySMX X05 2.4GHz 모드 | 해당 환경에서 USB/XInput 게임패드를 감지했으나 신뢰할 수 있는 잔량을 얻지 못했다. ‘배터리 미확인 장치 표시’를 켜면 **USB 감지 · 잔량 미제공** 상태를 확인할 수 있다. USB 정보만으로 케이블과 수신기를 확정하지 않는다. 유선으로 인식된 장치의 고정 100%나 XInput의 단계값을 실제 백분율로 쓰지 않는다. |
| 표준 HID | Windows 및 Bluetooth 조회와 Windows.Gaming.Input을 보완한다. 잔량을 이미 읽었다면 그 값을 보존하고 충전 여부만 추가로 확인할 수 있다. USB 연결만으로 충전 중으로 표시하지 않는다. |
| USB 무선 수신기 | Logitech A20 X와 VXE R1은 확인된 수신기에서 모델별로 조회한다. 임의의 2.4GHz 수신기가 모두 잔량을 지원하는 것은 아니다. |
| SteamVR / OpenVR | 실행 중인 SteamVR의 헤드셋, 트래커, 컨트롤러를 조회한다. SteamVR을 자동 실행하지 않는다. VR 감지를 끄면 OpenVR, Watchman, 나래 페이셜 조회를 중단하고 해당 장치를 숨긴다. |
| 나래 페이셜 / 네트워크 | Baballonia의 얼굴과 양쪽 눈 카메라가 같은 로컬 장치를 가리킬 때 주소를 자동으로 사용한다. 앱에 수동 주소 입력란을 두지 않는다. 같은 네트워크에서 장치가 제공하는 잔량을 읽는다. 기타 장치는 Windows가 보고하는 Wi-Fi Direct, UPnP, WSD 연결 범위에서 감지한다. |

**기기 관련 미해결 사항**은 X05의 2.4GHz 실제 잔량과 모드별 충전 신호다. 추가 조사 시 연결 모드와 펌웨어, Windows가 제공하는 유효 보고값을 먼저 확인한다. Bluetooth에서의 성공을 다른 모드까지 확대해 해석하지 않는다.

## 코드 위치와 테스트

| 경로 | 역할 |
| --- | --- |
| `BatteryCheck.slnx` | 개발용 솔루션 |
| `BatteryCheck.Core/` | 장치 조회와 모니터링. `BatteryMonitor.cs`, `GamingInput.cs`, `HidBattery*.cs`, `OpenVr*.cs`, `NareTracker.cs`, `ReceiverQueries.cs` 등 |
| `BatteryCheck.Desktop/` | WPF 위젯과 옵션. `MainWindow`, `SettingsWindow`, `WidgetSettings.cs`, `WidgetPlacement.cs`, `TraitBadge.cs`, `Loc*.cs` 등 |
| `BatteryCheck.Probe/` | 배터리 조회 진단과 장치 처리 자체 검사 |
| `BatteryCheck.UiChecks/` | 설정·테마·화면·이미지 검사, 실기 위젯 검사, README 예시 생성 |
| `installer/` | WiX MSI 정의와 PowerShell 빌드 스크립트. 런타임 버전 지정은 루트의 `Directory.Build.targets`와 함께 처리한다. |

프로젝트 루트에서 실행하는 기본 검사 세 가지는 v1.0.0 배포 전에 모두 통과했다.

```powershell
dotnet build BatteryCheck.slnx -c Release
dotnet run --project BatteryCheck.Probe -c Release -- --self-test
dotnet run --project BatteryCheck.UiChecks -c Release
```

실물 장치가 필요한 검사는 환경에 맞춰 선택한다. 아래 게임패드 두 검사는 서로 다른 연결 모드를 가정한다.

```powershell
dotnet run --project BatteryCheck.UiChecks -c Release -- --live
dotnet run --project BatteryCheck.UiChecks -c Release -- --live --gamepad
dotnet run --project BatteryCheck.UiChecks -c Release -- --live --usb-gamepad
dotnet run --project BatteryCheck.Probe -c Release -- --hid-battery
dotnet run --project BatteryCheck.Probe -c Release -- --openvr
```

실기 검사 결과물은 `obj/ui-checks/`에 있다. `widget-gamepad.png`와 `usb-gamepad-settings.png`는 이전 실기 확인 자료다. 공개 문서에는 예시 데이터로 만든 `docs/widget.png`를 사용했다. 실제 장치 정보, 설정, 로그, 실기 캡처는 공개 저장소에 올리지 않는다.

## v1.0.0 배포 기록

- [MSI 다운로드](https://github.com/h0shiCandy/BatteryCheck/releases/download/v1.0.0/BatteryCheck-1.0.0-win-x64.msi) · [SHA-256 파일](https://github.com/h0shiCandy/BatteryCheck/releases/download/v1.0.0/BatteryCheck-1.0.0-win-x64.msi.sha256)
- 로컬 배포본은 `dist/BatteryCheck-1.0.0-win-x64.msi`와 같은 이름의 `.sha256` 파일이다. 크기는 68,408,988바이트이며 SHA-256은 `24f84f403cbecb2ca0658ff5ab0acc87a6493ba11b9f9a225d784c642a29e20a`다.
- .NET 10 데스크톱 런타임 10.0.16을 포함한 사용자별 설치 방식이다. 기본 설치 위치는 `%LOCALAPPDATA%\Programs\BatteryCheck`이고 시작 메뉴 바로가기를 만든다. 설정은 `%LOCALAPPDATA%\BatteryCheck\settings.json`, 이미지는 같은 폴더의 `assets`에 보관하며 제거 후에도 유지한다.
- 사용자 지정 경로에서 제거 시 파일이 남던 문제를 수정했다. 기본·사용자 지정 경로 모두 설치 및 제거, 405개 파일의 해시, 시작 메뉴와 설치 등록, 기존 설정 보존을 검증했다. 공개된 파일도 로그인 없이 다시 받아 원본과 대조했다.
- MSI는 Windows x64에서 PowerShell 7과 .NET 10 SDK로 만든다. v1.0.0 재현 명령은 아래와 같다. 새 배포에는 버전을 올리고 포함할 런타임 패치를 확인한다. 최종 배포 파일은 `dist/`에서 가져온다.

```powershell
pwsh -File .\installer\Build-Installer.ps1 -Version 1.0.0 -RuntimeVersion 10.0.16
```

## 사용자가 보류한 작업

**v1.0.0은 코드 서명 없이 배포했다. 사용자가 재개를 요청할 때까지 아래 작업은 진행하지 않는다.** SHA-256은 다운로드한 파일을 대조하기 위한 값이다. Windows에서 게시자를 확인하는 서명은 아직 없으며 SmartScreen 경고가 나타날 수 있다.

1. **라이선스 결정** — GitHub 저장소는 공개 상태이고 프로젝트의 소스 라이선스는 미지정이다. 라이선스 종류는 사용자가 결정한다.
2. **GitHub Actions** — 자동 빌드, 테스트, MSI 생성 및 릴리스 게시 흐름은 아직 구축하지 않았다.
3. **SignPath Foundation** — 무료 코드 서명의 우선 검토 후보이며 신청 전이다. 재개 시 [심사 조건](https://signpath.org/terms)과 [신청 페이지](https://signpath.org/apply)를 확인한다. 오픈소스 라이선스, 검증 가능한 빌드, 프로젝트 이력 등을 심사하므로 승인은 미정이다.
4. **승인 후 배포** — 자체 제작한 EXE·DLL과 MSI에 서명을 적용하고 서명 검증 후 최종 파일의 체크섬을 다시 생성한다. 릴리스별 승인 절차를 반영한다.
5. **Microsoft Store** — MSIX 패키지로 별도 배포하는 방안을 대안으로 논의했다. 추진 여부는 정하지 않았다.
