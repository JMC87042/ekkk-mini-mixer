# EKKK Mini Mixer

**v1.0.0 · 수정판 6** — 실버 미니 믹서, 로컬 AI 채팅 음성, 음악과 YouTube 플레이어.

개인이 사용하는 독립 보조 앱입니다. 공식 EKKK 제품이 아니며, EKKK 캐릭터와 상표의 권리는 해당 권리자에게 있습니다.

## 다운로드

[최신 릴리스](https://github.com/JMC87042/ekkk-mini-mixer/releases/latest)에서 전체 설치 ZIP을 받으세요.

| 운영체제 | 파일 | 설치 |
| --- | --- | --- |
| Windows 10/11 x64 | `EKKK-Mini-Mixer-1.0.0-Full-Windows-Hotfix6.zip` | 압축 전체 해제 → `Install.bat` |
| Mac Apple Silicon (M1 이상) | `EKKK-Mini-Mixer-1.0.0-Full-Mac-arm64-Hotfix6.zip` | 압축 전체 해제 → `Install.command` |
| Mac Intel | `EKKK-Mini-Mixer-1.0.0-Full-Mac-x64-Hotfix6.zip` | 압축 전체 해제 → `Install.command` |

기존 앱은 트레이/메뉴 막대에서 완전히 종료한 뒤 설치하세요. 기존 음성 모델과 설정은 유지합니다.
Windows ZIP은 모델 다운로드/검사를 이어서 진행합니다. Mac은 앱 설정에서 무료 AI 음성을 설치하세요.
최초 모델 다운로드는 약 401MB이며, 모델은 Git 저장소나 설치 ZIP에 포함하지 않습니다.
SHA256은 릴리스의 `SHA256SUMS.txt`에서 확인할 수 있습니다.

## 기능

- Master / Music / Voice 볼륨과 음소거, 실버 UI, 상단 투명도 슬라이더.
- 로컬 음악과 별도 공식 YouTube 플레이어.
- Supertonic 3 CPU 로컬 합성: 남성 5 / 여성 5 음성 프로필, 사용자별 음성 설정.
- Chrome/Edge 확장으로 EKKK 라운지의 새 텍스트 채팅을 로컬 앱에 전달.
- 다른 탭/최소화 상태의 채팅 처리용 연결 유지 기능.
- Windows의 Music/Voice 출력 장치 분리. Mac 첫 시험판은 macOS 기본 출력을 사용합니다.
- 믹서와 YouTube 창에 버전 표시.

## 라운지 연결

1. 앱 설정에서 음성을 설치/검사합니다.
2. Chrome `chrome://extensions` 또는 Edge `edge://extensions` → 개발자 모드 → 압축해제된 확장 로드.
3. Windows는 `%LOCALAPPDATA%\Programs\EKKK Mini Mixer\extension`을 선택합니다. Mac은 앱 설정의 **확장 폴더 열기**를 사용합니다.
4. 현재 실행 중인 앱에서 로컬 연결 키를 복사합니다.
5. [EKKK 라운지](https://ekkk.app/lounge/) 탭에서 확장을 열고 키를 붙여 넣은 뒤 **현재 라운지 탭 연결**을 누릅니다.

확장 버전은 **1.0.2**입니다. 기존 확장은 확장 관리 화면에서 새로고침하세요.
본인 채팅은 기본으로 읽지 않습니다. 혼자 시험하려면 앱 설정의 **본인 채팅 읽기**를 켜세요.

## YouTube와 화면 공유

YouTube는 Windows 기본/앱별 출력을 따릅니다. Windows의 Music Custom 장치를 선택해도 플레이어를 막지 않습니다.
Music 볼륨이 0이거나 음소거 상태면 소리가 나지 않습니다. 특정 장치를 사용하려면 플레이어의 **Windows 출력 설정**에서 선택하세요.

투명한 믹서 창을 공유해도 상대 화면에서는 검은 배경이나 빈 사각형이 남을 수 있습니다.
공유 영상의 표시 크기와 전체 오디오 송출은 라운지/브라우저의 처리 방식에 따릅니다.

## 확인 상태

- Windows x64 자체 포함 빌드 및 설치 패키지 무결성을 확인했습니다.
- 로컬 TTS, 핵심 로직/HTTP/WS/DSP, Chrome MV3 확장과 플레이어 명령 연결을 검사했습니다.
- **실제 Windows WPF/오디오 장치, 실제 Mac 실행, 실제 YouTube 영상 재생과 상대방 수신은 이 빌드 환경에서 검증하지 못했습니다.**
- Mac은 첫 시험판입니다. 앱은 유료 개발자 코드 서명/공증을 포함하지 않습니다.
- 영상별 임베드/지역/연령/로그인/광고/백그라운드 제한은 YouTube 정책을 따릅니다.

상세 변경 내역: [수정판 6](docs/HOTFIX6.ko.txt), [YouTube Custom 출력 수정](docs/HOTFIX5.ko.txt).

## 소스 빌드

### Windows

.NET 8 SDK, Node.js 22 이상, NSIS가 필요합니다.

```powershell
cd tests
npm ci
npm test
cd ..
./scripts/build.ps1 -Installer
```

Windows 설치 스크립트와 모델 잠금 목록은 `scripts/`, `models.lock.json`에 있습니다.
자동 Actions 실행은 없습니다. 수동 워크플로는 공개 저장소의 표준 러너에서만 실행하도록 구성했습니다.
`Build release installers`는 기존 초안 릴리스에 설치 파일과 SHA256을 올린 후 공개합니다. 별도 Actions 아티팩트 저장은 사용하지 않습니다.

### macOS 앱 패키징

.NET 8 SDK, Node.js/npm, Python 3.10 이상을 설치한 macOS 또는 Linux에서 실행합니다.

```sh
python3 mac/build-mac.py --arch arm64
python3 mac/build-mac.py --arch x64
```

Electron 45.5.0을 공식 배포처에서 받아 SHA256을 확인하고, macOS용 자체 포함 TTS 엔진과 앱을 묶습니다.
실행할 Mac의 `Install.command`는 앱을 사용자 Applications 폴더로 복사하고 로컬 서명합니다.
Apple Developer ID 서명/공증은 수행하지 않습니다.

## 비용과 라이선스

유료 API 키, 구독 또는 원격 TTS 서버를 사용하지 않습니다. 모델 설치와 라운지/YouTube에는 인터넷이 필요합니다.
라이선스는 앱 [MIT](LICENSE), Supertonic 소스 MIT, 모델 [OpenRAIL-M](licenses/Supertonic-model-OpenRAIL-M.txt)입니다.
모델 이용에는 Section 5와 Attachment A를 포함한 원문 조건이 적용됩니다. 외부 구성요소와 아이콘은 각자의 라이선스/권리를 유지합니다.

채팅 원문과 생성 음성을 영구 파일로 저장하지 않습니다. 실행 중의 연결 키나 개인 설정은 저장소에 포함하지 않습니다.
