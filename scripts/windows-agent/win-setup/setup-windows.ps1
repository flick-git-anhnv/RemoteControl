<#
.SYNOPSIS
    KZTEK - Cài đặt đầy đủ Remote cho một máy Windows 10 x64 ĐÃ CÀI SẴN, chạy 1 lần tại máy đích.

.DESCRIPTION
    Gọi qua run.bat (Run as administrator). Đọc config.ini cạnh script rồi làm tuần tự:
      1. Kiểm tra Windows 10+ x64 và quyền Administrator.
      2. bootstrap-windows-ssh.ps1: tạo tài khoản SSH, bật OpenSSH Server (offline từ OpenSSH-Win64.zip),
         mở Firewall (ping, SSH, WinAgent), tắt Sleep.
      3. WinAgent\install-win-agent.ps1: cài WinAgent, sinh token, đăng ký Scheduled Task và chạy ngay.
      4. Kiểm tra 2 cổng đã lắng nghe, ghi ket-qua.txt (IP + user, KHÔNG có token).
    Log đầy đủ: setup.log cạnh script (có chứa mật khẩu SSH và token — chỉ gửi cho kỹ thuật).
    Chạy lại nhiều lần an toàn: token và chứng chỉ TLS của WinAgent được giữ nguyên.
#>
[CmdletBinding()]
param(
    [string] $ConfigPath = (Join-Path $PSScriptRoot 'config.ini')
)

$ErrorActionPreference = 'Stop'
try { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8 } catch { }

# Log cạnh script; USB chống ghi thì chuyển sang %TEMP%.
$logPath = Join-Path $PSScriptRoot 'setup.log'
try { Start-Transcript -Path $logPath -Append | Out-Null }
catch {
    $logPath = Join-Path $env:TEMP 'kztek-setup.log'
    try { Start-Transcript -Path $logPath -Append | Out-Null } catch { }
}

function Read-Ini([string] $path) {
    $map = @{}
    foreach ($line in Get-Content -LiteralPath $path -Encoding UTF8) {
        $t = $line.Trim()
        if ($t -eq '' -or $t.StartsWith(';') -or $t.StartsWith('#')) { continue }
        $i = $t.IndexOf('=')
        if ($i -lt 1) { continue }
        $map[$t.Substring(0, $i).Trim()] = $t.Substring($i + 1).Trim()
    }
    return $map
}

function Get-Cfg($map, [string] $key, [string] $default) {
    if ($map.ContainsKey($key) -and $map[$key] -ne '') { return $map[$key] }
    return $default
}

function Test-Listening([int] $port, [int] $timeoutSec) {
    $deadline = (Get-Date).AddSeconds($timeoutSec)
    do {
        if (Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue) { return $true }
        Start-Sleep -Seconds 1
    } while ((Get-Date) -lt $deadline)
    return $false
}

$ok = $false
try {
    Write-Host "==== KZTEK WINDOWS REMOTE SETUP  $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss') ====" -ForegroundColor Cyan

    # ── 1. Điều kiện ────────────────────────────────────────────────────────
    $identity  = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = New-Object Security.Principal.WindowsPrincipal($identity)
    if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        throw 'Cần chạy với quyền Administrator (chuột phải run.bat → Run as administrator).'
    }
    $osVer = [Environment]::OSVersion.Version
    if ($osVer.Major -lt 10) { throw "Chỉ hỗ trợ Windows 10 trở lên (máy này: $osVer)." }
    if ($env:PROCESSOR_ARCHITECTURE -ne 'AMD64') {
        throw "Chỉ hỗ trợ Windows 64-bit x64 (máy này: $($env:PROCESSOR_ARCHITECTURE))."
    }

    $bootstrap = Join-Path $PSScriptRoot 'bootstrap-windows-ssh.ps1'
    $installer = Join-Path $PSScriptRoot 'WinAgent\install-win-agent.ps1'
    foreach ($f in @($ConfigPath, $bootstrap, $installer)) {
        if (-not (Test-Path -LiteralPath $f)) { throw "Thiếu file trong gói cài: $f" }
    }

    # ── 2. Cấu hình ─────────────────────────────────────────────────────────
    $ini         = Read-Ini $ConfigPath
    $sshUser     = Get-Cfg $ini 'SshUser' 'kztek'
    $sshPassword = Get-Cfg $ini 'SshPassword' ''
    $sshPort     = [int](Get-Cfg $ini 'SshPort' '22')
    $agentPort   = [int](Get-Cfg $ini 'AgentPort' '17600')
    $token       = Get-Cfg $ini 'Token' ''
    $allowedIps  = @((Get-Cfg $ini 'AllowedClientIPs' '0.0.0.0/0').Split(',') | ForEach-Object { $_.Trim() } | Where-Object { $_ })
    $allUsers    = (Get-Cfg $ini 'AgentForAllUsers' '1') -eq '1'
    $autoLogon   = (Get-Cfg $ini 'AutoLogon' '0') -eq '1'
    $targetFps   = [int](Get-Cfg $ini 'TargetFps' '30')
    $jpegQuality = [int](Get-Cfg $ini 'JpegQuality' '70')
    if ($sshPassword -eq '') { throw 'config.ini: SshPassword đang trống.' }

    # User đang ngồi ở Desktop (agent sẽ chạy trong phiên của user này).
    $desktopUser = ''
    try { $desktopUser = [string](Get-CimInstance -ClassName Win32_ComputerSystem).UserName } catch { }
    $desktopLeaf = ($desktopUser -split '\\')[-1]
    $sshIsDesktopUser = ($desktopLeaf -ne '' -and $desktopLeaf -ieq $sshUser)
    Write-Host "User Desktop hiện tại: '$desktopUser' | User SSH: '$sshUser'"

    # Bật AutoLogon khi config yêu cầu, hoặc khi user SSH chính là user Desktop đang tự đăng nhập
    # (bootstrap đặt lại mật khẩu user đó → phải cập nhật mật khẩu AutoLogon kẻo máy kẹt ở màn hình đăng nhập).
    $winlogon = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon'
    $autoNow  = (Get-ItemProperty -Path $winlogon -ErrorAction SilentlyContinue).AutoAdminLogon -eq '1'
    # Nếu máy ĐÃ tự đăng nhập bằng một user khác thì giữ nguyên, không ghi đè (agent chạy cho mọi user nên vẫn lên).
    $autoUserNow  = [string](Get-ItemProperty -Path $winlogon -ErrorAction SilentlyContinue).DefaultUserName
    $otherAutoNow = $autoNow -and $autoUserNow -and (($autoUserNow -split '\\')[-1] -ine $sshUser)
    $setAutoLogon = ($autoLogon -and -not $otherAutoNow) -or ($sshIsDesktopUser -and $autoNow)

    # ── 3. SSH + Firewall + tài khoản ───────────────────────────────────────
    $bootArgs = @{
        SshPort         = $sshPort
        AgentPort       = $agentPort
        EnsureAdminUser = $sshUser
        AdminPassword   = $sshPassword
        AutoLogonUser   = $(if ($setAutoLogon) { $sshUser } else { '' })
        AutoLogonPassword = $sshPassword
    }
    & $bootstrap @bootArgs

    # Tài khoản SSH tạo thêm chỉ để CCU dùng → ẩn khỏi màn hình đăng nhập (máy vẫn hiện đúng 1 user như cũ).
    if (-not $sshIsDesktopUser -and -not $setAutoLogon) {
        $hidePath = Join-Path $winlogon 'SpecialAccounts\UserList'
        if (-not (Test-Path $hidePath)) { New-Item -Path $hidePath -Force | Out-Null }
        New-ItemProperty -Path $hidePath -Name $sshUser -Value 0 -PropertyType DWord -Force | Out-Null
        Write-Host "Đã ẩn tài khoản '$sshUser' khỏi màn hình đăng nhập."
    }

    # ── 4. WinAgent ─────────────────────────────────────────────────────────
    $instArgs = @{
        Port             = $agentPort
        AllowedClientIPs = $allowedIps
        Token            = $token
        TargetFps        = $targetFps
        JpegQuality      = $jpegQuality
        AllUsers         = $allUsers
    }
    & $installer @instArgs

    # ── 5. Kiểm tra ─────────────────────────────────────────────────────────
    Write-Host ''
    Write-Host 'Đang kiểm tra các cổng...' -ForegroundColor Yellow
    $sshOk   = Test-Listening $sshPort 15
    $agentOk = Test-Listening $agentPort 40

    $ips = @(Get-NetIPAddress -AddressFamily IPv4 -ErrorAction SilentlyContinue |
        Where-Object { $_.IPAddress -ne '127.0.0.1' -and $_.IPAddress -notlike '169.254.*' } |
        Select-Object -ExpandProperty IPAddress)

    $result = @(
        "KZTEK WINDOWS REMOTE SETUP - $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')",
        "Ten may      : $env:COMPUTERNAME",
        "IPv4         : $($ips -join ', ')",
        "SSH          : cong $sshPort - $(if ($sshOk) { 'OK' } else { 'CHUA CHAY' })",
        "WinAgent     : cong $agentPort - $(if ($agentOk) { 'OK' } else { 'CHUA CHAY' })",
        "User SSH     : $sshUser",
        "User Desktop : $desktopUser",
        "Tren CCU     : Quet mang -> chon may -> nhap user/mat khau SSH -> 'Lay token cua may dich' -> Ket noi"
    )
    try { [IO.File]::WriteAllLines((Join-Path $PSScriptRoot 'ket-qua.txt'), $result) } catch { }
    Write-Host ''
    $result | ForEach-Object { Write-Host $_ }

    if (-not $sshOk)   { throw "OpenSSH Server chưa lắng nghe cổng $sshPort." }
    if (-not $agentOk) {
        throw "WinAgent chưa lắng nghe cổng $agentPort. Xem C:\ProgramData\KztekWinAgent\agent.log (cần có user đang đăng nhập Desktop)."
    }
    $ok = $true
}
catch {
    Write-Host ''
    Write-Host "LỖI: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host $_.ScriptStackTrace -ForegroundColor DarkGray
}
finally {
    Write-Host "Log: $logPath"
    try { Stop-Transcript | Out-Null } catch { }
}

if ($ok) { exit 0 } else { exit 1 }
