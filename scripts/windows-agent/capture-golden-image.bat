@echo off
setlocal enabledelayedexpansion

REM ================================================================
REM  KZTEK WINPE GOLDEN IMAGE CAPTURE TOOL
REM  Chay trong moi truong WinPE (Boot USB cai Windows -> Nhan Shift+F10)
REM ================================================================

title KZTEK Golden Image Capture Tool
color 1F

echo.
echo ================================================================
echo    KZTEK GOLDEN IMAGE CAPTURE TOOL (DISM EXTREME COMPRESSION)
echo ================================================================
echo.

REM 1. Tim phan vung chua Windows (khong phai o X: WinPE)
set "WINDRV="
for %%d in (C D E F G H I J K L M N O P Q R S T U V W Y Z) do (
    if exist "%%d:\Windows\System32\ntoskrnl.exe" (
        set "WINDRV=%%d:"
        echo [INFO] Tim thay he dieu hanh Windows tai: !WINDRV!\
        goto :FoundWin
    )
)

:FoundWin
if "%WINDRV%"=="" (
    echo [ERROR] Khong tim thay phan vung Windows tren bat ky o dia nao!
    echo Vui long kiem tra lai o cung.
    pause
    exit /b 1
)

REM 2. Xac dinh o luu file Image (Mac dinh la o chua script nay)
set "CURRDRV=%~d0"
echo [INFO] Thu muc luu Image hien tai: %CURRDRV%\
echo.
echo Chon dinh dang nen cho Golden Image:
echo   [1] NEN SIEU NHO - Dinh dang ESD (Compress: recovery) -> Khuyen dung!
echo       Dung luong file: ~5.5 GB - 6.5 GB (Nho nhat, vua moi USB)
echo       Thoi gian nen: ~10 - 15 phut.
echo.
echo   [2] NEN CHUAN - Dinh dang WIM (Compress: max)
echo       Dung luong file: ~7.5 GB - 8.5 GB
echo       Thoi gian nen: ~5 - 8 phut.
echo.
set /p "CHOICE=Nhap lua chon cua ban (1 hoac 2) [Mac dinh: 1]: "
if "%CHOICE%"=="" set "CHOICE=1"

if "%CHOICE%"=="1" (
    set "OUTFILE=%CURRDRV%\install.esd"
    set "COMPRESS_TYPE=recovery"
    echo.
    echo [ACTION] Bat dau chup va nen sang ESD (Sieu nho)...
) else (
    set "OUTFILE=%CURRDRV%\install.wim"
    set "COMPRESS_TYPE=max"
    echo.
    echo [ACTION] Bat dau chup va nen sang WIM (Chuan)...
)

echo [RUN] dism /Capture-Image /ImageFile:"%OUTFILE%" /CaptureDir:%WINDRV%\ /Name:"KZTEK-Win10-ZeroTouch" /Description:"KZTEK Golden Image" /Compress:%COMPRESS_TYPE% /CheckIntegrity /Verify
echo.
echo Qua trinh co the mat tu 5 den 15 phut tuy vao toc do o dia. Vui long doi...
echo.

dism /Capture-Image /ImageFile:"%OUTFILE%" /CaptureDir:%WINDRV%\ /Name:"KZTEK-Win10-ZeroTouch" /Description:"KZTEK Golden Image" /Compress:%COMPRESS_TYPE% /CheckIntegrity /Verify

if %ERRORLEVEL% equ 0 (
    echo.
    echo ================================================================
    echo [SUCCESS] DA CHUP THANH CONG GOLDEN IMAGE!
    echo File luu tai: %OUTFILE%
    echo ================================================================
    echo.
    echo Ban co the:
    echo 1. Chep file %OUTFILE% vao thu muc sources\ tren USB cai Windows.
    echo 2. Hoac dung script build-golden-iso.ps1 de dong thanh file .ISO hoan chinh.
) else (
    echo.
    echo [ERROR] Qua trinh chup Image that bai voi ma loi: %ERRORLEVEL%
)

pause
