EKKK Mini Mixer 1.0.0 · macOS 첫 버전

이 ZIP은 업데이트 조각이 아닌 전체 앱입니다. .NET 런타임과 로컬 TTS 엔진이 포함됩니다.
Apple Silicon은 arm64, Intel Mac은 x64 ZIP을 사용하세요. macOS 14 이상을 대상으로 준비했습니다.
앱·음성은 무료이며 유료 API 키, 구독 또는 서버가 필요하지 않습니다.

설치
1. ZIP 전체를 압축 해제합니다. 실행 중인 믹서는 메뉴 막대에서 종료합니다.
2. Install.command를 실행합니다. 내 Applications 폴더에 설치하며 관리자 비밀번호는 필요하지 않습니다.
3. macOS가 출처를 확인할 수 없다고 차단하면, 내용을 확인한 뒤 시스템 설정 > 개인정보 보호 및 보안 > 확인 후 허용을 사용하세요.
   Install.command를 실행할 수 없으면 터미널에서 chmod +x 를 입력하고 파일을 창으로 끌어 넣어 Enter한 뒤 다시 여세요.
4. 메뉴 막대의 두 캐릭터 아이콘 > 설정 > 무료 AI 음성 설치. 약 401MB를 내려받아 SHA256을 검증합니다.
   라이선스를 확인해 동의하면 설치됩니다. Windows에서 받은 모델 폴더를 옮겼다면 같은 파일을 재사용합니다.
5. Chrome/Edge: chrome://extensions 또는 edge://extensions > 개발자 모드 > 압축해제된 확장 로드.
   앱 설정의 '확장 폴더 열기'에서 열린 extension 폴더를 선택합니다.
6. 앱 설정에서 연결 키 복사 > EKKK 라운지 https://ekkk.app/lounge/ 열기 > 확장 팝업에 키 붙여 넣기 > 현재 라운지 탭 연결.
   Safari 확장은 포함하지 않습니다. 라운지 탭을 닫거나 컴퓨터를 잠자기하면 채팅 수신을 계속할 수 없습니다.

사용
- 실버 믹서의 Master/Music/Voice 슬라이더, 로컬 음악 목록, 별도 공식 YouTube 플레이어.
- EKKK mini mixer 옆 슬라이더로 투명도 조절. 100%이면 클릭 통과. 메뉴 막대 아이콘 또는 Cmd+Shift+M으로 복구.
- 믹서는 별도 창으로 유지됩니다. macOS/공유 프로그램에 따라 캡처 목록과 투명 창의 표시는 달라질 수 있습니다.
- 다른 탭/브라우저 최소화 중 채팅 수신용 확장 heartbeat 포함. 창 최소화 시 YouTube를 강제로 일시정지하지 않습니다.
- 남성 5 / 여성 5 Supertonic 로컬 음성, 사용자별 목소리/볼륨/속도/음높이/음소거. 새 채팅 수신 후 설정에 사용자가 나타납니다.
- 본인 채팅은 기본으로 읽지 않습니다. 혼자 시험하려면 '본인 채팅 읽기'를 켜세요.
- Cmd+, 또는 메뉴 막대에서 설정. 키와 사용자 목록은 별도 보호 창에 표시합니다.
- 앱 닫기 버튼은 메뉴 막대로 보냅니다. 완전히 끝내려면 메뉴 막대 > 종료 또는 Cmd+Q.

저장 위치
~/Library/Application Support/EKKK Mini Mixer/settings.json
~/Library/Application Support/EKKK Mini Mixer/models/
채팅 본문과 생성 음성은 파일로 저장하지 않습니다. 음악 목록은 이 첫 버전에서 앱을 닫으면 비워집니다.
기존 모델을 가져오려면 models 안의 onnx, voice_styles 등의 구조를 그대로 복사한 뒤 '음성 설치 / 검사'를 누르세요.
삭제하려면 앱을 지우세요. 위 Application Support 폴더는 별도로 지워야 설정과 모델이 삭제됩니다.

macOS 첫 버전의 범위와 확인 상태
- 출력은 macOS 기본 오디오 장치를 따릅니다. Windows판의 Music/Voice별 WASAPI 장치 선택은 포함하지 않습니다.
- YouTube 광고/재생/백그라운드 정책은 공식 플레이어 정책을 따릅니다. 항상 백그라운드 재생을 보장하지 않습니다.
- 앱에 Apple 유료 개발자 서명/공증은 없습니다. Install.command는 복사한 앱을 자신의 Mac에서 무료로 로컬 서명합니다.
  Gatekeeper/격리 설정을 자동 삭제하거나 시스템 보안을 해제하지 않습니다.
- Linux 빌드 환경에서 두 Mac CPU의 실행 파일/라이브러리, 채팅 HTTP/WS 인증, 모델 검증, UI, 로컬 TTS 출력을 검사했습니다.
  실제 Mac에서 창/트레이/오디오/화면 공유를 실행 검증하지 못했습니다. 배포 패키지는 macOS 첫 시험 버전입니다.

라이선스: licenses 폴더. 앱 MIT, Supertonic 소스 MIT, 모델 OpenRAIL-M.
EKKK 캐릭터/상표는 해당 권리자 소유입니다. 개인용 독립 보조 앱이며 공식 EKKK 제품임을 뜻하지 않습니다.
