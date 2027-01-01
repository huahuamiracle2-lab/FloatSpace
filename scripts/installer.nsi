Unicode true
RequestExecutionLevel user
ManifestDPIAware true
SetCompressor /SOLID lzma
SetCompressorDictSize 32
!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "FileFunc.nsh"
!include "x64.nsh"
!include "WinVer.nsh"
!define UNKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\FloatSpace"
!define MUI_ICON "${PROJECT}\assets\FloatSpace.ico"
!define MUI_UNICON "${PROJECT}\assets\FloatSpace.ico"
Name "FloatSpace ${VERSION}"
OutFile "${OUTPUT}"
InstallDir "$LOCALAPPDATA\Programs\FloatSpace"
InstallDirRegKey HKCU "${UNKEY}" "InstallLocation"
ShowInstDetails show
VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "FloatSpace"
VIAddVersionKey "ProductVersion" "${VERSION}"
VIAddVersionKey "FileDescription" "FloatSpace Windows x64 Setup"
VIAddVersionKey "FileVersion" "${VERSION}.0"
VIAddVersionKey "LegalCopyright" "FloatSpace. All rights reserved."

!define MUI_WELCOMEPAGE_TEXT "安装程序会将 FloatSpace 添加到当前 Windows 账户，并创建开始菜单快捷方式。$\r$\n$\r$\n请先保存临时画面，从系统托盘退出正在运行的 FloatSpace。"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\FloatSpace.exe"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"

Var ExtractOnly
!macro CheckClosed
  System::Call 'kernel32::OpenMutexW(i 0x100000, i 0, w "Local\FloatSpace.Resident.09") p.r0'
  ${If} $0 != 0
    System::Call 'kernel32::CloseHandle(p r0)'
    MessageBox MB_OK|MB_ICONEXCLAMATION "请先保存临时画面并从托盘退出 FloatSpace，然后重试。" /SD IDOK
    SetErrorLevel 3
    Abort
  ${EndIf}
!macroend

Function .onInit
  ${IfNot} ${IsNativeAMD64}
  ${OrIfNot} ${AtLeastWin10}
    MessageBox MB_OK|MB_ICONSTOP "此安装包适用于 Windows 10 或更高版本的 x64 电脑。" /SD IDOK
    SetErrorLevel 2
    Abort
  ${EndIf}
  StrCpy $ExtractOnly 0
  ${GetParameters} $0
  ClearErrors
  ${GetOptions} $0 "/EXTRACT" $1
  ${IfNot} ${Errors}
    StrCpy $ExtractOnly 1
    SetSilent silent
  ${Else}
    !insertmacro CheckClosed
  ${EndIf}
FunctionEnd

Function un.onInit
  !insertmacro CheckClosed
FunctionEnd

Section "FloatSpace" SEC_APP
  SetShellVarContext current
  SetRegView 64
  ; Protect unrelated directories, including a portable copy.
  ClearErrors
  FindFirst $0 $1 "$INSTDIR\*"
  scanDirectory:
    StrCmp $1 "" emptyDirectory
    StrCmp $1 "." skipEntry
    StrCmp $1 ".." skipEntry
    FindClose $0
    Goto nonEmpty
  skipEntry:
    FindNext $0 $1
    Goto scanDirectory
  emptyDirectory:
    FindClose $0
    Goto writeFiles
  nonEmpty:
  ${If} $ExtractOnly == 1
    SetErrorLevel 4
    Abort
  ${EndIf}
  ReadRegStr $0 HKCU "${UNKEY}" "InstallLocation"
  ${If} $0 != $INSTDIR
    MessageBox MB_OK|MB_ICONSTOP "请选择空文件夹，或更新到已有的安装目录。" /SD IDOK
    SetErrorLevel 4
    Abort
  ${EndIf}
  writeFiles:
  SetOutPath "$INSTDIR"
  File /r "${PAYLOAD}\*.*"
  ${If} $ExtractOnly == 0
    WriteUninstaller "$INSTDIR\Uninstall.exe"
    CreateDirectory "$SMPROGRAMS\FloatSpace"
    CreateShortCut "$SMPROGRAMS\FloatSpace\FloatSpace.lnk" "$INSTDIR\FloatSpace.exe" "" "$INSTDIR\FloatSpace.exe" 0
    WriteRegStr HKCU "${UNKEY}" "DisplayName" "FloatSpace"
    WriteRegStr HKCU "${UNKEY}" "DisplayVersion" "${VERSION}"
    WriteRegStr HKCU "${UNKEY}" "DisplayIcon" "$INSTDIR\FloatSpace.exe"
    WriteRegStr HKCU "${UNKEY}" "InstallLocation" "$INSTDIR"
    WriteRegStr HKCU "${UNKEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
    WriteRegDWORD HKCU "${UNKEY}" "NoModify" 1
    WriteRegDWORD HKCU "${UNKEY}" "NoRepair" 1
    WriteRegDWORD HKCU "${UNKEY}" "EstimatedSize" ${SIZE_KB}
  ${EndIf}
SectionEnd

Section "Uninstall"
  SetShellVarContext current
  SetRegView 64
  ReadRegStr $0 HKCU "${UNKEY}" "InstallLocation"
  ${If} $0 != $INSTDIR
    Abort
  ${EndIf}
  Delete "$SMPROGRAMS\FloatSpace\FloatSpace.lnk"
  RMDir "$SMPROGRAMS\FloatSpace"
  ; The generated list removes only the files that were shipped.
  !include "${FILELIST}"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  DeleteRegKey HKCU "${UNKEY}"
SectionEnd
