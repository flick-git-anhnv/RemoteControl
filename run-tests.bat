@echo off
rem Chay test tu dong (xUnit) cua IPGS.RemoteControl.Tests.
rem   run-tests.bat                      -> chay tat ca test
rem   run-tests.bat C02-AuthSecurity     -> chi chay 1 cum (xem docs\testing\TEST-CATALOG.md)
rem   run-tests.bat regression           -> bo qua test bat defect da biet (Status=KnownDefect) - dung truoc khi commit
rem   run-tests.bat known                -> chi chay test bat defect da biet (de xem defect nao da duoc sua)
rem   run-tests.bat C13-E2E              -> test tren may dich that (can e2e-targets.json)
rem Ket qua: TestResults\last-run.log (log day du) + TestResults\last.trx
setlocal
cd /d "%~dp0"
if not exist TestResults mkdir TestResults
set "FILTER="
if /i "%~1"=="regression" (set "FILTER=--filter Status!=KnownDefect") else if /i "%~1"=="known" (set "FILTER=--filter Status=KnownDefect") else if not "%~1"=="" set "FILTER=--filter Cluster=%~1"
echo Dang chay test %FILTER% ... (log: TestResults\last-run.log)
dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj %FILTER% --logger "trx;LogFileName=last.trx" --logger "console;verbosity=normal" --results-directory TestResults > TestResults\last-run.log 2>&1
set "RC=%ERRORLEVEL%"
echo.
findstr /R /C:"Passed!" /C:"Failed!" /C:"error CS" /C:"Total tests" TestResults\last-run.log
echo.
if %RC% NEQ 0 (echo [KET QUA] CO TEST THAT BAI / LOI BUILD - ma loi %RC%) else (echo [KET QUA] TAT CA TEST DAT)
>TestResults\last-exitcode.txt echo %RC%
rem Mo bang double-click thi dung lai de doc ket qua
echo %cmdcmdline% | find /i "%~nx0" >nul && pause
endlocal & exit /b %RC%
