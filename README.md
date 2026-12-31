`본 프로그램은 100% AI로 제작되었습니다.`

`개발자 본인이 데스크탑에서 무선 장비를 여럿 사용하는데, 각 장비들의 배터리 잔량을 쉽게 확인할 수 없어서 해당 프로그램을 제작하게 되었습니다.`

`한눈에 여러 장비의 배터리 잔량을 쉽게 확인할 수 있게끔 하는 것이 목표인 프로그램입니다.`

`만들다보니 호기심이 생겨 여러 기능들을 추가로 넣어보았고, 깃허브에도 퍼블릭으로 업로드해보았습니다. 아무래도 저 자신을 개발자라고 하기에는 많이 부끄럽지만, 한번 쯤 업로드 해보고 싶었어요.` 

`이상으로 제 프로젝트의 README를 읽어주셔서 감사합니다. 이 아래부터는 전부 AI가 전부 적은 것입니다. 요즘 AI 정말로 대단하네요..`


# Battery Check

Bluetooth 장치, 무선 수신기, 게임패드와 VR 주변기기의 배터리 잔량을 한곳에서 확인하는 Windows 데스크톱 위젯입니다. 장치별 표시 여부와 이름을 정하고 배경, 색상, 위치를 바꿀 수 있습니다. 한국어, 영어, 일본어, 중국어 간체를 지원합니다.

[**Windows x64 설치 파일 다운로드**](https://github.com/h0shiCandy/BatteryCheck/releases/latest) · [모든 릴리스](https://github.com/h0shiCandy/BatteryCheck/releases)

<img src="docs/widget.png" alt="가상 마우스, 충전 중인 헤드셋, 게임패드와 트래커를 표시한 Battery Check 예시" width="342">

## 설치

1. Windows 10 버전 2004 이상 또는 Windows 11에서 릴리스의 `BatteryCheck-버전-win-x64.msi` 파일을 다운로드합니다. x64용 .NET 10 데스크톱 런타임이 포함되어 있습니다.
2. 이미 실행 중인 위젯은 종료하고 MSI를 엽니다. 설치는 현재 Windows 사용자에게만 적용됩니다.
3. 설치 위치를 정한 뒤 **바로가기 설정**에서 바탕화면과 시작 메뉴를 각각 선택합니다. 처음에는 시작 메뉴만 선택됩니다.
4. 설치 중 진행률 막대 아래에서 **자세히 보기**를 누르면 작업 단계와 파일명, 바로가기 이름이 한 줄씩 쌓입니다. 위로 스크롤해 앞선 작업을 확인할 수 있습니다. **간단히 보기**로 접었다가 다시 펼치면 접어 둔 동안의 내역도 표시됩니다.
5. 처음 설치했다면 선택한 바로가기 또는 설치 폴더의 `BatteryCheck.exe`를 실행합니다. 기본 경로는 `%LOCALAPPDATA%\Programs\BatteryCheck`입니다. 업그레이드 시 기존 설치 위치와 바로가기 선택을 불러오며, 저장된 위젯 설정을 유지합니다. v1.1.2 이상으로 업데이트하면 완료 화면에서 **마침**을 누를 때 새 버전이 자동으로 실행됩니다.

설치 파일은 코드 서명되지 않았습니다. 릴리스의 `.sha256` 파일에서 확인할 수 있는 값과 PowerShell의 `Get-FileHash .\BatteryCheck-버전-win-x64.msi -Algorithm SHA256` 결과를 비교할 수 있습니다.

### 제거

위젯을 종료하고 설치 폴더에서 **Battery Check 제거**를 실행합니다. 설치 시 시작 메뉴를 선택했다면 시작 메뉴에도 제거 바로가기가 있습니다. Windows **설정 → 앱**에서도 제거할 수 있습니다. 설치 파일과 앱이 만든 바로가기, 이 설치 경로의 자동 시작 등록이 제거됩니다. 사용자 설정과 복사한 이미지, 업데이트용으로 내려받은 MSI는 `%LOCALAPPDATA%\BatteryCheck`에 남습니다.

## 사용 방법

1. 설치한 **Battery Check**를 실행합니다. 직접 빌드한 경우에는 `publish\BatteryCheck.exe`를 실행합니다.
2. 처음에는 기본 모니터 오른쪽 위에 표시됩니다. 위쪽 제목을 드래그하면 이동한 위치가 저장됩니다.
3. 오른쪽 위 톱니바퀴를 누르면 **옵션**이 열립니다. 첫 메뉴인 **위젯 설정**에서 기기별 표시 여부와 별칭을 지정하고 화살표로 순서를 바꿉니다. 별칭을 비우면 기기 이름이 복원됩니다. 저장 버튼을 눌러 적용합니다.
4. 실행하면 상시 모니터링이 시작됩니다. 옵션 창이 열려 있어도 장치의 연결 상태와 잔량이 갱신됩니다. 위젯 하단에 확인 시간이나 주기를 표시하지 않습니다.
5. 설정에서 항상 위에 표시를 끄거나 위치를 오른쪽 위로 되돌릴 수 있습니다. 닫기 버튼을 누르면 종료합니다.

## 옵션

- **위젯 설정**에서는 장치 이름과 표시 이름 사이에 해당하는 속성을 모두 표시합니다. Bluetooth, 2.4GHz 무선, 게임패드, 유선, USB, Wi-Fi 및 네트워크, VR을 구분합니다. 표시 위에 마우스를 올리면 설명을 볼 수 있습니다. USB 무선 수신기를 사용하는 장치에는 USB와 무선 표시가 함께 붙습니다.
- **수동 새로고침 버튼 표시**는 기본적으로 꺼져 있습니다. 켜면 설정에 **지금 새로고침**이 나타나고 저장하면 위젯 상단에도 원형 화살표가 표시됩니다. 이때 위젯을 선택하고 F5를 눌러도 됩니다. 수동 새로고침은 모든 장치의 상태를 다시 확인합니다. 버튼을 숨겨도 상시 모니터링은 계속됩니다.
- **배터리 미확인 장치 표시**는 기본적으로 꺼져 있습니다. 켜면 위젯 설정의 목록에서 이번에 잔량을 읽지 못했거나 연결이 끊긴 장치도 확인하고 편집할 수 있습니다. 저장하면 다음에도 같은 설정으로 열립니다. VR 주변기기 감지가 꺼져 있으면 VR 장치는 계속 숨깁니다.
- **VR 주변기기 감지**를 끄고 저장하면 SteamVR, Watchman 수신기와 나래 페이셜 조회를 중단합니다. VR로 식별된 장치는 목록에서 숨기며, 다시 켜면 이전 별칭과 표시 설정을 복원합니다. 이미 앱에서 연결한 Bluetooth 장치는 연결을 해제할 수 있도록 블루투스 정보에 남습니다.
- **블루투스 정보**는 이 메뉴가 열려 있는 동안 4초마다 기본 어댑터와 페어링된 장치의 상태를 확인합니다. Windows가 알려 주는 전원 상태, Classic과 LE 지원 여부, 지원 역할과 [버전 정보](https://support.microsoft.com/en-us/windows/hardware/bluetooth/what-bluetooth-version-is-on-a-windows-device)를 표시합니다. 어댑터가 빠져 있어도 Windows에 저장된 페어링 기록이 보일 수 있습니다.
- **앱 연결**은 지원되는 Bluetooth LE 기기에 [GATT 연결 유지](https://learn.microsoft.com/ko-kr/windows/apps/develop/devices-sensors/gatt-client)를 요청합니다. 연결 요청과 해제는 즉시 적용되며 옵션을 닫아도 연결 요청은 유지됩니다. 앱 연결을 해제하거나 프로그램을 종료하면 이 앱의 요청을 해제합니다. Windows나 다른 앱의 연결은 유지될 수 있습니다. Classic 장치와 시스템 전체 연결은 **Windows 설정** 버튼으로 관리합니다.
- **커스터마이징**에서 라이트 또는 다크 모드를 고르고 위젯의 해·달 버튼을 표시하거나 숨깁니다. 강조색은 12가지 기본색이나 **색상 직접 선택**의 색상판과 6자리 HEX 코드로 정합니다. 미리 보기를 확인한 뒤 저장하세요. 취소하면 원래 테마가 복원됩니다. 위젯의 해·달 버튼으로 바꾼 모드는 바로 저장됩니다.
- **위젯에 장치 속성 아이콘 표시**는 기본적으로 켜져 있습니다. 위젯의 장치 이름 오른쪽에 연결 방식과 장치 종류를 작은 아이콘으로 표시합니다. 끄면 위젯 설정의 속성 열은 그대로 유지되고 위젯에서만 아이콘이 사라집니다.

장치 위에 마우스를 올리면 원래 이름, 연결 방식, 상태를 확인할 수 있습니다. 번개 표시는 장치의 충전 신호입니다. 잔량이 25% 이하면 주황색, 10% 이하면 빨간색으로 바뀝니다.

바탕화면 위젯은 설정 목록의 필터와 관계없이 배터리 잔량을 읽을 수 없는 장치를 자동으로 숨깁니다. 실제 0%는 표시합니다. 잔량을 다시 읽으면 표시를 켜 둔 장치만 기존 별칭과 순서로 다시 나타납니다.

## 상시 모니터링

장치에서 보낸 변경 알림을 우선 반영하고 알림을 제공하지 않는 값은 장치별로 조회합니다. 새 값이 있을 때 위젯의 해당 행만 갱신합니다. 수동 새로고침과 절전 복귀 시에는 기존 값을 유지하면서 모니터링을 다시 시작합니다. 실제 잔량 변화가 표시되기까지 걸리는 시간은 장치 자체의 측정 주기와 응답 속도에 따라 달라집니다.

| 장치 | 갱신 방법 |
| --- | --- |
| USB 수신기 | [Windows 장치 변경 알림](https://learn.microsoft.com/en-us/windows/win32/devio/dbt-devnodes-changed)에 따라 연결된 수신기를 확인합니다. 기존 수신기는 그대로 사용하고 누락된 연결은 90초마다 다시 확인합니다. |
| A20 X 및 VXE R1 | 사용 중에는 각 수신기에서 12초마다 잔량을 읽습니다. A20 X는 무선 연결 변화 알림에도 반응합니다. VXE는 절전 중에 배터리 요청을 건너뜁니다. 미연결 또는 오류가 계속되면 최대 60초까지 간격을 늘립니다. |
| Bluetooth | Windows 연결 변경과 지원되는 BLE 배터리 알림을 받습니다. 알림이 없는 장치는 기본 30초 간격으로 보완 조회합니다. |
| 표준 HID 배터리 | 장치를 연결할 때 Windows 장치 그룹과 배터리 항목을 확인합니다. 지원 장치는 20초 간격으로 잔량과 충전 여부 중 확인되지 않은 항목만 조회합니다. |
| SteamVR | 서버 실행 여부를 확인하고 실행 중에는 [OpenVR 이벤트](https://github.com/ValveSoftware/openvr/blob/v2.12.14/headers/openvr.h)를 0.5초마다 확인합니다. 드라이버가 이벤트를 보내지 않는 경우에 대비해 10초마다 속성을 다시 읽습니다. |
| 나래 페이셜 | Baballonia에 등록된 장치의 잔량을 10초 간격으로 확인하고 응답이 없으면 최대 60초까지 간격을 늘립니다. |
| 기타 네트워크 및 게임패드 | 네트워크 장치에는 Windows 장치 감시를 사용합니다. 게임패드는 4초마다 Windows.Gaming.Input 배터리 보고값과 XInput 상태를 확인합니다. |

## 화면 옵션

- 기본값은 자유 이동과 크기 100%입니다. **한 화면에 위젯 고정**을 켜고 배치도 또는 목록에서 디스플레이를 선택하면 위젯이 그 화면의 작업 영역 안에서만 이동합니다. 화면을 바꾸면 새 화면 오른쪽 위로 이동합니다.
- 사용 가능한 화면이 하나뿐이면 고정이 꺼지고 스위치가 잠깁니다. 사용하던 화면이 연결 해제되면 고정을 풀고 남은 화면에 위젯을 표시합니다. 다시 연결한 뒤에는 원할 때 고정을 켜세요.
- **위젯 크기**는 80~200% 범위에서 5%씩 조절합니다. 글자, 버튼, 아이콘과 잔량 막대가 함께 바뀝니다. 위젯이 화면에 들어가지 않으면 너비를 맞추고 긴 장치 목록에는 스크롤을 표시합니다. **기본 크기**는 100%입니다.

## 이미지 꾸미기

**커스터마이징** 상단의 페이지 이름 또는 화살표를 눌러 이동합니다. 화면 옵션과 이미지 변경은 실제 위젯에 미리 반영되며 **취소**하면 원래대로 돌아갑니다.

1. **테마**에서 화면 모드와 강조색, 버튼과 장치 아이콘을 선택합니다.
2. **위젯 배경**에서 위젯 전체에 깔릴 이미지를 선택합니다.
3. **위젯 장식**에서 투명 PNG 등을 배경 위에 겹칠 수 있습니다. **장식 추가**를 누르거나 파일을 여러 개 끌어 놓으세요. 화살표로 장식을 선택하고 겹친 순서를 바꾸거나 선택한 장식만 제거할 수 있습니다. 위젯의 정보와 버튼은 장식 위에 표시됩니다.
4. **옵션 배경**에서 옵션 창에 별도의 이미지를 적용합니다.

**위젯 미리 보기**의 **＋ 장치 추가**를 누르면 예시 장치가 한 대씩 늘어나고 **−**를 누르면 한 대씩 줄어듭니다. 실제 위젯이 표시할 수 있는 최대 높이까지 배경과 장식의 배치를 확인할 수 있습니다. 페이지를 옮겨도 개수가 유지되며 옵션 창을 다시 열면 3대로 돌아갑니다. 예시 장치는 실제 장치 목록이나 설정에 저장되지 않습니다.

각 배경과 장식마다 **좌우 반전**과 **상하 반전**을 따로 켜거나 두 방향을 함께 적용할 수 있습니다. **회전 각도** 슬라이더로 0~360°를 설정합니다. 슬라이더를 선택하고 방향키를 누르면 1°씩 조절됩니다. 반전 후 이미지 중심을 기준으로 시계 방향으로 회전하며, 위치와 크기는 유지됩니다. 모서리에 빈 공간이 보이면 이미지 크기를 키워 보세요. 원본 파일은 변경되지 않습니다.

이미지는 **채우기**, **맞추기**, **늘이기** 중 하나를 선택한 뒤 불투명도, 크기(10~300%), 가로·세로 위치를 조절하세요. 미리 보기에서 드래그하여 위치를 바꿀 수도 있습니다. 이미지가 영역에 딱 맞는 방향은 크기를 조절해야 이동할 수 있습니다. **기본값 복원**은 선택한 이미지를 유지하면서 배치와 불투명도를 초기화합니다.

로컬 드라이브의 PNG, JPG, BMP, GIF, TIFF를 지원합니다. 여러 프레임은 첫 장만 사용하며, 파일당 최대 48 MiB, 가로·세로 각각 16,384픽셀, 총 5천만 화소까지 읽습니다. 저장하면 `%LOCALAPPDATA%\BatteryCheck\assets`에 복사하므로 원본을 옮겨도 유지됩니다. 이미지 제거는 설정에서만 해제하며 기존 파일을 삭제하지 않습니다.

## 기타 옵션

- **앱 언어**에서 현재 언어를 누르면 목록이 펼쳐집니다. 한국어, 중국어 간체(简体中文), 일본어(日本語), 영어(English) 중 하나를 선택하고 **저장**을 누르세요. 재시작 없이 적용되며 장치에 지정한 별칭은 유지됩니다.
- **Windows 시작 앱에 추가**는 기본적으로 꺼져 있습니다. 켜고 **저장**하면 현재 계정으로 Windows에 로그인할 때 위젯이 자동으로 실행됩니다. 끄고 저장하면 등록이 해제됩니다. **취소**하면 등록 상태가 바뀌지 않습니다. Windows에서 실행을 차단했다면 **설정 → 앱 → 시작 프로그램**도 확인하세요.
- **앱 업데이트**에는 실행 중인 버전이 표시됩니다. 옵션 창에서 **기타 옵션**을 처음 열면 [GitHub의 최신 정식 릴리스](https://github.com/h0shiCandy/BatteryCheck/releases/latest)를 확인합니다. **업데이트 확인**으로 다시 조회할 수 있습니다.
- **새 버전이 있으면 위젯에 다운로드 아이콘 표시**는 기본으로 켜져 있습니다. 앱을 시작할 때와 이후 6시간마다 최신 정식 버전을 확인합니다. 새 버전이 있으면 위젯 오른쪽 위의 다운로드 아이콘이 천천히 반짝입니다. Windows에서 애니메이션 효과를 끈 경우에는 아이콘만 표시됩니다. 아이콘을 누르면 **기타 옵션 → 앱 업데이트**가 열립니다. 체크를 해제하고 저장하면 아이콘이 사라지고 백그라운드 조회도 멈춥니다. 기타 옵션에서는 계속 확인할 수 있습니다.
- 새 버전이 있을 때 **저장 후 업데이트**를 누르면 Windows x64 MSI와 체크섬을 내려받습니다. 다운로드 중에는 취소할 수 있습니다. 크기와 SHA-256 검증에 성공하면 편집 중인 옵션을 저장하고 설치 마법사를 엽니다. 설치 파일이 열리면 위젯이 종료됩니다. v1.1.2 이상으로 업데이트한 뒤 **마침**을 누르면 위젯이 다시 열립니다. 설치를 취소했거나 설치에 실패했다면 기존 위젯을 직접 실행하세요. v1.0.0에서는 처음 한 번은 새 MSI를 직접 실행해야 합니다.
- **모든 옵션 초기화**는 테마와 관계없이 빨간색으로 표시됩니다. 확인창에서 **초기화**를 누르면 저장하지 않은 변경 내용과 이전 설정을 지우고 즉시 기본 설정으로 돌아갑니다. Windows 자동 시작이 꺼지고 장치의 표시 여부, 별칭과 순서, 화면과 위치, 크기, 테마와 이미지 설정, 감지 옵션이 초기화됩니다. 언어는 한국어로 돌아갑니다. 원본과 앱에 복사한 이미지 파일, Windows 페어링은 유지됩니다.

## 지원 장치와 제한

- **Logitech A20 X 및 VXE R1**은 확인된 USB 무선 수신기에서 직접 읽습니다. 전용 요청은 모델과 인터페이스, HID 용도와 보고서 길이가 일치할 때만 사용합니다. [A20 X](https://github.com/Sapd/HeadsetControl/pull/641)와 [VXE 규격](https://github.com/NasirA1991/atk-control/blob/main/docs/PROTOCOL.md)을 참고했습니다.
- **나래 페이셜**은 Baballonia에 등록된 얼굴과 양쪽 눈 카메라가 같은 로컬 장치를 가리킬 때만 해당 주소를 자동으로 사용합니다. 주소 변경은 Baballonia에서 합니다. 이전에 위젯에 입력한 주소는 무시합니다. 나래 페이셜 웹 화면의 실제 잔량 값인 `window.__SOC`를 HTTP로 읽습니다. 웹 화면의 자바스크립트를 실행하거나 카메라 영상에 접근하지 않습니다. 기기가 켜져 있고 같은 네트워크에서 접근 가능해야 합니다.
- **SteamVR**은 이미 실행 중일 때 [OpenVR의 백그라운드 모드](https://github.com/ValveSoftware/openvr/wiki/API-Documentation)로 헤드셋, 컨트롤러, 트래커를 조회합니다. SteamVR을 자동 실행하지 않습니다. 이 PC의 SteamVR에 포함된 OpenVR 라이브러리와 IVRSystem_023 인터페이스를 사용합니다. VIVE 트래커는 SteamVR에서 지정한 신체 부위가 있으면 이름에 반영합니다. Watchman USB 수신기 수와 실제 VR 장치 수는 별개입니다. VR 드라이버가 제공하지 않는 잔량은 추정하지 않습니다.
- **다른 네트워크 장치**는 [Windows가 보고하는 Wi-Fi Direct, UPnP, WSD 연결](https://learn.microsoft.com/ko-kr/windows/apps/develop/devices-sensors/enumerate-devices-over-a-network)을 대상으로 합니다. Windows에서 연결 상태 또는 배터리 정보를 확인할 수 없는 장치는 검색되지 않을 수 있습니다. 모든 Wi-Fi 장비의 배터리를 일괄 조회할 수는 없습니다.
- **Bluetooth**는 현재 연결된 Classic / LE 장치의 Windows 보고값을 사용합니다. LE 기기는 필요할 때 [표준 배터리 서비스](https://learn.microsoft.com/ko-kr/windows/apps/develop/devices-sensors/gatt-client)를 읽습니다.
- **Bluetooth 게임패드**에서 잔량을 확인할 수 없으면 [Windows.Gaming.Input 배터리 보고서](https://learn.microsoft.com/en-us/uwp/api/windows.gaming.input.gamepad.trygetbatteryreport)의 남은 용량과 완충 용량으로 백분율을 계산합니다. 게임패드의 제조사·제품 ID와 Windows 장치 그룹을 대조해 기존 Bluetooth 항목에 표시하므로 별칭과 표시 설정이 유지됩니다. 같은 모델이 여러 대여서 구분할 수 없거나 유선으로 인식된 경우에는 이 값을 사용하지 않습니다.
- **XInput**의 [배터리 단계](https://learn.microsoft.com/en-us/windows/win32/api/xinput/ns-xinput-xinput_battery_information)는 상태 정보로만 사용합니다. 일부 무선 수신기는 Windows에 유선 게임패드로 등록됩니다. USB 장치와 XInput 슬롯을 하나로 연결할 수 있고 잔량 보고가 없으면 **위젯 설정 → 배터리 미확인 장치 표시**에서 **USB 감지 · 잔량 미제공**으로 표시합니다. USB 정보만으로는 케이블과 2.4GHz 수신기를 구분할 수 없습니다. 이 경우 Windows가 반환하는 고정된 100%는 사용하지 않습니다.
- **표준 HID**는 Windows 장치 속성, Bluetooth 배터리 서비스, Windows.Gaming.Input 등 기존 조회 결과를 보완합니다. 기존 잔량이 0%여도 보존하고 충전 여부만 추가할 수 있습니다. 충전 중이라는 신호가 있을 때만 번개 아이콘이 나타납니다. 같은 Windows 장치 그룹에 연결된 기존 항목을 구분할 수 없으면 합치지 않습니다. 별도 HID 장치는 잔량이 있을 때 표시합니다.
- [USB HID 사용 표준](https://www.usb.org/sites/default/files/hut1_5.pdf)의 배터리 강도와 [배터리 시스템](https://www.usb.org/sites/default/files/pdcv11.pdf)의 상대 잔량, 남은 용량과 완충 용량, 충전·방전 신호를 지원합니다. 장치에서 정의한 기능 보고서와 전원 정보만 담긴 입력 보고서를 사용합니다. 키 입력이나 스틱 좌표가 섞인 입력 보고서는 요청하지 않습니다. 펌웨어와 연결 모드에 따라 충전 여부를 확인할 수 없으며 USB 연결 자체로 충전을 추정하지 않습니다.

## 설정과 개인정보

표시 여부는 위젯에서 보이는 항목을 제어합니다. 숨긴 장치의 상태도 모니터링하여 설정 창에 반영합니다. 지난번에 검색된 장치의 설정은 재연결을 위해 유지합니다. 장치별 설정과 위치는 `%LOCALAPPDATA%\BatteryCheck\settings.json`에 저장합니다. VR 일련번호와 Bluetooth 식별자는 해시값을 사용합니다. 일련번호가 없는 장치는 연결 순서나 USB 포트가 바뀌면 별도 항목으로 인식될 수 있습니다.

Windows 장치 검색과 나래 페이셜 로컬 상태 조회를 사용합니다. 연결된 BLE 장치가 지원하면 표준 배터리 알림을 구독하고 종료 시 구독을 정리합니다. 페어링은 변경하지 않습니다. 자동 시작을 켜면 [현재 사용자의 Run 키](https://learn.microsoft.com/en-us/windows/win32/setupapi/run-and-runonce-registry-keys)에 실행 파일 경로를 등록합니다.

업데이트 확인 시 [GitHub 릴리스 API](https://docs.github.com/en/rest/releases/releases#get-the-latest-release)에 앱 이름과 버전을 포함한 요청을 보냅니다. 설치를 선택하면 GitHub에서 릴리스 파일을 받아 `%LOCALAPPDATA%\BatteryCheck\Updates`에 검증한 MSI를 저장합니다. 장치 정보, 별칭, 사용자 설정은 GitHub로 전송하지 않습니다.

## 개발 및 검증

Windows에서 .NET 10 SDK를 사용합니다. 처음 빌드할 때 Microsoft Windows SDK 참조 패키지를 NuGet에서 복원합니다. 아래 `dotnet publish` 명령으로 만든 개발용 폴더는 .NET 10 Desktop Runtime이 필요합니다. 실행 파일과 DLL, JSON 파일을 함께 유지하세요.

### MSI 빌드

Windows x64에서 PowerShell 7과 .NET 10 SDK를 설치한 뒤 프로젝트 루트에서 실행합니다. 설치 내역을 표시하는 DLL을 빌드하려면 Visual Studio 또는 Build Tools의 **C++를 사용한 데스크톱 개발** 구성 요소(MSVC x64, Windows SDK)도 필요합니다. WiX 도구는 NuGet을 통해 복원됩니다.

```powershell
pwsh -File .\installer\Build-Installer.ps1 -Version 1.1.4 -RuntimeVersion 10.0.16
```

`dist`에 설치 파일과 SHA-256 체크섬이 생성됩니다. 새 빌드를 배포할 때는 버전을 올리고 `-RuntimeVersion`으로 포함할 .NET 10 패치 버전을 지정합니다. 앱의 업데이트 기능이 인식하도록 GitHub 정식 릴리스의 태그는 `vX.Y.Z`로 지정하고 `BatteryCheck-X.Y.Z-win-x64.msi`와 같은 이름 뒤에 `.sha256`이 붙은 파일을 함께 첨부합니다. 배포 파일은 소스 트리에 포함하지 않습니다.

설치 마법사의 이미지 두 장은 앱 아이콘 원본을 바탕으로 만듭니다. 원본을 바꿨다면 Windows PowerShell에서 `.\installer\Build-Branding.ps1`을 실행합니다. 빌드 후 아래 명령의 `<Payload 경로>`에 빌드가 출력한 폴더를 넣으면 실제 설치 없이 패키지 버전과 파일, 이미지, 진행률·작업 항목 표시, 제거 바로가기 및 옵션 조건을 검사합니다.

```powershell
pwsh -File .\installer\Test-Installer.ps1 -Msi .\dist\BatteryCheck-1.1.4-win-x64.msi -Payload "<Payload 경로>"
```

### 개발 빌드 및 테스트

Windows 실행 파일의 아이콘은 `BatteryCheck.Desktop\Assets\BatteryCheck.ico`에 있습니다. 위젯 제목과 미리보기의 번개 표시는 별도입니다. 기본 원본은 `artwork\BatteryCheck.xaml`이며, `artwork\sizes`에 해당 크기의 파일이 있으면 그 원본을 사용합니다. 원본을 수정한 뒤에는 Windows PowerShell에서 `.\artwork\Build-Icon.ps1`을 실행해 ICO를 다시 만듭니다.

```powershell
dotnet build BatteryCheck.slnx -c Release
dotnet publish BatteryCheck.Desktop -c Release --self-contained false -o publish
dotnet run --project BatteryCheck.Probe -c Release -- --self-test
dotnet run --project BatteryCheck.Probe -c Release -- --hid-battery
dotnet run --project BatteryCheck.UiChecks -c Release
dotnet run --project BatteryCheck.UiChecks -c Release -- --other-options
dotnet run --project BatteryCheck.UiChecks -c Release -- --readme-preview
dotnet run --project BatteryCheck.UiChecks -c Release -- --live
dotnet run --project BatteryCheck.UiChecks -c Release -- --live --gamepad
dotnet run --project BatteryCheck.UiChecks -c Release -- --live --usb-gamepad
dotnet run --project BatteryCheck.Probe -c Release -- --openvr
```

`--live`는 별도 테스트 설정으로 위젯, 옵션의 다섯 메뉴와 팔레트를 숨김 상태에서 렌더링합니다. 화면 고정과 해제, 배율, 예시 장치 수, 이미지 편집과 반전, 네 가지 언어, 초기화 확인과 취소, 테마 전환, VR 감지 중지, Bluetooth 정보 조회, 상시 모니터링과 종료, 양쪽 새로고침 버튼을 확인합니다. 장치 연결 버튼은 누르지 않습니다. 테스트 파일과 미리보기는 `obj/ui-checks`에만 저장합니다. 콘솔의 `--openvr`은 연결 동작을 추가로 검증합니다. `--interfaces`는 HID 인터페이스를 출력합니다. `--watchman`은 SteamVR이 꺼져 있을 때 수신기별로 최대 5초간 데이터 유무만 확인합니다.

`--other-options`는 모의 시작 앱 등록과 릴리스 응답을 사용해 네 언어의 기타 옵션, 저장·취소·초기화와 검증된 설치 파일의 전달을 검사합니다. 실제 시작 프로그램을 바꾸거나 MSI를 실행하지 않습니다.

`--readme-preview`는 실제 장치를 조회하지 않고 예시 데이터로 `docs/widget.png`를 생성합니다.

`--live --gamepad`는 Windows.Gaming.Input에서만 잔량을 제공하는 Xbox Wireless Controller 한 대를 Bluetooth로 연결한 환경에서 사용합니다. 기존 Bluetooth 장치 ID와 위젯의 표시값, 중복 여부, 별칭과 숨김 설정을 검사하고 `obj/ui-checks/widget-gamepad.png`를 저장합니다.

`--live --usb-gamepad`는 잔량을 제공하지 않는 USB XInput 게임패드 한 대가 1번 슬롯에 연결된 환경에서 아이콘과 상태 문구, 미확인 장치 표시 옵션, 위젯 자동 숨김을 확인합니다.

`--hid-battery`는 표준 배터리 항목을 지원하는 HID 인터페이스 수와 게임패드 및 지원 장치의 배터리 항목, 잔량, 충전 상태를 확인합니다. 지원 항목이 없거나 조회하지 못한 값은 `-`로 표시합니다.
