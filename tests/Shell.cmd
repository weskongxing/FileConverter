@echo off
setlocal
cd /d "%~dp0"
for /f "usebackq delims=" %%i in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "vs=%%i"
call "%vs%\VC\Auxiliary\Build\vcvars64.bat" >nul
if not exist bin mkdir bin
cl /utf-8 /nologo /EHsc /std:c++20 /DUNICODE /D_UNICODE Shell.cpp /Fo:bin\Shell.obj /Fe:bin\ShellTest.exe /link shell32.lib ole32.lib uuid.lib user32.lib
if errorlevel 1 exit /b 1
cd ..
if "%~1"=="build" exit /b 0
set "FC_TEST_HOME=%TEMP%\fc-shell-%RANDOM%-%RANDOM%"
tests\bin\ShellTest.exe "%CD%\Installer\bin\appFull\App\FileConverterShell.dll" "%CD%\Installer\Identity\Logo.png"
