# Unlinker

Windows에서 “다른 프로그램에서 사용 중”이라는 메시지와 함께 삭제가 막힌 파일을 조사합니다. 파일을 사용 중인 프로그램 이름과 PID를 확인하고, 선택한 앱을 닫아 잠금 해제를 시도할 수 있습니다.

![가상 파일의 공유 위반과 파일을 사용 중인 프로그램을 표시한 Unlinker 화면 예시](docs/images/lock-diagnosis.svg)

*가상 파일 경로, 프로세스 이름, PID를 사용한 화면 모형입니다.*

## NSIS 설치 프로그램

[최신 릴리스](https://github.com/turbobit/unlinker/releases/latest)에서 `Unlinker-Setup.exe`를 다운로드해 실행하면 Windows의 x64 또는 ARM64를 감지해 해당 실행 파일을 설치합니다. 관리자 권한 없이 현재 사용자에게 설치되며, 시작 메뉴 바로 가기와 탐색기 우클릭 메뉴가 자동으로 등록됩니다. 설치 위치는 `%LOCALAPPDATA%\Programs\Unlinker`입니다.

Windows `설정 → 앱 → 설치된 앱`에서 `Unlinker`를 제거할 수 있습니다. 제거하면 설치된 파일과 바로 가기, 해당 설치에 연결된 탐색기 메뉴도 정리됩니다.

## 단일 실행 파일 사용 방법

1. 일반 Intel·AMD Windows PC는 `dist/win-x64/Unlinker.exe`, Windows ARM PC는 `dist/win-arm64/Unlinker.exe`를 사용합니다. 실행 파일을 보관할 폴더에 놓고 실행하세요. .NET 런타임은 실행 파일에 포함됩니다.
2. `탐색기 메뉴 추가`를 누릅니다. 현재 Windows 사용자에게만 등록되며 관리자 권한은 필요 없습니다.
3. 탐색기에서 파일 하나를 우클릭하고 `Unlinker로 파일 잠금 확인`을 선택합니다. Windows 11에서는 `추가 옵션 표시` 아래에 있습니다. 앱의 `파일 선택…`으로도 열 수 있습니다.
4. 삭제 접근 진단과 파일을 사용 중인 프로그램의 이름, PID, 종류를 확인합니다. 목록에 있는 프로그램 중에는 파일을 열면서 다른 앱의 삭제를 허용한 경우도 있습니다.
5. 프로그램을 선택해 `앱 닫기 요청`을 누릅니다. Ctrl 또는 Shift를 눌러 여러 개를 고르거나, `모두 선택`으로 종료 가능한 프로그램을 한 번에 선택할 수 있습니다. 선택한 프로그램은 차례로 처리합니다. 앱에서 저장 확인이 뜨면 완료한 다음 `다시 확인`을 누릅니다. 일반 종료가 되지 않는 경우에는 `강제 종료…`를 사용할 수 있습니다. 강제 종료하면 저장하지 않은 작업이 사라질 수 있습니다.
6. 파일이 풀리면 `파일 삭제…` 버튼을 눌러 휴지통으로 이동합니다. 잠금 해제와 삭제를 한 번에 실행하려면 프로그램을 하나 이상 선택하고 `잠금 해제 후 삭제…` 버튼을 누르세요. 별도 확인을 받으면 일반 종료가 끝나지 않은 프로그램만 강제 종료합니다. 파일이 계속 잠겨 있거나 휴지통을 사용할 수 없으면 원래 위치에 남습니다.

권한 오류가 표시되면 `관리자 권한으로 다시 실행…`을 누르세요. UAC 승인 후 선택한 파일을 관리자 권한으로 다시 열어 상태를 확인합니다.

`탐색기 메뉴 해제`를 누르면 등록이 제거됩니다. 실행 파일을 다른 폴더로 옮겼다면 새 위치에서 메뉴를 해제하고 다시 추가하세요.

## CLI 사용 방법

설치 폴더 또는 빌드 출력 폴더에서 `Unlinker.Cli.exe`를 실행합니다.

```powershell
.\Unlinker.Cli.exe check "C:\Demo\sample.txt"
.\Unlinker.Cli.exe unlock "C:\Demo\sample.txt"
.\Unlinker.Cli.exe unlock "C:\Demo\sample.txt" --pid 1234,5678 --force
.\Unlinker.Cli.exe unlock "C:\Demo\sample.txt" --force
.\Unlinker.Cli.exe unlock "C:\Demo\sample.txt" --force --admin
.\Unlinker.Cli.exe delete "C:\Demo\sample.txt"
```

- `check`는 삭제 접근 상태와 사용 중인 프로그램의 PID를 보여 줍니다.
- `unlock`은 현재 확인된 사용 프로세스 전체에 차례로 닫기 요청을 보냅니다. 일부만 처리하려면 `--pid`에 쉼표로 구분한 PID를 입력하거나 옵션을 반복하세요. `--all`은 PID를 생략한 것과 같으며 결과는 PID별로 표시됩니다. `--force`를 추가하면 강제 종료하며 저장하지 않은 작업을 잃을 수 있습니다.
- `delete`는 파일을 휴지통으로 이동합니다. 휴지통을 쓸 수 없는 위치 또는 잠긴 파일은 오류를 반환합니다.
- `--admin`은 Windows 데스크톱에서 UAC 승인 후 관리자 콘솔로 명령을 다시 실행합니다. 원래 콘솔에는 종료 코드가 반환됩니다. 출력을 기록하거나 SSH로 작업할 때는 이미 관리자 권한으로 열린 터미널에서 명령을 실행하세요.
- 종료 코드는 `0` 성공, `1` 작업 실패 또는 종료 대기, `2` 명령 사용법 오류입니다.

## 지원 범위

한 번에 일반 파일 하나를 조사합니다. 파일 사용 프로세스는 Windows Restart Manager가 보고하는 범위에서 표시됩니다. 원격 컴퓨터의 프로그램이나 접근할 수 없는 프로세스로 인해 파일이 잠기면 목록에 표시되지 않을 수 있습니다. 표시된 Windows 오류와 삭제 접근 결과를 함께 확인하세요.

종료 기능은 현재 Windows 세션의 일반 앱 또는 콘솔 프로세스에 적용됩니다. Windows 중요 프로세스, 서비스, 탐색기는 목록에서 확인할 수 있습니다. 파일 권한이나 읽기 전용 속성이 삭제를 막으면 해당 상태를 안내합니다.

- [Windows Restart Manager](https://learn.microsoft.com/en-us/windows/win32/rstmgr/about-restart-manager)
- [탐색기 메뉴의 단일 선택 등록](https://learn.microsoft.com/en-us/windows/win32/shell/how-to-employ-the-verb-selection-model)

## 빌드

.NET 10 SDK가 있는 터미널에서 프로젝트 루트의 아래 명령을 실행합니다.

```powershell
dotnet publish Unlinker.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -o dist/win-x64
dotnet publish cli/Unlinker.Cli.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -o dist/win-x64
```

Windows ARM64용 빌드는 명령에서 `win-x64`를 `win-arm64`로 바꿔 실행합니다.

## NSIS 설치 프로그램 빌드

먼저 위 명령으로 x64와 ARM64를 모두 빌드합니다. NSIS 3.13의 `makensis`가 있는 터미널에서 프로젝트 루트의 아래 명령을 실행하면 `dist/Unlinker-Setup.exe`가 생성됩니다.

```sh
makensis -WX installer/Unlinker.nsi
```

Windows에서 설치 프로그램을 확인하려면 실행 후 시작 메뉴에서 Unlinker를 열고, 일반 파일 우클릭 메뉴에 `Unlinker로 파일 잠금 확인`이 표시되는지 확인합니다. Windows 11에서는 `추가 옵션 표시`에서 확인합니다. `설치된 앱`에서 제거한 뒤 시작 메뉴 바로 가기와 탐색기 항목이 사라지는지 확인합니다.

## Windows에서 동작 확인

PowerShell에서 아래 명령으로 임시 폴더의 한글 파일을 만들고 삭제 공유 없이 엽니다. 대화 상자가 열려 있는 동안 탐색기에서 파일을 선택해 잠금 정보를 확인합니다.

```powershell
Add-Type -AssemblyName System.Windows.Forms
$testDir = Join-Path $env:TEMP ('unlinker-' + [guid]::NewGuid())
New-Item -ItemType Directory -Path $testDir | Out-Null
$testFile = Join-Path $testDir '잠금 확인.txt'
Set-Content -LiteralPath $testFile -Value 'Unlinker'
$stream = [IO.File]::Open($testFile, 'Open', 'ReadWrite', 'Read')
try {
    Start-Process explorer.exe ('/select,"' + $testFile + '"')
    [System.Windows.Forms.MessageBox]::Show("파일 잠금 유지 중. PowerShell PID $PID")
} finally {
    $stream.Dispose()
}
```

잠금 유지 중에는 공유 위반과 PowerShell 프로세스가 표시되는지 확인합니다. 대화 상자를 닫고 `다시 확인`을 누르면 삭제 접근이 허용되어야 합니다. `파일 삭제…`에서 `아니요`를 누르면 파일이 남고, `예`를 누르면 임시 파일이 휴지통에 나타나는지 확인합니다. 같은 테스트 파일로 `잠금 해제 후 삭제…`도 확인할 수 있습니다. 프로세스를 선택하고 닫기 요청을 승인하면, 종료와 휴지통 이동을 한 번에 시도합니다. 마지막으로 메뉴를 해제하고 탐색기에서 항목이 제거되었는지 확인합니다.
