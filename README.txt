EKKK Mini Mixer v1.0.0
Windows 10/11 x64 · 개인용 독립 앱 + Chrome/Edge 확장

바로 시작
권장: OneClick.zip 전체 압축 해제 → Install.bat 실행 → 라이선스 Y 1회.
앱과 무료 음성 모델을 연속 설치하고 실행합니다. 확장은 마지막 안내에 따라 직접 등록합니다.
상세: docs/ONE-CLICK-INSTALL.ko.txt

기존 설치 방식:
1. Setup.exe를 실행하거나 Portable ZIP 전체를 풀고 Run.bat를 실행합니다.
2. 설정 → 무료 음성 모델 설치 / 검사. 최초 1회 약 401MB를 다운로드합니다.
   OpenRAIL-M 라이선스 동의가 필요하며 결제·API 키·유료 서버는 필요 없습니다.
3. chrome://extensions 또는 edge://extensions에서 개발자 모드를 켭니다.
   '압축해제된 확장 프로그램 로드'로 설치 폴더의 extension 폴더를 선택합니다.
4. 앱 설정에서 로컬 연결 키를 복사합니다.
5. https://ekkk.app/lounge/ 에서 확장 팝업을 열어 키를 붙여 넣고
   '현재 라운지 탭 연결'을 누릅니다. 이후 새 텍스트 채팅부터 전달합니다.
6. Voice와 Music은 처음에는 둘 다 Windows 기본 사운드 출력으로 재생합니다.

비용과 동작
- 유료 API, 구독, 유료 모델, 원격 TTS 서버를 사용하지 않습니다.
- VoiceMeeter/VB-CABLE 구매나 설치는 기본 사용에 필요하지 않습니다.
- 모델과 로컬 MP3/WAV/FLAC은 설치 후 인터넷 없이 실행하도록 구현했습니다.
- 라운지와 YouTube에는 인터넷이 필요합니다.
- YouTube 영상 창은 무료 Microsoft Edge WebView2 런타임이 필요합니다.
  대부분의 Windows 10/11에 설치되어 있으며 없으면 Microsoft 공식 사이트에서 설치합니다.
- 일반 Windows TTS는 사용자 팝업에서 system을 선택합니다. 해당 언어 음성이 필요합니다.
- 제공 음성은 Supertonic 3의 남성 5 / 여성 5 프로필입니다. 20종이 아닙니다.
  개별 프로필을 별개의 학습 모델로 표시하지 않습니다. 출력은 AI 합성 음성입니다.
- 2분 이상 합성이 없으면 모델 세션을 해제해 상시 메모리 사용을 줄입니다.

검증 범위
실행 파일과 설치 파일을 생성했습니다. Linux CPU에서 한국어 10개 프로필과
영어/일본어 PCM 합성, 핵심 로직, HTTP 인증, Chromium MV3 연결을 테스트했습니다.
Windows 실제 GUI·WASAPI 장치·상대방 수신·에코·실제 YouTube 재생은 아직 검증하지
못했습니다. 배포 파일은 코드 서명되지 않았고 Windows SmartScreen 경고가 나올 수 있습니다.
전체 검증 결과는 docs/TEST-REPORT.txt와 docs/WINDOWS-ACCEPTANCE.txt를 확인하세요.

단축키
기본 Ctrl+Shift+M: 숨김/클릭 통과 복원. 시스템 트레이 더블클릭으로도 복원합니다.
복원하면 추가 투명도는 0%로 돌아갑니다. 헤더 EKKK 부분을 드래그해 이동합니다.

포함 파일
extension/ : Chrome/Edge 확장 원본
scripts/ : 설치·실행·모델 설치·자동 빌드 스크립트
licenses/ : 앱·라이브러리·모델 라이선스
models.lock.json : 모델 고정 리비전, 크기, SHA256
소스 ZIP : src/, tests/, .github/workflows/windows-build.yml 포함

개인정보
채팅 원문과 생성 음성은 영구 저장하지 않습니다. 사용자 설정, 재생목록과
최대 4,000개의 제한된 SHA256 중복 키를 로컬에 저장합니다. 키는 최대 24시간 보존하며
다음 메시지 수신 때 만료 항목을 제거합니다. 채팅은 인증된 127.0.0.1 통신만 사용합니다.
YouTube 기능은 해당 영상 ID와 재생 요청을 YouTube에 전송하며 채팅과 분리됩니다.
상세 사용법과 제거 방법: docs/USER-GUIDE.ko.txt
