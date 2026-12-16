@echo off
setlocal
set "setup=%~dp0FileConverter-x64.msi"
if not exist "%setup%" set "setup=%~dp0bin\FileConverter-x64.msi"
if not exist "%setup%" exit /b 2
set "log=%TEMP%\FileConverter-install-%RANDOM%.log"
"%SystemRoot%\System32\msiexec.exe" /i "%setup%" /norestart /L*V "%log%"
set "result=%ERRORLEVEL%"
echo Installer exit code %result%
echo Log saved to "%log%"
if exist "%TEMP%\FileConverter-Registration.log" echo Registration log: "%TEMP%\FileConverter-Registration.log"
pause
exit /b %result%
