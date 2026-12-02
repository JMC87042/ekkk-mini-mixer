@echo off
setlocal
if exist "%~dp0EKKK Mini Mixer.exe" (
  start "" "%~dp0EKKK Mini Mixer.exe"
) else if exist "%~dp0..\EKKK Mini Mixer.exe" (
  start "" "%~dp0..\EKKK Mini Mixer.exe"
) else (
  echo EKKK Mini Mixer.exe not found. Extract the complete portable ZIP first.
  pause
)
