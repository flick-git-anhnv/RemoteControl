<#
.SYNOPSIS
    KZTEK Golden Image Preparation & Extreme Size Optimization Script.
    Tối ưu hóa dung lượng ổ C xuống mức nhỏ nhất và triệt tiêu 100% rủi ro trước khi Sysprep.

.DESCRIPTION
    Script thực hiện:
    1. Gỡ bỏ Bloatware AppX (loại bỏ nguy cơ lỗi Sysprep 0x80073cf2).
    2. Tối ưu dung lượng:
       - Tắt Hibernate (xóa hiberfil.sys, giảm 4-8 GB).
       - Dọn dẹp kho linh kiện WinSxS (/StartComponentCleanup /ResetBase, giảm 3-5 GB).
       - Dọn sạch SoftwareDistribution, Temp, Crash Dumps, Recycle Bin.
    3. Khử sạch rủi ro nhân bản:
       - Xóa SSH Host Keys (C:\ProgramData\ssh\ssh_host_*) để máy mới tự sinh key riêng.
       - Xóa chứng chỉ TLS WinAgent (agent-tls.pfx, tránh lỗi G028).
       - Reset card mạng về DHCP.
       - Xóa sạch nhật ký sự kiện Windows Event Logs.
    4. Cấu hình Unattend cho OOBE và kích hoạt Sysprep Generalize & Shutdown.
#>
[CmdletBinding()]
param(
    [switch]$SkipSysprep = $false, # Nếu chỉ muốn dọn dẹp dung lượng mà chưa muốn tắt máy
    [string]$AdminUser   = "kztek",
    [string]$AdminPass   = "123456"
)

$ErrorActionPreference = 'Continue'
try { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8 } catch { }

# 1. Kiểm tra quyền Administrator
$identity  = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = New-Object Security.Principal.WindowsPrincipal($identity)
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Write-Error "Script bắt buộc phải chạy với quyền Administrator."
    exit 1
}

Write-Host "================================================================" -ForegroundColor Cyan
Write-Host "   KZTEK GOLDEN IMAGE PREPARATION & SIZE OPTIMIZATION           " -ForegroundColor Cyan
Write-Host "================================================================" -ForegroundColor Cyan

# ── Bước 1: Gỡ bỏ Bloatware AppX (Chống lỗi Sysprep 0x80073cf2) ───────────────
Write-Host "[1/6] Gỡ bỏ các ứng dụng rác AppX & deprovisioning..." -ForegroundColor Yellow
$appsToKeep = "WindowsStore|DesktopAppInstaller|Microsoft.NET|Terminal"
try {
    Get-AppxPackage -AllUsers | Where-Object { 
        $_.NonRemovable -ne $true -and $_.Name -notmatch $appsToKeep 
    } | ForEach-Object {
        Write-Host "  -> Đang gỡ bỏ: $($_.Name)" -ForegroundColor DarkGray
        Remove-AppxPackage -Package $_.PackageFullName -AllUsers -ErrorAction SilentlyContinue
    }

    Get-AppxProvisionedPackage -Online | Where-Object { 
        $_.DisplayName -notmatch $appsToKeep 
    } | ForEach-Object {
        Remove-AppxProvisionedPackage -PackageName $_.PackageName -Online -ErrorAction SilentlyContinue
    }
    Write-Host "  -> Đã gỡ bỏ sạch sẽ AppX rác, bảo vệ an toàn cho Sysprep." -ForegroundColor Green
} catch {
    Write-Host "  -> Cảnh báo khi dọn AppX: $($_.Exception.Message)" -ForegroundColor DarkYellow
}

# ── Bước 2: Tối ưu dung lượng cực đại (Xóa Hiberfil, Dọn WinSxS) ──────────────
Write-Host "[2/6] Tối ưu hóa dung lượng ổ C xuống mức nhỏ nhất..." -ForegroundColor Yellow

# Tắt ngủ đông (Hibernate) -> Xóa ngay file hiberfil.sys (4GB - 8GB)
Write-Host "  -> Tắt tính năng Hibernate..." -ForegroundColor DarkGray
& powercfg.exe -h off 2>&1 | Out-Null

# Dọn dẹp kho linh kiện WinSxS (Loại bỏ các bản cập nhật cũ không cần thiết)
Write-Host "  -> Nén và dọn dẹp kho linh kiện WinSxS (StartComponentCleanup)..." -ForegroundColor DarkGray
& Dism.exe /Online /Cleanup-Image /StartComponentCleanup /ResetBase 2>&1 | Out-Null

# Xóa cache Windows Update Download
Write-Host "  -> Dọn dẹp thư mục tải về của Windows Update..." -ForegroundColor DarkGray
Stop-Service -Name wuauserv -Force -ErrorAction SilentlyContinue
$softDistDir = "$env:SystemRoot\SoftwareDistribution\Download"
if (Test-Path $softDistDir) {
    Remove-Item -Path "$softDistDir\*" -Recurse -Force -ErrorAction SilentlyContinue
}
Start-Service -Name wuauserv -ErrorAction SilentlyContinue

# Dọn Temp toàn hệ thống
Write-Host "  -> Xóa sạch các thư mục Temp và Crash Dumps..." -ForegroundColor DarkGray
$tempDirs = @(
    "$env:SystemRoot\Temp\*",
    "$env:TEMP\*",
    "$env:SystemDrive\Users\*\AppData\Local\Temp\*"
)
foreach ($pattern in $tempDirs) {
    Remove-Item -Path $pattern -Recurse -Force -ErrorAction SilentlyContinue
}

# Dọn Recycle Bin
Clear-RecycleBin -Force -ErrorAction SilentlyContinue
Write-Host "  -> Hoàn thành tối ưu dung lượng ổ C." -ForegroundColor Green

# ── Bước 3: Triệt tiêu các rủi ro nhân bản (SSH Keys, TLS Cert, Network) ──────
Write-Host "[3/6] Triệt tiêu các dữ liệu đặc thù phần cứng & bảo mật..." -ForegroundColor Yellow

# Xóa SSH Host Keys (để sshd tự sinh cặp khóa mới riêng biệt cho từng máy khi boot)
$sshDataDir = "$env:ProgramData\ssh"
if (Test-Path $sshDataDir) {
    Write-Host "  -> Xóa SSH Host Keys cũ..." -ForegroundColor DarkGray
    Get-ChildItem -Path $sshDataDir -Filter "ssh_host_*_key*" | Remove-Item -Force -ErrorAction SilentlyContinue
}

# Xóa chứng chỉ TLS của WinAgent (tránh lỗi G028 trùng vân tay TLS)
$agentPfxList = @(
    "C:\opt\kztek\win-agent\agent-tls.pfx",
    "C:\ProgramData\KztekWinAgent\agent-tls.pfx",
    "C:\Program Files\KztekWinAgent\agent-tls.pfx",
    "C:\Program Files\Kztek\WinAgent\agent-tls.pfx"
)
foreach ($pfx in $agentPfxList) {
    if (Test-Path $pfx) {
        Write-Host "  -> Xóa chứng chỉ TLS Agent: $pfx" -ForegroundColor DarkGray
        Remove-Item -Path $pfx -Force -ErrorAction SilentlyContinue
    }
}

# Reset cấu hình mạng về DHCP
Write-Host "  -> Đưa toàn bộ card mạng về chế độ DHCP..." -ForegroundColor DarkGray
try {
    Get-NetIPInterface -AddressFamily IPv4 -ErrorAction SilentlyContinue | Where-Object { $_.Dhcp -ne 'Enabled' } | Set-NetIPInterface -Dhcp Enabled -ErrorAction SilentlyContinue
    Get-DnsClientServerAddress -AddressFamily IPv4 -ErrorAction SilentlyContinue | Set-DnsClientServerAddress -ResetServerAddresses -ErrorAction SilentlyContinue
} catch { }

# Xóa sạch Event Logs
Write-Host "  -> Xóa sạch nhật ký sự kiện Windows Event Logs..." -ForegroundColor DarkGray
try {
    wevtutil.exe el | ForEach-Object { wevtutil.exe cl "$_" 2>&1 | Out-Null }
} catch { }

Write-Host "  -> Hệ thống đã hoàn toàn sẵn sàng cho Generalization." -ForegroundColor Green

# ── Bước 4: Tạo file unattend cho Sysprep (Tự động OOBE cho máy đích) ──────────
Write-Host "[4/6] Tạo cấu hình Sysprep Unattend tự động..." -ForegroundColor Yellow
$sysprepDir = "$env:SystemRoot\System32\Sysprep"
$unattendPath = "$sysprepDir\unattend.xml"

$unattendContent = @"
<?xml version="1.0" encoding="utf-8"?>
<unattend xmlns="urn:schemas-microsoft-com:unattend">
    <settings pass="specialize">
        <component name="Microsoft-Windows-Shell-Setup" processorArchitecture="amd64" publicKeyToken="31bf3856ad364e35" language="neutral" versionScope="nonSxS">
            <ComputerName>*</ComputerName>
        </component>
        <component name="Microsoft-Windows-Security-Licensing-SLC" processorArchitecture="amd64" publicKeyToken="31bf3856ad364e35" language="neutral" versionScope="nonSxS">
            <SkipRearm>1</SkipRearm>
        </component>
    </settings>
    <settings pass="oobeSystem">
        <component name="Microsoft-Windows-Shell-Setup" processorArchitecture="amd64" publicKeyToken="31bf3856ad364e35" language="neutral" versionScope="nonSxS">
            <OOBE>
                <HideEULAPage>true</HideEULAPage>
                <HideOEMRegistrationScreen>true</HideOEMRegistrationScreen>
                <HideOnlineAccountScreens>true</HideOnlineAccountScreens>
                <HideWirelessSetupInOOBE>true</HideWirelessSetupInOOBE>
                <ProtectYourPC>3</ProtectYourPC>
                <SkipUserOOBE>true</SkipUserOOBE>
                <SkipMachineOOBE>true</SkipMachineOOBE>
            </OOBE>
            <UserAccounts>
                <LocalAccounts>
                    <LocalAccount>
                        <Name>$AdminUser</Name>
                        <Group>Administrators</Group>
                        <Password>
                            <Value>$AdminPass</Value>
                            <PlainText>true</PlainText>
                        </Password>
                    </LocalAccount>
                </LocalAccounts>
            </UserAccounts>
            <AutoLogon>
                <Password>
                    <Value>$AdminPass</Value>
                    <PlainText>true</PlainText>
                </Password>
                <Enabled>true</Enabled>
                <Username>$AdminUser</Username>
                <LogonCount>9999999</LogonCount>
            </AutoLogon>
            <FirstLogonCommands>
                <SynchronousCommand>
                    <Order>1</Order>
                    <CommandLine>cmd.exe /c if exist C:\Windows\Setup\Scripts\SetupComplete.cmd call C:\Windows\Setup\Scripts\SetupComplete.cmd</CommandLine>
                    <Description>Run KZTEK SetupComplete</Description>
                </SynchronousCommand>
            </FirstLogonCommands>
        </component>
    </settings>
</unattend>
"@

[System.IO.File]::WriteAllText($unattendPath, $unattendContent.Trim(), (New-Object System.Text.UTF8Encoding($false)))
Write-Host "  -> Đã tạo: $unattendPath" -ForegroundColor Green

# ── Bước 5: Thực thi Sysprep ──────────────────────────────────────────────────
if ($SkipSysprep) {
    Write-Host "[5/6] Bỏ qua bước Sysprep theo tham số -SkipSysprep." -ForegroundColor Cyan
    Write-Host "[6/6] HOÀN TẤT DỌN DẸP! Bạn có thể kiểm tra dung lượng ổ C." -ForegroundColor Green
    return
}

Write-Host "[5/6] ĐANG CHẠY SYSPREP (Generalize & Shutdown)..." -ForegroundColor Yellow
Write-Host "  -> Máy tính sẽ tự động tắt nguồn sau khi hoàn tất trong 1-3 phút." -ForegroundColor Cyan
Write-Host "  -> Sau khi máy tắt, hãy cắm USB và boot vào WinPE để chụp Image." -ForegroundColor Cyan

$sysprepExe = "$sysprepDir\sysprep.exe"
& $sysprepExe /generalize /oobe /shutdown /unattend:"$unattendPath"

Write-Host "[6/6] Đã gửi lệnh Sysprep thành công. Đang chờ máy tắt..." -ForegroundColor Green
