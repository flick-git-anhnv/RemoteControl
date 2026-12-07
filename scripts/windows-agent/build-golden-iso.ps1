<#
.SYNOPSIS
    KZTEK Golden Image ISO Builder.
    Đóng gói thư mục cài đặt Windows (chứa install.esd hoặc install.wim đã nén) thành file .ISO bootable (UEFI + BIOS).

.DESCRIPTION
    Hỗ trợ 2 phương pháp:
    1. oscdimg.exe (Chuẩn Microsoft, nếu có sẵn trong máy hoặc Windows ADK).
    2. PowerShell IMAPI2FS (Sử dụng trực tiếp COM Object tích hợp sẵn trong mọi bản Windows, không cần cài thêm tool).
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$SourcePath,        # Đường dẫn thư mục bộ cài Windows (chứa boot, sources, efi, autounattend.xml...)

    [Parameter(Mandatory = $false)]
    [string]$OutputPath = "KZTEK_Windows10_ZeroTouch.iso", # Tên file ISO đầu ra

    [string]$IsoLabel   = "KZTEK_WIN10",
    [string]$OscdimgExe = ""    # Đường dẫn oscdimg.exe nếu có
)

$ErrorActionPreference = 'Stop'
try { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8 } catch { }

Write-Host "================================================================" -ForegroundColor Cyan
Write-Host "   KZTEK GOLDEN IMAGE ISO BUILDER (UEFI + BIOS BOOTABLE)        " -ForegroundColor Cyan
Write-Host "================================================================" -ForegroundColor Cyan

if (-not (Test-Path $SourcePath)) {
    Write-Error "Không tìm thấy thư mục nguồn: $SourcePath"
    exit 1
}

$SourcePath = (Resolve-Path $SourcePath).Path
$OutputDir = Split-Path -Parent (Resolve-Path -Path $OutputPath -ErrorAction SilentlyContinue)
if ([string]::IsNullOrWhiteSpace($OutputDir)) { $OutputDir = (Get-Location).Path }
$FullIsoPath = Join-Path $OutputDir (Split-Path -Leaf $OutputPath)

Write-Host "[INFO] Thư mục nguồn : $SourcePath" -ForegroundColor Yellow
Write-Host "[INFO] File ISO đầu ra: $FullIsoPath" -ForegroundColor Yellow
Write-Host "[INFO] Nhãn đĩa ISO  : $IsoLabel" -ForegroundColor Yellow

# Kiểm tra các file boot tối thiểu
$etfsboot = Join-Path $SourcePath "boot\etfsboot.com"
$efisys   = Join-Path $SourcePath "efi\microsoft\boot\efisys.bin"

# ── Cách 1: Sử dụng oscdimg nếu có ───────────────────────────────────────────
$oscdimgCmd = $null
if (-not [string]::IsNullOrWhiteSpace($OscdimgExe) -and (Test-Path $OscdimgExe)) {
    $oscdimgCmd = $OscdimgExe
} else {
    $found = Get-Command "oscdimg.exe" -ErrorAction SilentlyContinue
    if ($found) { $oscdimgCmd = $found.Source }
}

if ($oscdimgCmd) {
    Write-Host "[METHOD] Đang tạo ISO bằng công cụ chuẩn oscdimg.exe..." -ForegroundColor Green
    # oscdimg cú pháp hỗ trợ dual boot BIOS + UEFI
    $bootArg = ""
    if ((Test-Path $etfsboot) -and (Test-Path $efisys)) {
        $bootArg = "-b`"$etfsboot`" -pEF -e -b`"$efisys`" -u1 -udfver102"
    }
    
    $args = "-m -o -u2 -udfver102 -l`"$IsoLabel`" -bootdata:2#p0,e,b`"$etfsboot`"#pEF,e,b`"$efisys`" `"$SourcePath`" `"$FullIsoPath`""
    Write-Host "  -> Đang thực thi: oscdimg $args" -ForegroundColor DarkGray
    Start-Process -FilePath $oscdimgCmd -ArgumentList $args -Wait -NoNewWindow
}
else {
    # ── Cách 2: Sử dụng Windows COM Object IMAPI2FS (Native 100%) ──────────────
    Write-Host "[METHOD] Đang tạo ISO bằng Windows Native IMAPI2FS..." -ForegroundColor Green
    
    $fsi = New-Object -ComObject IMAPI2FS.MsftFileSystemImage
    $fsi.FileSystemsToCreate = 7 # ISO9660 + Joliet + UDF
    $fsi.VolumeName = $IsoLabel
    
    # Thiết lập Boot Options (BIOS)
    if (Test-Path $etfsboot) {
        Write-Host "  -> Tích hợp BIOS Bootloader (etfsboot.com)..." -ForegroundColor DarkGray
        $bootStream = [System.IO.File]::OpenRead($etfsboot)
        $comStream = New-Object -ComObject ADODB.Stream
        $comStream.Type = 1 # adTypeBinary
        $comStream.Open()
        $buffer = New-Object byte[] 4096
        while (($read = $bootStream.Read($buffer, 0, $buffer.Length)) -gt 0) {
            $comStream.Write([byte[]]($buffer[0..($read - 1)]))
        }
        $bootStream.Close()
        $comStream.Position = 0
        
        $bootOptions = New-Object -ComObject IMAPI2FS.BootOptions
        $bootOptions.AssignBootImage($comStream)
        $bootOptions.PlatformId = 0 # x86 / BIOS
        $bootOptions.Emulation = 0  # No Emulation
        $fsi.BootImageOptions = $bootOptions
    }
    
    Write-Host "  -> Đang nạp cấu trúc thư mục vào bộ tạo ảnh đĩa..." -ForegroundColor DarkGray
    $fsi.Root.AddTree($SourcePath, $false)
    
    Write-Host "  -> Đang kết xuất và ghi ra file ISO (có thể mất vài phút)..." -ForegroundColor Yellow
    $resultImage = $fsi.CreateResultImage()
    $isoStream = $resultImage.ImageStream
    
    $targetFile = [System.IO.File]::Create($FullIsoPath)
    $bufferSize = 1024 * 1024 # 1MB chunks
    $readBuffer = New-Object byte[] $bufferSize
    
    # Đọc stream COM sang File Stream
    $marshalType = [System.Runtime.InteropServices.Marshal]
    $streamType = [System.Runtime.InteropServices.ComTypes.IStream]
    $comIStream = [System.Runtime.InteropServices.Marshal]::GetObjectForIUnknown(
        $marshalType::GetIUnknownForObject($isoStream)
    ) -as $streamType
    
    $bytesReadPtr = $marshalType::AllocHGlobal(4)
    try {
        do {
            $comIStream.Read($readBuffer, $bufferSize, $bytesReadPtr)
            $bytesRead = $marshalType::ReadInt32($bytesReadPtr)
            if ($bytesRead -gt 0) {
                $targetFile.Write($readBuffer, 0, $bytesRead)
            }
        } while ($bytesRead -gt 0)
    }
    finally {
        $marshalType::FreeHGlobal($bytesReadPtr)
        $targetFile.Close()
    }
}

if (Test-Path $FullIsoPath) {
    $fileInfo = Get-Item $FullIsoPath
    $sizeGb = [math]::Round($fileInfo.Length / 1GB, 2)
    $sizeMb = [math]::Round($fileInfo.Length / 1MB, 2)
    
    Write-Host ""
    Write-Host "================================================================" -ForegroundColor Green
    Write-Host " [SUCCESS] ĐÃ TẠO THÀNH CÔNG FILE ISO GOLDEN IMAGE!" -ForegroundColor Green
    Write-Host " Đường dẫn file : $FullIsoPath" -ForegroundColor Green
    Write-Host " Kích thước ISO : $sizeGb GB ($sizeMb MB)" -ForegroundColor Yellow
    Write-Host "================================================================" -ForegroundColor Green
} else {
    Write-Error "Không thể tạo file ISO."
    exit 1
}
