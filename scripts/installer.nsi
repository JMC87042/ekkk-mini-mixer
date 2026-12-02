Unicode True
!define MUI_ICON "..\src\Ekkk.App\Assets\Ekkk.ico"
!define MUI_UNICON "..\src\Ekkk.App\Assets\Ekkk.ico"
!include "MUI2.nsh"
!ifndef APPDIR
  !define APPDIR "..\dist\portable"
!endif
!ifndef OUTFILE
  !define OUTFILE "..\dist\EKKK-Mini-Mixer-1.0.0-Setup.exe"
!endif
Name "EKKK Mini Mixer 1.0.0"
OutFile "${OUTFILE}"
InstallDir "$LOCALAPPDATA\Programs\EKKK Mini Mixer"
RequestExecutionLevel user
SetCompressor /SOLID lzma
VIProductVersion "1.0.0.0"
VIAddVersionKey /LANG=1033 "ProductName" "EKKK Mini Mixer"
VIAddVersionKey /LANG=1033 "FileDescription" "EKKK Mini Mixer Installer"
VIAddVersionKey /LANG=1033 "FileVersion" "1.0.0"
VIAddVersionKey /LANG=1033 "LegalCopyright" "EKKK Mini Mixer contributors; third-party licenses included"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_LICENSE "..\LICENSE"
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\EKKK Mini Mixer.exe"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Korean"
!insertmacro MUI_LANGUAGE "English"
Section
  SetOutPath "$INSTDIR"
  File /r "${APPDIR}\*"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateDirectory "$SMPROGRAMS\EKKK Mini Mixer"
  CreateShortcut "$SMPROGRAMS\EKKK Mini Mixer\EKKK Mini Mixer.lnk" "$INSTDIR\EKKK Mini Mixer.exe"
  CreateShortcut "$SMPROGRAMS\EKKK Mini Mixer\Uninstall.lnk" "$INSTDIR\Uninstall.exe"
  CreateShortcut "$DESKTOP\EKKK Mini Mixer.lnk" "$INSTDIR\EKKK Mini Mixer.exe"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\EkkkMiniMixer" "DisplayName" "EKKK Mini Mixer"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\EkkkMiniMixer" "DisplayVersion" "1.0.0"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\EkkkMiniMixer" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegDWORD HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\EkkkMiniMixer" "NoModify" 1
  WriteRegDWORD HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\EkkkMiniMixer" "NoRepair" 1
SectionEnd
Section "Uninstall"
  MessageBox MB_OKCANCEL "Mini Mixer를 종료한 후 계속하세요." IDOK +2
  Abort
  DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "EkkkMiniMixer"
  Delete "$DESKTOP\EKKK Mini Mixer.lnk"
  Delete "$SMPROGRAMS\EKKK Mini Mixer\EKKK Mini Mixer.lnk"
  Delete "$SMPROGRAMS\EKKK Mini Mixer\Uninstall.lnk"
  RMDir "$SMPROGRAMS\EKKK Mini Mixer"
  DeleteRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\EkkkMiniMixer"
  Delete "$INSTDIR\Uninstall.exe"
  !include "${APPDIR}\uninstall-files.nsh"
  RMDir "$INSTDIR"
  MessageBox MB_YESNO|MB_DEFBUTTON2 "사용자 설정과 다운로드한 음성 모델도 완전히 삭제할까요?" IDNO +2
  RMDir /r "$LOCALAPPDATA\EKKK Mini Mixer"
SectionEnd
