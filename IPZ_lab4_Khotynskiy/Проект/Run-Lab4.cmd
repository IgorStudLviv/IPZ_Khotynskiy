@echo off
setlocal
pushd "%~dp0" || exit /b 1
set "CINEMA_HOST=127.0.0.1"
set "CINEMA_PORT=5050"
if not exist "Data" mkdir "Data"
start "Cinema TCP server, port 5050" "Release\Cinema.Server.exe" 5050 "Data\cinema.db"
"Release\Cinema.Probe.exe" --wait
if errorlevel 1 goto failed
start "" "Release\Cinema.Client.exe" 127.0.0.1 5050
popd
exit /b 0
:failed
echo The client could not connect. Check the server window.
pause
popd
exit /b 1
