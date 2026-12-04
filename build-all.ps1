[CmdletBinding()]
param(
    [switch]$Release,
    [switch]$Run
)

# Build TAT CA trong 1 lan: dong bo scripts -> publish 3 agent (Linux x64, Windows, ARM64 DRM)
# -> build CCU (goi build-app.ps1). Voi -Release: nhung du 3 agent vao goi publish CCU va tu kiem tra goi
# => thu muc IPGS.RemoteControl.CcuUI\bin\publish\win-x64 la GOI BAN GIAO (xem docs\devops\BAN-GIAO.md).
# Keep pure ASCII so Windows CMD / PowerShell 5.1 never breaks fonts.
#   build-all.bat            build Debug
#   build-all.bat -Run       build xong mo app
#   build-all.bat -Release   build Release + dong goi ban giao (CCU win-x64 + du 3 agent)

$ErrorActionPreference = "Stop"
$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $ScriptDir

. (Join-Path $ScriptDir "scripts\build-common.ps1")

# Xoa sach thu muc output truoc khi publish: khong de file mo coi / appsettings.json cu (token test) lot vao goi.
function Reset-OutputDir {
    param([Parameter(Mandatory = $true)][string]$Path)
    if (Test-Path $Path) {
        Remove-Item -Path $Path -Recurse -Force
        Write-BuildLog "INFO" "Da xoa sach thu muc cu: $Path"
    }
}

# robocopy tra ma 0-7 = thanh cong, >= 8 = loi.
function Invoke-Robocopy {
    param(
        [Parameter(Mandatory = $true)][string]$Source,
        [Parameter(Mandatory = $true)][string]$Destination,
        [string[]]$Options = @()
    )
    & robocopy $Source $Destination @Options /NFL /NDL /NJH /NJS /NP | Out-Null
    $rc = $LASTEXITCODE
    $global:LASTEXITCODE = 0
    if ($rc -ge 8) {
        throw "robocopy $Source -> $Destination that bai (ma $rc)."
    }
}

function Get-FileSha256 {
    param([Parameter(Mandatory = $true)][string]$Path)
    return (Get-FileHash -Path $Path -Algorithm SHA256).Hash
}

try {
    $swTotal = [System.Diagnostics.Stopwatch]::StartNew()
    Initialize-BuildLog -RootDir $ScriptDir

    $modeName = if ($Release) { "Release" } else { "Debug" }
    Write-Host ""
    Write-Host "==========================================================" -ForegroundColor Cyan
    Write-Host "   IPGS REMOTE CONTROL - BUILD TAT CA (AGENT + CCU)       " -ForegroundColor Cyan
    Write-Host "==========================================================" -ForegroundColor Cyan
    Write-BuildLog "INFO" "Che do build : $modeName (Run=$Run)"
    Write-BuildLog "INFO" "Thu muc goc  : $ScriptDir"
    Write-BuildLog "INFO" "File log     : $script:BuildLogPath"

    # 0. Shutdown cac build-server cu de tranh treo MSBuild / VBCSCompiler
    $tShutdown = Stop-DotnetBuildServers

    # 1. Dong bo script nguon scripts\ -> IPGS.RemoteControl.CcuUI\Resources\scripts (goi CCU luon mang ban moi nhat).
    #    windows-agent: CCU chi dung install-win-agent.ps1 -> chi chep file nay (khong mang OpenSSH-Win64.zip...).
    Write-Host ""
    Write-BuildLog "INFO" "[1/7] Dong bo scripts\ -> CcuUI\Resources\scripts..."
    $swStep1 = [System.Diagnostics.Stopwatch]::StartNew()
    $srcScripts = Join-Path $ScriptDir "scripts"
    $resScripts = Join-Path $ScriptDir "IPGS.RemoteControl.CcuUI\Resources\scripts"
    foreach ($sub in @("linux-kiosk", "lubuntu-kiosk")) {
        Invoke-Robocopy -Source (Join-Path $srcScripts $sub) -Destination (Join-Path $resScripts $sub) -Options @("/MIR")
    }
    $resWinScripts = Join-Path $resScripts "windows-agent"
    Reset-OutputDir -Path $resWinScripts
    New-Item -ItemType Directory -Force -Path $resWinScripts | Out-Null
    Copy-Item -Path (Join-Path $srcScripts "windows-agent\install-win-agent.ps1") -Destination $resWinScripts -Force
    $swStep1.Stop()
    $tStep1 = [math]::Round($swStep1.Elapsed.TotalSeconds, 2)
    Write-BuildLog "OK" "[1/7] Dong bo linux-kiosk, lubuntu-kiosk, windows-agent\install-win-agent.ps1 trong ${tStep1}s."

    # 2. Remote Agent Linux (framework-dependent, giong tai lieu DEPLOY-remote-control.md)
    $linuxOut = Join-Path $ScriptDir "bin\publish\zcu-agent-linux-x64"
    Write-Host ""
    Write-BuildLog "INFO" "[2/7] Publish Remote Agent Linux (linux-x64) -> $linuxOut"
    Reset-OutputDir -Path $linuxOut
    $tStep2 = Invoke-DotnetStep -StepLabel "2/7 Publish ZcuAgent linux-x64" -DotnetArgs @(
        "publish", "IPGS.RemoteControl.ZcuAgent\IPGS.RemoteControl.ZcuAgent.csproj",
        "-c", "Release",
        "-r", "linux-x64",
        "--self-contained", "false",
        "--disable-build-servers",
        "-p:UseSharedCompilation=false",
        "-nr:false",
        "-v:minimal",
        "-o", $linuxOut
    )

    # 3. Dong CcuUI triet de truoc khi thao tac Resources, xoa libhost*/libclr* (G024), chep & xac minh
    Write-Host ""
    Write-BuildLog "INFO" "[3/7] Dong CcuUI (neu dang chay) va chep ZcuAgent Linux vao Resources..."
    Stop-CcuUiProcesses

    $swStep3 = [System.Diagnostics.Stopwatch]::StartNew()
    $resDir = Join-Path $ScriptDir "IPGS.RemoteControl.CcuUI\Resources\zcu-agent\linux-x64"
    if (-not (Test-Path $resDir)) {
        New-Item -ItemType Directory -Force -Path $resDir | Out-Null
    }

    $staleHostFiles = @(Get-ChildItem -Path $resDir -Force -ErrorAction SilentlyContinue | Where-Object {
        $_.Name -like "libhost*" -or $_.Name -like "libclr*"
    })
    foreach ($stale in $staleHostFiles) {
        Remove-Item -Path $stale.FullName -Force
        Write-BuildLog "WARN" "[3/7] Da xoa file cam (G024) con sot: $($stale.Name)"
    }

    $filesToCopy = @(Get-ChildItem -Path $linuxOut -File | Where-Object {
        $_.Name -notlike "libhost*" -and $_.Name -notlike "libclr*" -and $_.Name -ne "appsettings.json"
    })
    if ($filesToCopy.Count -eq 0) {
        throw "[3/7] Khong tim thay file nao trong $linuxOut de chep vao Resources."
    }

    foreach ($item in $filesToCopy) {
        Copy-Item -Path $item.FullName -Destination (Join-Path $resDir $item.Name) -Force
    }

    $resFiles = @(Get-ChildItem -Path $resDir -File)
    $badFiles = @($resFiles | Where-Object { $_.Name -like "libhost*" -or $_.Name -like "libclr*" })
    if ($badFiles.Count -gt 0) {
        $badNames = ($badFiles | ForEach-Object { $_.Name }) -join ", "
        throw "[3/7] Phat hien $($badFiles.Count) file libhost*/libclr* trong $resDir (vi pham G024): $badNames"
    }

    $swStep3.Stop()
    $tStep3 = [math]::Round($swStep3.Elapsed.TotalSeconds, 2)
    Write-BuildLog "OK" "[3/7] Chep $($filesToCopy.Count) file vao $resDir thanh cong trong ${tStep3}s. Tong file hien co: $($resFiles.Count) | libhost*/libclr*: 0."

    # 4. Remote Agent Windows (self-contained)
    $winOut = Join-Path $ScriptDir "IPGS.RemoteControl.WinAgent\publish\win-x64-sc"
    Write-Host ""
    Write-BuildLog "INFO" "[4/7] Publish Remote Agent Windows (win-x64, self-contained) -> $winOut"
    Reset-OutputDir -Path $winOut
    $tStep4 = Invoke-DotnetStep -StepLabel "4/7 Publish WinAgent win-x64" -DotnetArgs @(
        "publish", "IPGS.RemoteControl.WinAgent\IPGS.RemoteControl.WinAgent.csproj",
        "-c", "Release",
        "-r", "win-x64",
        "--self-contained", "true",
        "--disable-build-servers",
        "-p:UseSharedCompilation=false",
        "-nr:false",
        "-v:minimal",
        "-o", $winOut
    )

    # 5. Remote Agent ARM64 DRM (self-contained, board RV1126B khong co .NET runtime)
    $armOut = Join-Path $ScriptDir "IPGS.RemoteControl.ArmDrmAgent\publish\linux-arm64"
    Write-Host ""
    Write-BuildLog "INFO" "[5/7] Publish Remote Agent ARM64 DRM (linux-arm64, self-contained) -> $armOut"
    Reset-OutputDir -Path $armOut
    $tStep5 = Invoke-DotnetStep -StepLabel "5/7 Publish ArmDrmAgent linux-arm64" -DotnetArgs @(
        "publish", "IPGS.RemoteControl.ArmDrmAgent\IPGS.RemoteControl.ArmDrmAgent.csproj",
        "-c", "Release",
        "-r", "linux-arm64",
        "--self-contained", "true",
        "-p:PublishSingleFile=false",
        "--disable-build-servers",
        "-p:UseSharedCompilation=false",
        "-nr:false",
        "-v:minimal",
        "-o", $armOut
    )

    # 6. Build CCU (goi build-app.ps1 voi -AppendLog va -SkipServerShutdown; -Release tu xoa sach thu muc publish)
    Write-Host ""
    Write-BuildLog "INFO" "[6/7] Build & Publish CCU (build-app.ps1 -Release:$Release -Run:$Run)..."
    $swStep6 = [System.Diagnostics.Stopwatch]::StartNew()
    $global:LASTEXITCODE = 0
    & (Join-Path $ScriptDir "build-app.ps1") -Release:$Release -Run:$Run -AppendLog -SkipServerShutdown
    $step6Code = $LASTEXITCODE
    $swStep6.Stop()
    $tStep6 = [math]::Round($swStep6.Elapsed.TotalSeconds, 2)

    if ($step6Code -ne 0) {
        throw "[6/7] build-app.ps1 that bai (ma loi: $step6Code) sau ${tStep6}s."
    }
    Write-BuildLog "OK" "[6/7] Build CCU hoan tat trong ${tStep6}s."

    # 7. (-Release) Nhung WinAgent + ArmDrmAgent vao goi publish CCU va tu kiem tra goi ban giao
    $tStep7 = 0
    if ($Release) {
        Write-Host ""
        Write-BuildLog "INFO" "[7/7] Nhung agent Windows + ARM64 vao goi va kiem tra goi ban giao..."
        $swStep7 = [System.Diagnostics.Stopwatch]::StartNew()
        $pubDir = Join-Path $ScriptDir "IPGS.RemoteControl.CcuUI\bin\publish\win-x64"
        $pubRes = Join-Path $pubDir "Resources"
        $agentExclude = @("/MIR", "/XF", "*.pdb", "agent-tls.pfx", "agent.log")
        Invoke-Robocopy -Source $winOut -Destination (Join-Path $pubRes "win-agent\win-x64") -Options $agentExclude
        Invoke-Robocopy -Source $armOut -Destination (Join-Path $pubRes "arm-drm-agent\linux-arm64") -Options $agentExclude

        # 7a. Du file bat buoc
        $required = @(
            "IPGS.RemoteControl.CcuUI.exe",
            "Resources\scripts\linux-kiosk\1-install-software.sh",
            "Resources\scripts\linux-kiosk\2-configure-system.sh",
            "Resources\scripts\lubuntu-kiosk\1-install-software.sh",
            "Resources\scripts\lubuntu-kiosk\2-configure-system.sh",
            "Resources\scripts\windows-agent\install-win-agent.ps1",
            "Resources\zcu-agent\linux-x64\IPGS.RemoteControl.ZcuAgent",
            "Resources\dotnet-runtime\dotnet-runtime-8.0-linux-x64.tar.gz",
            "Resources\win-agent\win-x64\IPGS.RemoteControl.WinAgent.exe",
            "Resources\win-agent\win-x64\coreclr.dll",
            "Resources\arm-drm-agent\linux-arm64\IPGS.RemoteControl.ArmDrmAgent",
            "Resources\arm-drm-agent\linux-arm64\libcoreclr.so"
        )
        $missing = @($required | Where-Object { -not (Test-Path (Join-Path $pubDir $_)) })
        if ($missing.Count -gt 0) {
            throw "[7/7] Goi ban giao THIEU file: $($missing -join ', ')"
        }

        # 7b. Script trong goi phai trung tung byte voi script nguon (khong mang ban cu)
        $scriptPairs = @()
        foreach ($sub in @("linux-kiosk", "lubuntu-kiosk")) {
            foreach ($f in Get-ChildItem -Path (Join-Path $srcScripts $sub) -File) {
                $scriptPairs += ,@($f.FullName, (Join-Path $pubRes "scripts\$sub\$($f.Name)"))
            }
        }
        $scriptPairs += ,@((Join-Path $srcScripts "windows-agent\install-win-agent.ps1"), (Join-Path $pubRes "scripts\windows-agent\install-win-agent.ps1"))
        $stale = @($scriptPairs | Where-Object { -not (Test-Path $_[1]) -or (Get-FileSha256 $_[0]) -ne (Get-FileSha256 $_[1]) } | ForEach-Object { $_[1] })
        if ($stale.Count -gt 0) {
            throw "[7/7] Script trong goi KHAC script nguon: $($stale -join ', ')"
        }

        # 7c. Khong co file cam: libhost*/libclr* trong zcu-agent (G024), chung chi / log cua may dev
        $forbidden = @(Get-ChildItem -Path (Join-Path $pubRes "zcu-agent") -Recurse -File | Where-Object { $_.Name -like "libhost*" -or $_.Name -like "libclr*" })
        $forbidden += @(Get-ChildItem -Path $pubDir -Recurse -File | Where-Object { $_.Name -like "*.pfx" -or $_.Name -eq "agent.log" })
        if ($forbidden.Count -gt 0) {
            throw "[7/7] Goi ban giao chua file cam: $(($forbidden | ForEach-Object { $_.FullName }) -join ', ')"
        }

        $pubFiles = @(Get-ChildItem -Path $pubDir -Recurse -File)
        $pubMb = [math]::Round((($pubFiles | Measure-Object -Property Length -Sum).Sum / 1MB), 1)
        $swStep7.Stop()
        $tStep7 = [math]::Round($swStep7.Elapsed.TotalSeconds, 2)
        Write-BuildLog "OK" "[7/7] Goi ban giao hop le: $($required.Count) file bat buoc, $($scriptPairs.Count) script trung nguon, 0 file cam. Tong $($pubFiles.Count) file / $pubMb MB (${tStep7}s)."
        Write-BuildLog "OK" "GOI BAN GIAO: $pubDir  (chep NGUYEN thu muc nay - xem docs\devops\BAN-GIAO.md)"

        # 7d. Goi CCU Linux (linux-x64, self-contained): publish them, nhung agent, kiem tra nghiem ngat nhu goi Windows
        Write-Host ""
        $linPub = Join-Path $ScriptDir "IPGS.RemoteControl.CcuUI\bin\publish\linux-x64"
        Write-BuildLog "INFO" "[7/7] Publish CCU Linux (linux-x64, self-contained) -> $linPub"
        Reset-OutputDir -Path $linPub
        $null = Invoke-DotnetStep -StepLabel "7/7 Publish CcuUI linux-x64" -DotnetArgs @(
            "publish", "IPGS.RemoteControl.CcuUI\IPGS.RemoteControl.CcuUI.csproj",
            "-c", "Release",
            "-r", "linux-x64",
            "--self-contained", "true",
            "-p:PublishSingleFile=false",
            "--disable-build-servers",
            "-p:UseSharedCompilation=false",
            "-nr:false",
            "-v:minimal",
            "-o", $linPub
        )
        $linRes = Join-Path $linPub "Resources"
        Invoke-Robocopy -Source $winOut -Destination (Join-Path $linRes "win-agent\win-x64") -Options $agentExclude
        Invoke-Robocopy -Source $armOut -Destination (Join-Path $linRes "arm-drm-agent\linux-arm64") -Options $agentExclude
        Copy-Item -Path (Join-Path $srcScripts "run-ccu.sh") -Destination (Join-Path $linPub "run-ccu.sh") -Force

        $linRequired = @(
            "IPGS.RemoteControl.CcuUI",
            "libcoreclr.so",
            "run-ccu.sh",
            "Resources\scripts\linux-kiosk\1-install-software.sh",
            "Resources\scripts\linux-kiosk\2-configure-system.sh",
            "Resources\scripts\lubuntu-kiosk\1-install-software.sh",
            "Resources\scripts\lubuntu-kiosk\2-configure-system.sh",
            "Resources\scripts\windows-agent\install-win-agent.ps1",
            "Resources\zcu-agent\linux-x64\IPGS.RemoteControl.ZcuAgent",
            "Resources\dotnet-runtime\dotnet-runtime-8.0-linux-x64.tar.gz",
            "Resources\win-agent\win-x64\IPGS.RemoteControl.WinAgent.exe",
            "Resources\win-agent\win-x64\coreclr.dll",
            "Resources\arm-drm-agent\linux-arm64\IPGS.RemoteControl.ArmDrmAgent",
            "Resources\arm-drm-agent\linux-arm64\libcoreclr.so"
        )
        $linMissing = @($linRequired | Where-Object { -not (Test-Path (Join-Path $linPub $_)) })
        if ($linMissing.Count -gt 0) {
            throw "[7/7] Goi CCU Linux THIEU file: $($linMissing -join ', ')"
        }

        $linPairs = @()
        foreach ($sub in @("linux-kiosk", "lubuntu-kiosk")) {
            foreach ($f in Get-ChildItem -Path (Join-Path $srcScripts $sub) -File) {
                $linPairs += ,@($f.FullName, (Join-Path $linRes "scripts\$sub\$($f.Name)"))
            }
        }
        $linPairs += ,@((Join-Path $srcScripts "windows-agent\install-win-agent.ps1"), (Join-Path $linRes "scripts\windows-agent\install-win-agent.ps1"))
        $linPairs += ,@((Join-Path $srcScripts "run-ccu.sh"), (Join-Path $linPub "run-ccu.sh"))
        $linStale = @($linPairs | Where-Object { -not (Test-Path $_[1]) -or (Get-FileSha256 $_[0]) -ne (Get-FileSha256 $_[1]) } | ForEach-Object { $_[1] })
        if ($linStale.Count -gt 0) {
            throw "[7/7] Script trong goi CCU Linux KHAC script nguon: $($linStale -join ', ')"
        }

        $linForbidden = @(Get-ChildItem -Path (Join-Path $linRes "zcu-agent") -Recurse -File | Where-Object { $_.Name -like "libhost*" -or $_.Name -like "libclr*" })
        $linForbidden += @(Get-ChildItem -Path $linPub -Recurse -File | Where-Object { $_.Name -like "*.pfx" -or $_.Name -eq "agent.log" })
        if ($linForbidden.Count -gt 0) {
            throw "[7/7] Goi CCU Linux chua file cam: $(($linForbidden | ForEach-Object { $_.FullName }) -join ', ')"
        }

        $linFiles = @(Get-ChildItem -Path $linPub -Recurse -File)
        $linMb = [math]::Round((($linFiles | Measure-Object -Property Length -Sum).Sum / 1MB), 1)
        Write-BuildLog "OK" "[7/7] Goi CCU Linux hop le: $($linRequired.Count) file bat buoc, $($linPairs.Count) script trung nguon, 0 file cam. Tong $($linFiles.Count) file / $linMb MB."
        Write-BuildLog "OK" "GOI BAN GIAO CCU LINUX: $linPub  (chep NGUYEN thu muc nay sang may Linux, chay: bash ./run-ccu.sh)"
    } else {
        Write-BuildLog "INFO" "[7/7] Bo qua dong goi ban giao (chi chay voi -Release)."
    }

    $swTotal.Stop()
    $tTotal = [math]::Round($swTotal.Elapsed.TotalSeconds, 2)
    Write-Host ""
    Write-BuildLog "OK" "TONG KET THOI GIAN: shutdown=${tShutdown}s | [1/7]=${tStep1}s | [2/7]=${tStep2}s | [3/7]=${tStep3}s | [4/7]=${tStep4}s | [5/7]=${tStep5}s | [6/7]=${tStep6}s | [7/7]=${tStep7}s | TONG=${tTotal}s"
    Write-BuildLog "INFO" "Xong. Nho bam '... -> Cai lai remote' tren tung may dich de may do nhan agent moi."
    Write-BuildLog "INFO" "Log day du da luu tai: $script:BuildLogPath"
} catch {
    Write-BuildFatalError -ErrorRecord $_ -ScriptName "build-all.ps1"
    exit 1
}
