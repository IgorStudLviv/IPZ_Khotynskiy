@echo off
setlocal
pushd "%~dp0" || exit /b 1
if not exist "Data" mkdir "Data"
"Release\Cinema.Server.exe" 5050 "Data\cinema.db"
set "RESULT=%ERRORLEVEL%"
if not "%RESULT%"=="0" pause
popd
exit /b %RESULT%
