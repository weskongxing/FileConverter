@echo off
setlocal
cd /d "%~dp0"
for /f "usebackq delims=" %%i in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "vs=%%i"
call "%vs%\VC\Auxiliary\Build\vcvars64.bat" >nul
if not exist bin mkdir bin
cl /nologo /std:c++20 /O2 /EHsc /utf-8 /MT /DUNICODE /D_UNICODE /LD Shell.cpp /Fo:bin\Shell.obj /link /def:Shell.def /implib:bin\Shell.lib /out:bin\FileConverterShell.dll shell32.lib shlwapi.lib ole32.lib user32.lib advapi32.lib uuid.lib runtimeobject.lib
