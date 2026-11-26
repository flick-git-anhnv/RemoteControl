@echo off
setlocal
REM KZTEK - Dong goi bo cai 1 lan cho may Windows da cai san: publish\KztekWinSetup\
REM Chay tren may dev (can dotnet SDK). Chep ca thu muc KztekWinSetup vao USB, tren may dich chay run.bat.

cd /d "%~dp0..\..\.."
set "PUB=IPGS.RemoteControl.WinAgent\publish\win-x64-sc"
set "SRC=scripts\windows-agent"
set "OUT=publish\KztekWinSetup"

dotnet publish IPGS.RemoteControl.WinAgent -c Release -r win-x64 --self-contained true -o "%PUB%"
if errorlevel 1 goto fail

if exist "%OUT%" rmdir /s /q "%OUT%"
mkdir "%OUT%\WinAgent"

REM Khong mang theo chung chi/log/pdb cua may dev (moi may dich tu sinh chung chi rieng).
robocopy "%PUB%" "%OUT%\WinAgent" /E /XF *.pdb agent-tls.pfx agent.log /NFL /NDL /NJH /NJS >nul
if errorlevel 8 goto fail
REM Ep appsettings.json goc (token placeholder) - khong mang token/cau hinh test cua may dev vao USB.
copy /y "IPGS.RemoteControl.WinAgent\appsettings.json" "%OUT%\WinAgent\" >nul || goto fail

copy /y "%SRC%\install-win-agent.ps1"      "%OUT%\WinAgent\" >nul || goto fail
copy /y "%SRC%\bootstrap-windows-ssh.ps1"  "%OUT%\" >nul || goto fail
copy /y "%SRC%\OpenSSH-Win64.zip"          "%OUT%\" >nul || goto fail
copy /y "%SRC%\win-setup\run.bat"          "%OUT%\" >nul || goto fail
copy /y "%SRC%\win-setup\setup-windows.ps1" "%OUT%\" >nul || goto fail
copy /y "%SRC%\win-setup\config.ini"       "%OUT%\" >nul || goto fail

echo.
echo [OK] Goi cai dat: %CD%\%OUT%
echo      Sua config.ini neu can, chep ca thu muc vao USB, tren may dich chay run.bat.
endlocal
exit /b 0

:fail
echo [ERROR] Dong goi that bai.
endlocal
exit /b 1
