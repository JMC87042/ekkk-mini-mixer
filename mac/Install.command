#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
trap 'echo; echo "설치를 완료하지 못했습니다. 위 오류를 확인해 주세요."; read -r -p "Enter를 누르면 닫힙니다. "' ERR
echo 'EKKK Mini Mixer · macOS 전체 설치'
echo '앱 MIT / 음성 모델 OpenRAIL-M / 무료 로컬 실행'
echo '기존 음성과 설정은 유지합니다. 설치 파일의 README.ko.txt를 확인하세요.'
if [ "$(uname -s)" != Darwin ]; then echo 'macOS에서 실행하세요.'; exit 1; fi
case "$(uname -m)" in
 arm64) current=arm64 ;;
 x86_64) if [ "$(sysctl -in sysctl.proc_translated 2>/dev/null || echo 0)" = 1 ]; then current=arm64; else current=x64; fi ;;
 *) echo '지원하지 않는 Mac CPU입니다.'; exit 1 ;;
esac
if [ "$current" != '__ARCH__' ]; then echo "이 파일은 __ARCH__용입니다. $current용 전체 ZIP을 받아 주세요."; exit 1; fi
if pgrep -x 'EKKK Mini Mixer' >/dev/null; then echo '메뉴 막대의 믹서 아이콘 → 종료 후 다시 실행하세요.'; exit 1; fi
echo '[1/4] 전체 파일 SHA256 확인'
/usr/bin/shasum -a 256 -c SHA256SUMS.txt > /dev/null
appname='EKKK Mini Mixer.app'
dest="$HOME/Applications/$appname"
mkdir -p "$HOME/Applications"
stage=$(mktemp -d "$HOME/Applications/.ekkk-install.XXXXXX")
trap 'rm -rf "$stage"' EXIT
echo '[2/4] 내 Applications 폴더에 설치'
/usr/bin/ditto "$appname" "$stage/$appname"
chmod +x "$stage/$appname/Contents/MacOS/EKKK Mini Mixer" "$stage/$appname/Contents/Resources/tts/Ekkk.MacTts"
echo '[3/4] 이 Mac에서 로컬 서명 (Apple 공증 서명은 아님)'
/usr/bin/codesign --force --sign - --timestamp=none "$stage/$appname/Contents/Resources/tts/Ekkk.MacTts"
/usr/bin/codesign --force --deep --sign - --timestamp=none "$stage/$appname"
if [ -e "$dest" ]; then
 backup="$HOME/Applications/EKKK Mini Mixer.previous.$(date +%Y%m%d-%H%M%S).app"
 mv "$dest" "$backup"
 echo "이전 앱 보관: $backup"
fi
mv "$stage/$appname" "$dest"
echo '[4/4] 설치 완료'
echo '처음 실행이 차단되면 시스템 설정 → 개인정보 보호 및 보안에서 확인 후 허용하세요.'
echo '앱 설정에서 무료 AI 음성 설치 → 연결 키 복사 → Chrome/Edge 확장 연결 순서입니다.'
/usr/bin/open "$dest" || true
read -r -p 'Enter를 누르면 설치 창이 닫힙니다. '
