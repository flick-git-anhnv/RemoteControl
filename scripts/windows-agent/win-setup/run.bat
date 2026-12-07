@echo off
chcp 65001 >nul
title KZTEK - Cai dat Remote cho may Windows (SSH + WinAgent)

REM Chay 1 lan tren may dich Windows 10 x64 (Run as administrator).
REM Cau hinh trong config.ini canh file nay. Ket qua: ket-qua.txt, log: setup.log.

net session >nul 2>&1
if %errorLevel% neq 0 (
    echo [KZTEK] Dang xin quyen Administrator ^(UAC^)...
    powershell.exe -NoProfile -Command "Start-Process cmd.exe -ArgumentList '/c \"\"%~f0\"\"' -Verb RunAs"
    exit /b
)

REM Go chan "Mark of the Web" (file tai qua Zalo/trinh duyet) de PowerShell khong chan script.
powershell.exe -NoProfile -Command "Get-ChildItem -LiteralPath '%~dp0' -Recurse -File -ErrorAction SilentlyContinue | Unblock-File -ErrorAction SilentlyContinue"

powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0setup-windows.ps1"
set "RC=%errorLevel%"
echo.
if %RC% neq 0 (
    echo [ERROR] Cai dat CHUA hoan tat ^(ma loi %RC%^). Gui file setup.log cho ky thuat.
) else (
    echo [OK] Xong. May nay da san sang de CCU ket noi. Gui file ket-qua.txt cho nguoi quan tri CCU.
)
pause
exit /b %RC%
