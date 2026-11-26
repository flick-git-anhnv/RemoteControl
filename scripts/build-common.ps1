# Shared logging, process-cleanup, and dotnet-runner helpers for build-all.ps1 & build-app.ps1.
# Keep pure ASCII text so Windows CMD / PowerShell 5.1 never breaks fonts.

$script:BuildLogPath = $null

function Initialize-BuildLog {
    param(
        [Parameter(Mandatory = $true)]
        [string]$RootDir,
        [switch]$Append
    )

    $binDir = Join-Path $RootDir "bin"
    if (-not (Test-Path $binDir)) {
        New-Item -ItemType Directory -Force -Path $binDir | Out-Null
    }

    $script:BuildLogPath = Join-Path $binDir "last-build.log"
    $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
    $now = Get-Date -Format "yyyy-MM-dd HH:mm:ss"

    if (-not $Append) {
        $header = "=== IPGS RemoteControl Build Log - $now ===" + [Environment]::NewLine
        [System.IO.File]::WriteAllText($script:BuildLogPath, $header, $utf8NoBom)
    } else {
        $sep = [Environment]::NewLine + "--- Sub-step started at $now ---" + [Environment]::NewLine
        [System.IO.File]::AppendAllText($script:BuildLogPath, $sep, $utf8NoBom)
    }
}

function Write-BuildLogRaw {
    param(
        [string]$Text
    )

    if (-not $script:BuildLogPath) { return }
    $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::AppendAllText($script:BuildLogPath, ($Text + [Environment]::NewLine), $utf8NoBom)
}

function Write-BuildLog {
    param(
        [ValidateSet("INFO", "OK", "WARN", "ERR")]
        [string]$Level = "INFO",
        [Parameter(Mandatory = $true)]
        [string]$Message
    )

    $ts = Get-Date -Format "HH:mm:ss"
    $line = "[$ts] [$Level] $Message"

    $color = switch ($Level) {
        "INFO" { "Cyan" }
        "OK"   { "Green" }
        "WARN" { "Yellow" }
        "ERR"  { "Red" }
        default { "Gray" }
    }

    Write-Host $line -ForegroundColor $color
    Write-BuildLogRaw $line
}

function Stop-CcuUiProcesses {
    Write-BuildLog "INFO" "Dang kiem tra tien trinh IPGS.RemoteControl.CcuUI..."
    $procs = @(Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -like "*CcuUI*" })

    if ($procs.Count -eq 0) {
        Write-BuildLog "INFO" "Khong co tien trinh CcuUI nao dang chay."
        return
    }

    Write-BuildLog "WARN" "Phat hien $($procs.Count) tien trinh CcuUI dang chay. Tien hanh dong truoc khi thao tac file/build:"
    foreach ($p in $procs) {
        $procPath = "(khong doc duoc duong dan)"
        try {
            if ($p.Path) {
                $procPath = $p.Path
            } elseif ($p.MainModule -and $p.MainModule.FileName) {
                $procPath = $p.MainModule.FileName
            }
        } catch {
            $procPath = "(khong du quyen doc path - co the dang chay quyen Administrator)"
        }
        Write-BuildLog "INFO" "  -> PID=$($p.Id) | ProcessName=$($p.ProcessName) | Path=$procPath"
    }

    foreach ($p in $procs) {
        try {
            Stop-Process -Id $p.Id -Force -ErrorAction Stop
        } catch {
            $errMsg = "Khong the dong tien trinh $($p.ProcessName) (PID=$($p.Id)): $($_.Exception.Message). Vui long dong cua so IPGS Remote Control CCU bang tay hoac chay terminal voi quyen Administrator."
            Write-BuildLog "ERR" $errMsg
            throw $errMsg
        }
    }

    $targetIds = @($procs | ForEach-Object { $_.Id })
    $swWait = [System.Diagnostics.Stopwatch]::StartNew()
    $maxWaitMs = 5000
    $stillAlive = @()

    while ($swWait.ElapsedMilliseconds -lt $maxWaitMs) {
        $stillAlive = @(Get-Process -ErrorAction SilentlyContinue | Where-Object {
            ($targetIds -contains $_.Id) -or ($_.ProcessName -like "*CcuUI*")
        })
        if ($stillAlive.Count -eq 0) {
            break
        }
        Start-Sleep -Milliseconds 200
    }
    $swWait.Stop()

    if ($stillAlive.Count -gt 0) {
        $aliveList = ($stillAlive | ForEach-Object { "PID=$($_.Id) ($($_.ProcessName))" }) -join ", "
        $errMsg = "Tien trinh CcuUI van con ton tai sau 5s cho thoat: $aliveList. Vui long dong cua so CCU bang tay hoac chay terminal voi quyen Administrator (dung build ngay de tranh MSBuild ket MSB3027)."
        Write-BuildLog "ERR" $errMsg
        throw $errMsg
    }

    Start-Sleep -Milliseconds 250
    $waitSec = [math]::Round($swWait.Elapsed.TotalSeconds, 2)
    Write-BuildLog "OK" "Da dong triet de $($procs.Count) tien trinh CcuUI (thoat hoan toan sau ${waitSec}s)."
}

function Invoke-DotnetStep {
    param(
        [Parameter(Mandatory = $true)]
        [string]$StepLabel,
        [Parameter(Mandatory = $true)]
        [string[]]$DotnetArgs
    )

    Write-BuildLog "INFO" "[$StepLabel] Bat dau: dotnet $($DotnetArgs -join ' ')"
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    $prevEap = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    $exitCode = 0

    try {
        & dotnet @DotnetArgs 2>&1 | ForEach-Object {
            $line = if ($_ -is [System.Management.Automation.ErrorRecord]) { $_.ToString() } else { [string]$_ }
            Write-Host $line
            Write-BuildLogRaw $line
        }
        $exitCode = $LASTEXITCODE
    } finally {
        $ErrorActionPreference = $prevEap
        $sw.Stop()
    }

    $elapsed = [math]::Round($sw.Elapsed.TotalSeconds, 2)
    if ($exitCode -ne 0) {
        $errMsg = "[$StepLabel] THAT BAI (Ma loi: $exitCode) sau ${elapsed}s."
        Write-BuildLog "ERR" $errMsg
        throw $errMsg
    }

    Write-BuildLog "OK" "[$StepLabel] Hoan tat trong ${elapsed}s."
    return $elapsed
}

function Stop-DotnetBuildServers {
    return (Invoke-DotnetStep -StepLabel "Build-Server Shutdown" -DotnetArgs @("build-server", "shutdown"))
}

function Write-BuildFatalError {
    param(
        [Parameter(Mandatory = $true)]
        [System.Management.Automation.ErrorRecord]$ErrorRecord,
        [Parameter(Mandatory = $true)]
        [string]$ScriptName
    )

    $msg = $ErrorRecord.Exception.Message
    $lineNo = if ($ErrorRecord.InvocationInfo) { $ErrorRecord.InvocationInfo.ScriptLineNumber } else { "N/A" }
    $srcFile = if ($ErrorRecord.InvocationInfo -and $ErrorRecord.InvocationInfo.ScriptName) { $ErrorRecord.InvocationInfo.ScriptName } else { $ScriptName }
    $scriptStack = if ($ErrorRecord.ScriptStackTrace) { $ErrorRecord.ScriptStackTrace } else { "(none)" }
    $exStack = if ($ErrorRecord.Exception.StackTrace) { $ErrorRecord.Exception.StackTrace } else { "(none)" }
    $logInfo = if ($script:BuildLogPath) { $script:BuildLogPath } else { "(chua khoi tao)" }

    $lines = @(
        "==========================================================",
        "BUILD THAT BAI trong $ScriptName",
        "Thong bao loi : $msg",
        "Dong loi      : $srcFile (line $lineNo)",
        "ScriptStack   : $scriptStack",
        "ExceptionStack: $exStack",
        "Xem log tai   : $logInfo",
        "=========================================================="
    )

    foreach ($l in $lines) {
        if ($script:BuildLogPath) {
            Write-BuildLog "ERR" $l
        } else {
            Write-Host $l -ForegroundColor Red
        }
    }
}
