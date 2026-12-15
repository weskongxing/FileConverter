@echo off
setlocal
cd /d "%~dp0"
for /f "usebackq delims=" %%i in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "vs=%%i"
call "%vs%\VC\Auxiliary\Build\vcvars64.bat" >nul
if not exist bin mkdir bin
cl /nologo /utf-8 /EHsc /std:c++20 /DUNICODE /D_UNICODE Explorer.cpp /Fo:bin\Explorer.obj /Fe:bin\Explorer.exe /link ole32.lib oleaut32.lib uuid.lib user32.lib
