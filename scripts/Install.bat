@echo off
chcp 65001 >nul
setlocal
set "EKKK_BOOT=%~dp0install-all.ps1"
if not exist "%EKKK_BOOT%" set "EKKK_BOOT=%~dp0OneClick\install-all.ps1"
if not exist "%EKKK_BOOT%" (
  echo 설치 파일이 없습니다. OneClick ZIP 전체를 압축 해제한 후 Install.bat를 실행하세요.
  pause
  exit /b 1
)
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%EKKK_BOOT%"
set "EKKK_RESULT=%ERRORLEVEL%"
echo.
if not "%EKKK_RESULT%"=="0" echo 설치를 완료하지 못했습니다. 위 오류를 확인하고 다시 실행하세요.
pause
exit /b %EKKK_RESULT%
