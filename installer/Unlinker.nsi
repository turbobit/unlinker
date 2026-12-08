Unicode True
RequestExecutionLevel user

!include "MUI2.nsh"
!include "x64.nsh"
!include "WinVer.nsh"

!define MENU_KEY "Software\Classes\*\shell\Unlinker.CheckFile"
!define UNINSTALL_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\Unlinker"
!define APP_VERSION "1.2.0"

Name "Unlinker"
OutFile "../dist/Unlinker-Setup.exe"
InstallDir "$LOCALAPPDATA\Programs\Unlinker"
SetCompress off

VIProductVersion "${APP_VERSION}.0"
VIAddVersionKey /LANG=1042 "ProductName" "Unlinker"
VIAddVersionKey /LANG=1042 "FileDescription" "Unlinker 설치 프로그램"
VIAddVersionKey /LANG=1042 "FileVersion" "${APP_VERSION}"
VIAddVersionKey /LANG=1042 "LegalCopyright" "Unlinker"

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Korean"

Var IsArm64

Function .onInit
    SetShellVarContext current
    StrCpy $INSTDIR "$LOCALAPPDATA\Programs\Unlinker"

    ${If} ${AtLeastWin10}
        ${If} ${IsNativeARM64}
            StrCpy $IsArm64 1
            Return
        ${ElseIf} ${IsNativeAMD64}
            StrCpy $IsArm64 0
            Return
        ${EndIf}
    ${EndIf}

    MessageBox MB_OK|MB_ICONSTOP "이 설치 프로그램은 Windows 10 이상 x64 또는 ARM64에서 실행할 수 있습니다." /SD IDOK
    SetErrorLevel 2
    Abort
FunctionEnd

Section "Unlinker"
    SetRegView 64
    SetOutPath "$INSTDIR"
    ClearErrors

    ${If} $IsArm64 == 1
        File "../dist/win-arm64/Unlinker.exe"
        File "../dist/win-arm64/Unlinker.Cli.exe"
    ${Else}
        File "../dist/win-x64/Unlinker.exe"
        File "../dist/win-x64/Unlinker.Cli.exe"
    ${EndIf}

    ${If} ${Errors}
        MessageBox MB_OK|MB_ICONSTOP "Unlinker 파일을 설치할 수 없습니다. 실행 중인 Unlinker를 닫고 다시 시도하세요." /SD IDOK
        SetErrorLevel 2
        Abort
    ${EndIf}

    ClearErrors
    WriteUninstaller "$INSTDIR\Uninstall.exe"
    CreateShortCut "$SMPROGRAMS\Unlinker.lnk" "$INSTDIR\Unlinker.exe"
    WriteRegStr HKCU "${MENU_KEY}\command" "" '"$INSTDIR\Unlinker.exe" "%1"'
    WriteRegStr HKCU "${MENU_KEY}" "MUIVerb" "Unlinker로 파일 잠금 확인"
    WriteRegStr HKCU "${MENU_KEY}" "Icon" '"$INSTDIR\Unlinker.exe",0'
    WriteRegStr HKCU "${MENU_KEY}" "MultiSelectModel" "Single"
    WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayName" "Unlinker"
    WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayVersion" "${APP_VERSION}"
    WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayIcon" '"$INSTDIR\Unlinker.exe",0'
    WriteRegStr HKCU "${UNINSTALL_KEY}" "InstallLocation" "$INSTDIR"
    WriteRegStr HKCU "${UNINSTALL_KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
    WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoModify" 1
    WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoRepair" 1
    ${If} ${Errors}
        MessageBox MB_OK|MB_ICONSTOP "설치 파일이나 Windows 등록 정보를 저장할 수 없습니다. 설치를 다시 시도하세요." /SD IDOK
        SetErrorLevel 2
        Abort
    ${EndIf}

    System::Call 'shell32::SHChangeNotify(i 0x08000000, i 0, p 0, p 0)'
SectionEnd

Section "Uninstall"
    SetShellVarContext current
    SetRegView 64

    Delete "$INSTDIR\Unlinker.exe"
    Delete "$INSTDIR\Unlinker.Cli.exe"
    ${If} ${FileExists} "$INSTDIR\Unlinker.exe"
    ${OrIf} ${FileExists} "$INSTDIR\Unlinker.Cli.exe"
        MessageBox MB_OK|MB_ICONSTOP "실행 중인 Unlinker를 닫고 제거를 다시 시도하세요." /SD IDOK
        SetErrorLevel 2
        Abort
    ${EndIf}

    ReadRegStr $0 HKCU "${MENU_KEY}\command" ""
    ${If} $0 == '"$INSTDIR\Unlinker.exe" "%1"'
        DeleteRegKey HKCU "${MENU_KEY}"
        System::Call 'shell32::SHChangeNotify(i 0x08000000, i 0, p 0, p 0)'
    ${EndIf}

    Delete "$SMPROGRAMS\Unlinker.lnk"
    DeleteRegKey HKCU "${UNINSTALL_KEY}"
    Delete "$INSTDIR\Uninstall.exe"
    RMDir "$INSTDIR"
SectionEnd
