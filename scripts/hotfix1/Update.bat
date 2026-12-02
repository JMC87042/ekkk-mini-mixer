@echo off
chcp 65001 >nul
setlocal
if not exist "%~dp0update.ps1" (
  echo ZIP 전체를 압축 해제한 후 Update.bat를 실행하세요.
  pause
  exit /b 1
)
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0update.ps1"
set "EKKK_RESULT=%ERRORLEVEL%"
echo.
pause
exit /b %EKKK_RESULT%
