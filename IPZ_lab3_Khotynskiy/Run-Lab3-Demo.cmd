@echo off
setlocal
pushd "%~dp0" || exit /b 1
set "CINEMA_HOST=127.0.0.1"
set "CINEMA_PORT=5053"
if not exist "Data" mkdir "Data"
set "DATABASE=Data\demo-%RANDOM%-%RANDOM%.db"
start "Cinema TCP server, port 5053" "Release\Cinema.Server.exe" 5053 "%DATABASE%"
"Release\Cinema.Probe.exe" --wait
if errorlevel 1 goto failed
echo.
echo === LIST_SESSIONS ===
"Release\Cinema.Probe.exe" LIST_SESSIONS
if errorlevel 1 goto failed
echo.
echo === RESERVE ===
"Release\Cinema.Probe.exe" RESERVE 1 1 1 Demo
if errorlevel 1 goto failed
echo.
echo Database: %DATABASE%
echo Close the server window when finished.
pause
popd
exit /b 0
:failed
echo The demo failed. Check the server window and that port 5053 was free.
pause
popd
exit /b 1
