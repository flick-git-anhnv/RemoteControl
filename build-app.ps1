[CmdletBinding()]
param(
    [switch]$Release,
    [switch]$Run,
    [switch]$SkipTests,
    [switch]$AppendLog,
    [switch]$SkipServerShutdown
)

# Build solution IPGS.RemoteControl.sln + publish win-x64 (neu -Release) + mo app (neu -Run).
# Keep pure ASCII text so Windows CMD / PowerShell 5.1 never breaks fonts.

$ErrorActionPreference = "Stop"
$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $ScriptDir

. (Join-Path $ScriptDir "scripts\build-common.ps1")

try {
    $swAppTotal = [System.Diagnostics.Stopwatch]::StartNew()
    Initialize-BuildLog -RootDir $ScriptDir -Append:$AppendLog

    $Config = if ($Release) { "Release" } else { "Debug" }
    $AppExe = Join-Path $ScriptDir "IPGS.RemoteControl.CcuUI\bin\$Config\net8.0\IPGS.RemoteControl.CcuUI.exe"

    if (-not $AppendLog) {
        Write-Host ""
        Write-Host "==========================================================" -ForegroundColor Cyan
        Write-Host "   IPGS REMOTE CONTROL - TU DONG BUILD UNG DUNG           " -ForegroundColor Cyan
        Write-Host "==========================================================" -ForegroundColor Cyan
    }

    Write-BuildLog "INFO" "Cau hinh build: $Config (Run=$Run, SkipTests=$SkipTests)"
    Write-BuildLog "INFO" "Thu muc goc   : $ScriptDir"
    Write-BuildLog "INFO" "File log      : $script:BuildLogPath"

    # 1. Dong tien trinh CcuUI triet de truoc khi dotnet build
    Stop-CcuUiProcesses

    # 1b. Shutdown build-server cu neu chay doc lap (build-all.ps1 da shutdown truoc do)
    if (-not $SkipServerShutdown) {
        $null = Stop-DotnetBuildServers
    }

    # 2. Build solution (--disable-build-servers + -p:UseSharedCompilation=false -nr:false chong treo)
    Write-Host ""
    $tBuild = Invoke-DotnetStep -StepLabel "Build Solution ($Config)" -DotnetArgs @(
        "build", "IPGS.RemoteControl.sln",
        "-c", $Config,
        "--disable-build-servers",
        "-p:UseSharedCompilation=false",
        "-nr:false",
        "-v:minimal"
    )
    Write-BuildLog "INFO" "Output build EXE du kien: $AppExe"

    # 3. Neu la Release -> Publish win-x64 (kiem tra $LASTEXITCODE nghiem ngat)
    if ($Release) {
        Write-Host ""
        $pubOut = Join-Path $ScriptDir "IPGS.RemoteControl.CcuUI\bin\publish\win-x64"
        # Xoa sach truoc khi publish: khong de file mo coi cua lan build truoc lot vao goi ban giao.
        if (Test-Path $pubOut) {
            Remove-Item -Path $pubOut -Recurse -Force
            Write-BuildLog "INFO" "Da xoa sach thu muc publish cu: $pubOut"
        }
        $tPublish = Invoke-DotnetStep -StepLabel "Publish CcuUI (Release win-x64)" -DotnetArgs @(
            "publish", "IPGS.RemoteControl.CcuUI\IPGS.RemoteControl.CcuUI.csproj",
            "-c", "Release",
            "-r", "win-x64",
            "--self-contained", "false",
            "--disable-build-servers",
            "-p:UseSharedCompilation=false",
            "-nr:false",
            "-v:minimal",
            "-o", $pubOut
        )
        $AppExe = Join-Path $pubOut "IPGS.RemoteControl.CcuUI.exe"
        Write-BuildLog "INFO" "Output publish EXE: $AppExe"
        if (-not $AppendLog) {
            Write-BuildLog "WARN" "Ban publish nay CHUA nhung agent Windows/ARM64 - KHONG dung de ban giao. Ban giao: build-all.bat -Release."
        }
    }

    if (-not (Test-Path $AppExe)) {
        throw "Khong tim thay file EXE sau khi build/publish: $AppExe"
    }

    Write-Host ""
    Write-Host "----------------------------------------------------------" -ForegroundColor DarkGray
    Write-BuildLog "OK" "File chay (EXE): $AppExe"
    Write-Host "----------------------------------------------------------" -ForegroundColor DarkGray

    # 4. Tuy chon chay ngay (tach han khoi handle console bang WorkingDirectory)
    if ($Run) {
        $workDir = Split-Path -Parent $AppExe
        Write-BuildLog "INFO" "Dang khoi dong app: $AppExe (WorkingDirectory: $workDir)"
        $proc = Start-Process -FilePath $AppExe -WorkingDirectory $workDir -PassThru
        Start-Sleep -Milliseconds 500
        if ($proc -and -not $proc.HasExited) {
            Write-BuildLog "OK" "Da khoi dong CcuUI thanh cong (PID=$($proc.Id))."
        } elseif ($proc -and $proc.HasExited) {
            throw "App CcuUI vua mo da thoat ngay lap tuc (ExitCode=$($proc.ExitCode))."
        } else {
            Write-BuildLog "WARN" "Da goi Start-Process nhung khong lay duoc handle PID."
        }
    } else {
        Write-BuildLog "INFO" "Meo: Dung 'build.bat -Run' de vua build vua tu dong mo app!"
    }

    $swAppTotal.Stop()
    $tAppTotal = [math]::Round($swAppTotal.Elapsed.TotalSeconds, 2)
    Write-BuildLog "OK" "build-app.ps1 hoan tat trong ${tAppTotal}s."
} catch {
    Write-BuildFatalError -ErrorRecord $_ -ScriptName "build-app.ps1"
    exit 1
}
