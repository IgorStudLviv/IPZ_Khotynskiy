@echo off
setlocal
pushd "%~dp0" || exit /b 1
where java >nul 2>&1
if errorlevel 1 (
  echo Java is required. Add java to PATH and run this file again.
  goto failed
)

set "UML_VERSION=1.2025.2"
set "UML_HASH=1cd5997e353fc23bf9ddcf78d57ba846c1aa8a33dc4e3787872c8dec34fd35ce"
set "UML_JAR=.plantuml\plantuml-%UML_VERSION%.jar"
if exist "%UML_JAR%" goto cached

if not exist ".plantuml" mkdir ".plantuml"
set "UML_FILE=%UML_JAR%.download"
curl.exe --fail --location --silent --show-error --max-time 120 --output "%UML_FILE%" "https://repo.maven.apache.org/maven2/net/sourceforge/plantuml/plantuml/%UML_VERSION%/plantuml-%UML_VERSION%.jar"
if errorlevel 1 goto download_failed
call :verify
if errorlevel 1 goto download_failed
move /y "%UML_FILE%" "%UML_JAR%" >nul
if errorlevel 1 goto failed

:cached
set "UML_FILE=%UML_JAR%"
call :verify
if errorlevel 1 goto failed
if not exist "Generated" mkdir "Generated"
java -jar "%UML_JAR%" -charset UTF-8 -Playout=smetana -failfast2 -tpng -o "%CD%\Generated" "*.puml"
if errorlevel 1 goto failed
for %%F in (*.puml) do if not exist "Generated\%%~nF.png" goto failed
echo Diagrams written to "%CD%\Generated"
popd
exit /b 0

:verify
powershell.exe -NoProfile -Command "if ((Get-FileHash -LiteralPath $env:UML_FILE -Algorithm SHA256).Hash -ne $env:UML_HASH) { exit 1 }"
exit /b %ERRORLEVEL%

:download_failed
if exist "%UML_FILE%" del "%UML_FILE%"
:failed
echo Diagram generation failed. See the error above.
pause
popd
exit /b 1
