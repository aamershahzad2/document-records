; Document Records installer (NSIS). Build: makensis installer/DocumentRecords.nsi
; Expects the published app in installer/payload (see installer/build-installer.sh).
Unicode true
SetCompressor /SOLID lzma

!define APPNAME "Document Records"
!define EXENAME "DocumentRecords.exe"
!ifndef VERSION
  !define VERSION "1.0.0"
!endif
!define PROJECTURL "https://github.com/aamershahzad2/document-records"
!define UNINSTKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\DocumentRecords"

Name "${APPNAME}"
OutFile "DocumentRecords-Setup-${VERSION}.exe"
Icon "..\src\DocumentRecords.App\app.ico"
UninstallIcon "..\src\DocumentRecords.App\app.ico"
; Per-user install: no administrator rights needed.
RequestExecutionLevel user
InstallDir "$LOCALAPPDATA\Programs\DocumentRecords"
InstallDirRegKey HKCU "Software\DocumentRecords" "InstallDir"

VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "${APPNAME}"
VIAddVersionKey "FileDescription" "${APPNAME} Setup"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "ProductVersion" "${VERSION}"
VIAddVersionKey "LegalCopyright" ""
VIAddVersionKey "Comments" "${PROJECTURL}"

!include "MUI2.nsh"
!include "FileFunc.nsh"
!include "WinVer.nsh"
!include "x64.nsh"

!define MUI_ICON "..\src\DocumentRecords.App\app.ico"
!define MUI_UNICON "..\src\DocumentRecords.App\app.ico"
!define MUI_ABORTWARNING
!define MUI_FINISHPAGE_RUN "$INSTDIR\${EXENAME}"
!define MUI_FINISHPAGE_RUN_TEXT "Start ${APPNAME}"

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"

; Say clearly why the app can't run here, instead of installing something that won't start.
Function .onInit
  ${IfNot} ${AtLeastWin10}
  ${OrIfNot} ${AtLeastBuild} 17763
    MessageBox MB_OK|MB_ICONSTOP "${APPNAME} needs Windows 10 version 1809 or newer, or Windows 11." /SD IDOK
    Abort
  ${EndIf}
  ${IfNot} ${RunningX64}
    MessageBox MB_OK|MB_ICONSTOP "${APPNAME} needs a 64-bit version of Windows." /SD IDOK
    Abort
  ${EndIf}
FunctionEnd

; The uninstaller removes the whole install folder, so only allow a dedicated folder.
Function .onVerifyInstDir
  StrCpy $0 "$INSTDIR" "" -16
  StrCmp $0 "\DocumentRecords" ok
    Abort
  ok:
FunctionEnd

Section "${APPNAME}" SecMain
  SectionIn RO
  ; Close a running copy so files can be replaced on upgrade.
  nsExec::Exec 'taskkill /IM ${EXENAME} /F'
  SetOutPath "$INSTDIR"
  File /r "payload\*.*"
  WriteUninstaller "$INSTDIR\Uninstall.exe"

  CreateDirectory "$SMPROGRAMS\${APPNAME}"
  CreateShortcut "$SMPROGRAMS\${APPNAME}\${APPNAME}.lnk" "$INSTDIR\${EXENAME}"
  CreateShortcut "$SMPROGRAMS\${APPNAME}\Uninstall ${APPNAME}.lnk" "$INSTDIR\Uninstall.exe"

  WriteRegStr HKCU "Software\DocumentRecords" "InstallDir" "$INSTDIR"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayName" "${APPNAME}"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${UNINSTKEY}" "Publisher" "${APPNAME}"
  WriteRegStr HKCU "${UNINSTKEY}" "URLInfoAbout" "${PROJECTURL}"
  WriteRegStr HKCU "${UNINSTKEY}" "URLUpdateInfo" "${PROJECTURL}/releases/latest"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayIcon" "$INSTDIR\${EXENAME}"
  WriteRegStr HKCU "${UNINSTKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINSTKEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "${UNINSTKEY}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegDWORD HKCU "${UNINSTKEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTKEY}" "NoRepair" 1
  ${GetSize} "$INSTDIR" "/S=0K" $0 $1 $2
  WriteRegDWORD HKCU "${UNINSTKEY}" "EstimatedSize" $0
SectionEnd

Section "Desktop shortcut" SecDesktop
  CreateShortcut "$DESKTOP\${APPNAME}.lnk" "$INSTDIR\${EXENAME}"
SectionEnd


Section "Uninstall"
  nsExec::Exec 'taskkill /IM ${EXENAME} /F'
  Delete "$DESKTOP\${APPNAME}.lnk"
  Delete "$SMSTARTUP\${APPNAME}.lnk"
  DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "DocumentRecords"
  RMDir /r "$SMPROGRAMS\${APPNAME}"
  RMDir /r "$INSTDIR"
  DeleteRegKey HKCU "${UNINSTKEY}"
  DeleteRegKey HKCU "Software\DocumentRecords"
  ; Documents and scans in %LOCALAPPDATA%\DocumentRecords are kept on purpose.
  MessageBox MB_YESNO|MB_ICONQUESTION|MB_DEFBUTTON2 \
    "Also delete your saved documents and scans?$\r$\n($LOCALAPPDATA\DocumentRecords)$\r$\n$\r$\nChoose No to keep them for a later reinstall." \
    /SD IDNO IDNO keepdata
    RMDir /r "$LOCALAPPDATA\DocumentRecords"
  keepdata:
SectionEnd
