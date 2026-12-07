@echo off
REM KZTEK - Chep bo tu dong cau hinh vao USB cai Windows.
REM Cach dung:  prepare-usb.bat E:      (E: la o USB cai Windows da tao san)

if "%~1"=="" (
    echo Cach dung: %~nx0 ^<o USB, vi du E:^>
    exit /b 1
)
set "USB=%~1"
if not exist "%USB%\sources\" (
    echo [ERROR] %USB% khong phai USB cai Windows ^(khong thay thu muc sources^).
    exit /b 1
)
set "DST=%USB%\sources\$OEM$\$$\Setup\Scripts"
if not exist "%DST%" mkdir "%DST%"

copy /y "%~dp0autounattend.xml"           "%USB%\" >nul || goto fail
copy /y "%~dp0SetupComplete.cmd"          "%DST%\" >nul || goto fail
copy /y "%~dp0bootstrap-windows-ssh.ps1"  "%DST%\" >nul || goto fail
copy /y "%~dp0OpenSSH-Win64.zip"          "%DST%\" >nul || goto fail
if exist "%~dp0capture-golden-image.bat" (
    copy /y "%~dp0capture-golden-image.bat" "%USB%\" >nul
    copy /y "%~dp0capture-golden-image.bat" "%USB%\sources\" >nul
)
if exist "%~dp0prepare-golden-image.ps1" (
    copy /y "%~dp0prepare-golden-image.ps1" "%DST%\" >nul
)

echo [OK] Da chep autounattend.xml, capture-golden-image.bat va cac script vao %USB%
exit /b 0

:fail
echo [ERROR] Chep file that bai.
exit /b 1
