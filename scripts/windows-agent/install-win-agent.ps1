<#
.SYNOPSIS
    Cài / gỡ IPGS WinAgent (điều khiển từ xa máy Windows từ CCU) trên máy đích Windows.

.DESCRIPTION
    Chạy bằng PowerShell với quyền Administrator (trực tiếp hoặc từ xa qua SSH từ CCU)
    trong thư mục đã publish của WinAgent (chứa IPGS.RemoteControl.WinAgent.exe và appsettings.json):

        .\install-win-agent.ps1                                   # cài đặt, tự sinh token ngẫu nhiên
        .\install-win-agent.ps1 -Port 17600 -TargetFps 30 -JpegQuality 70 -AllowedClientIPs 192.168.1.10,192.168.1.0/24
        .\install-win-agent.ps1 -Uninstall                        # gỡ

    Việc script làm:
      1. Chép agent vào C:\Program Files\KztekWinAgent (hoặc -InstallDir), bảo toàn appsettings.json
         và chứng chỉ TLS tự ký agent-tls.pfx (tránh làm đổi vân tay TLS - Gotcha G028).
      2. Ghi appsettings.json: sinh token 32 ký tự hex nếu đang là placeholder, đặt Port, AllowedClientIPs,
         TargetFps, JpegQuality.
      3. Mở Windows Firewall cho cổng TCP $Port VÀ mở luôn ICMPv4/ICMPv6 Echo Request (Ping).
      4. Tắt timeout màn hình và sleep (powercfg) để phiên Desktop luôn sẵn sàng chụp hình GDI.
      5. Tạo Scheduled Task chạy trong phiên Desktop của user đang đăng nhập (hỗ trợ cả khi chạy từ SSH),
         quyền cao nhất (-LogonType Interactive -RunLevel Highest), tự khởi động ngay lập tức.
#>
[CmdletBinding()]
param(
    [string]   $InstallDir       = (Join-Path $env:ProgramFiles 'KztekWinAgent'),
    [int]      $Port             = 17600,
    [string[]] $AllowedClientIPs = @('0.0.0.0/0'),
    [string]   $Token            = '',
    [int]      $TargetFps        = 30,
    [int]      $JpegQuality      = 70,
    # Số máy remote được xem/điều khiển cùng lúc: 0 = không giới hạn, 1-5; -1 = giữ nguyên cấu hình hiện có.
    [int]      $MaxConcurrentClients = -1,
    [switch]   $StartImmediately = $true,
    [switch]   $Uninstall,
    # Có -AllUsers: task chạy lúc đăng nhập của BẤT KỲ user nào (nhóm BUILTIN\Users), không gắn với 1 user cụ thể.
    # Không có (mặc định, CCU cài từ xa dùng cách này): task gắn với user đang ngồi ở Desktop như cũ.
    [switch]   $AllUsers,
    # Chứng chỉ TLS + log để ngoài Program Files: user đăng nhập có thể không ghi được vào Program Files
    # → chứng chỉ đổi mỗi lần khởi động → CCU (ghim vân tay) từ chối.
    [string]   $DataDir          = (Join-Path $env:ProgramData 'KztekWinAgent'),
    # Tự đăng nhập Windows bằng user này sau khi khởi động lại → task 'lúc đăng nhập' chạy → agent tự lên
    # (tương đương service Ubuntu). Bỏ qua nếu máy đã tự đăng nhập bằng một user KHÁC.
    [string]   $AutoLogonUser     = '',
    [string]   $AutoLogonPassword = ''
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

$TaskName = 'KztekWinAgent'
$FwRule   = 'Kztek WinAgent'
$IcmpRule = 'KZTEK Allow ICMPv4 Ping'
$Exe      = 'IPGS.RemoteControl.WinAgent.exe'

$identity  = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = New-Object Security.Principal.WindowsPrincipal($identity)
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Cần chạy PowerShell với quyền Administrator.'
}

function Stop-Agent {
    $svc = Get-Service -Name $TaskName -ErrorAction SilentlyContinue
    if ($svc -and $svc.Status -ne 'Stopped') {
        Stop-Service -Name $TaskName -Force -ErrorAction SilentlyContinue
        try { $svc.WaitForStatus('Stopped', [TimeSpan]::FromSeconds(8)) } catch { }
    }
    Stop-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue
    Get-Process -Name ([IO.Path]::GetFileNameWithoutExtension($Exe)) -ErrorAction SilentlyContinue |
        Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 300
}

if ($Uninstall) {
    Stop-Agent
    if (Get-Service -Name $TaskName -ErrorAction SilentlyContinue) {
        & sc.exe delete $TaskName | Out-Null
    }
    Unregister-ScheduledTask -TaskName $TaskName -Confirm:$false -ErrorAction SilentlyContinue
    Remove-NetFirewallRule -DisplayName $FwRule -ErrorAction SilentlyContinue
    if (Test-Path $InstallDir) {
        # Bảo toàn agent-tls.pfx hoặc xoá toàn bộ khi gỡ hẳn
        Remove-Item $InstallDir -Recurse -Force -ErrorAction SilentlyContinue
    }
    Write-Host 'Đã gỡ WinAgent.' -ForegroundColor Green
    return
}

$src = $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($src)) {
    $src = (Get-Location).Path
}
if (-not (Test-Path (Join-Path $src $Exe))) {
    throw "Không thấy $Exe tại '$src'. Hãy chạy script trong thư mục publish của WinAgent."
}

Stop-Agent
New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null

# Bảo toàn agent-tls.pfx nếu đã có trong InstallDir (Gotcha G028: không làm mất vân tay TLS đã ghim trên CCU)
$tlsCertName = 'agent-tls.pfx'
$existingCertBytes = $null
$existingCertPath = Join-Path $InstallDir $tlsCertName
if (Test-Path $existingCertPath) {
    $existingCertBytes = [IO.File]::ReadAllBytes($existingCertPath)
}

if ((Resolve-Path $src).Path -ne (Resolve-Path $InstallDir).Path) {
    # Giữ appsettings.json cũ (token đã cấu hình) và agent-tls.pfx khi cài đè.
    $keepCfg  = Test-Path (Join-Path $InstallDir 'appsettings.json')
    $keepCert = Test-Path $existingCertPath
    Get-ChildItem $src -Force | Where-Object {
        -not ($keepCfg -and $_.Name -eq 'appsettings.json') -and
        -not ($keepCert -and $_.Name -eq $tlsCertName)
    } | Copy-Item -Destination $InstallDir -Recurse -Force
}

if ($null -ne $existingCertBytes -and -not (Test-Path $existingCertPath)) {
    [IO.File]::WriteAllBytes($existingCertPath, $existingCertBytes)
}

# ── Thư mục dữ liệu (TLS cert + log) trong ProgramData, user thường được ghi ──
New-Item -ItemType Directory -Force -Path $DataDir | Out-Null
& icacls.exe $DataDir /grant '*S-1-5-32-545:(OI)(CI)M' | Out-Null   # BUILTIN\Users: Modify
$dataCertPath = Join-Path $DataDir $tlsCertName
# Nâng cấp từ bản cũ: chứng chỉ đang nằm cạnh exe → chuyển sang DataDir để GIỮ NGUYÊN vân tay đã ghim trên CCU.
if (-not (Test-Path $dataCertPath) -and (Test-Path $existingCertPath)) {
    Copy-Item $existingCertPath $dataCertPath -Force
}
if (Test-Path $existingCertPath) { Remove-Item $existingCertPath -Force -ErrorAction SilentlyContinue }

# ── appsettings.json ─────────────────────────────────────────────────────
$cfgPath = Join-Path $InstallDir 'appsettings.json'
if (-not (Test-Path $cfgPath)) {
    $srcCfg = Join-Path $src 'appsettings.json'
    if (Test-Path $srcCfg) {
        Copy-Item $srcCfg -Destination $cfgPath -Force
    } else {
        $defaultJson = @{
            RemoteControl = @{
                Port = $Port
                Token = ''
                AllowedClientIPs = @('0.0.0.0/0')
                TargetFps = $TargetFps
                JpegQuality = $JpegQuality
                CpuAdaptive = $false
                MaxFrameBytes = 8388608
            }
        } | ConvertTo-Json -Depth 6
        [IO.File]::WriteAllText($cfgPath, $defaultJson, (New-Object Text.UTF8Encoding($false)))
    }
}

$cfg = Get-Content $cfgPath -Raw -Encoding UTF8 | ConvertFrom-Json
$rc  = $cfg.RemoteControl
$needNew = [string]::IsNullOrWhiteSpace($rc.Token) -or $rc.Token -like 'REPLACE_WITH*'
if ($Token) {
    $rc.Token = $Token
} elseif ($needNew) {
    $bytes = New-Object byte[] 16
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    $rc.Token = -join ($bytes | ForEach-Object { $_.ToString('x2') })
}

$rc.Port = $Port
$rc.AllowedClientIPs = @($AllowedClientIPs)
$rc | Add-Member -NotePropertyName 'TlsCertPath' -NotePropertyValue $dataCertPath -Force
if ($TargetFps -gt 0) {
    $rc | Add-Member -NotePropertyName 'TargetFps' -NotePropertyValue $TargetFps -Force
}
if ($JpegQuality -gt 0) {
    $rc | Add-Member -NotePropertyName 'JpegQuality' -NotePropertyValue $JpegQuality -Force
}
if ($MaxConcurrentClients -ge 0) {
    $rc | Add-Member -NotePropertyName 'MaxConcurrentClients' -NotePropertyValue ([Math]::Min(5, $MaxConcurrentClients)) -Force
}

# UTF-8 không BOM để .NET đọc JSON chắc chắn.
[IO.File]::WriteAllText($cfgPath, ($cfg | ConvertTo-Json -Depth 8), (New-Object Text.UTF8Encoding($false)))

# ── Firewall (TCP Port + ICMP Ping) ──────────────────────────────────────
Remove-NetFirewallRule -DisplayName $FwRule -ErrorAction SilentlyContinue
New-NetFirewallRule -DisplayName $FwRule -Direction Inbound -Action Allow -Protocol TCP -LocalPort $Port -Profile Any -Enabled True | Out-Null

Remove-NetFirewallRule -DisplayName $IcmpRule -ErrorAction SilentlyContinue
New-NetFirewallRule -DisplayName $IcmpRule -Direction Inbound -Action Allow -Protocol ICMPv4 -IcmpType 8 -Profile Any -Enabled True | Out-Null

# ── Tắt Sleep & Monitor Timeout (chống màn hình đen GDI) ─────────────────
try {
    & powercfg.exe /change monitor-timeout-ac 0
    & powercfg.exe /change monitor-timeout-dc 0
    & powercfg.exe /change standby-timeout-ac 0
    & powercfg.exe /change standby-timeout-dc 0
} catch { }

# ── Dọn Scheduled Task cũ (nếu nâng cấp từ bản Task Scheduler) ──────────
Unregister-ScheduledTask -TaskName $TaskName -Confirm:$false -ErrorAction SilentlyContinue

# ── Đăng ký Windows Service (LocalSystem → tự động chạy vào Console Session với quyền SYSTEM) ─
$exePath = Join-Path $InstallDir $Exe
$logPath = Join-Path $DataDir 'agent.log'
$binPath = "`"$exePath`" --service --log `"$logPath`""
if (Get-Service -Name $TaskName -ErrorAction SilentlyContinue) {
    & sc.exe delete $TaskName | Out-Null
    Start-Sleep -Milliseconds 500
}
New-Service -Name $TaskName `
    -BinaryPathName $binPath `
    -DisplayName 'KZTEK WinAgent Remote Control' `
    -StartupType Automatic `
    -Description 'Dich vu dieu khien tu xa man hinh Windows (quyen SYSTEM, ho tro UAC & Lock Screen).' | Out-Null
& sc.exe failure $TaskName reset= 86400 actions= restart/5000/restart/5000/restart/5000 | Out-Null

# ── AutoLogon (tuỳ chọn) ─────────────────────────────────────────────────
if (-not [string]::IsNullOrWhiteSpace($AutoLogonUser)) {
    $wl      = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon'
    $wlCur   = Get-ItemProperty -Path $wl -ErrorAction SilentlyContinue
    $curUser = [string]$wlCur.DefaultUserName
    $curLeaf = ($curUser -split '\\')[-1]
    $newLeaf = ($AutoLogonUser -split '\\')[-1]
    if ($wlCur.AutoAdminLogon -eq '1' -and $curLeaf -and $curLeaf -ine $newLeaf) {
        Write-Host "  [AutoLogon] Máy đã tự đăng nhập bằng '$curUser' → giữ nguyên."
    } else {
        New-ItemProperty -Path $wl -Name 'AutoAdminLogon'  -Value '1'               -PropertyType String -Force | Out-Null
        New-ItemProperty -Path $wl -Name 'DefaultUserName' -Value $AutoLogonUser     -PropertyType String -Force | Out-Null
        New-ItemProperty -Path $wl -Name 'DefaultPassword' -Value $AutoLogonPassword -PropertyType String -Force | Out-Null
        Write-Host "  [AutoLogon] Đã bật tự đăng nhập Windows cho '$AutoLogonUser'."
    }
}

if ($StartImmediately) {
    Start-Service -Name $TaskName -ErrorAction Stop
}

Write-Host ''
Write-Host 'Đã cài WinAgent Windows Service (LocalSystem) thành công.' -ForegroundColor Green
Write-Host "  Thư mục     : $InstallDir"
Write-Host "  Cổng        : $Port (TCP)"
Write-Host "  FPS / JPEG  : $TargetFps FPS / Quality $JpegQuality"
Write-Host "  Token       : $($rc.Token)    <- nhập vào CCU khi thêm máy"
Write-Host "  Log         : $logPath"
Write-Host "  TLS cert    : $dataCertPath"
Write-Host "  Chạy        : Scheduled Task '$TaskName' ($runAs, Highest)"
