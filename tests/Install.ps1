$ErrorActionPreference='Stop'
$msi=(Resolve-Path Installer/bin/FileConverter-x64.msi).Path
$root=Join-Path $env:LOCALAPPDATA 'weskongxing/FileConverterApp'
$config=Join-Path $env:LOCALAPPDATA 'weskongxing/FileConverter'
$menu='HKCU:\Software\Classes\*\shellex\ContextMenuHandlers\Weskongxing.FileConverter'
$shortcut="$env:APPDATA\Microsoft\Windows\Start Menu\Programs\File Converter (WinUI 3).lnk"
$package='weskongxing.FileConverter'
if((Get-AppxPackage -Name $package) -or ((Test-Path $root) -and (Get-ChildItem -LiteralPath $root -Force -Recurse -File)) -or (Test-Path $config) -or (Test-Path -LiteralPath $menu) -or (Test-Path $shortcut)){throw 'An existing installation was detected. Use a clean test account.'}
function Invoke-TestInstaller([string]$mode){
 $log="$pwd\Installer\bin\test-$mode.log"
 $p=Start-Process -FilePath "$env:windir\System32\msiexec.exe" -WindowStyle Hidden -ArgumentList ('/'+$mode+' "'+$msi+'" /qn /norestart /L*v "'+$log+'"') -Wait -PassThru
 "msi $mode code $($p.ExitCode)"
 if($p.ExitCode -notin 0,3010){throw "Installer failed. Check $log"}
}
$installed=$false
try{
 Invoke-TestInstaller 'i'
 $installed=$true
 if(!(Test-Path "$root\FileConverter.exe")){throw "Missing executable"}
 if(!(Test-Path -LiteralPath $menu)){throw "Missing classic handler"}
 if([Environment]::OSVersion.Version.Build -ge 22000 -and !(Get-AppxPackage -Name $package)){throw "Missing modern identity"}
 'PASS installation'
}finally{
 if($installed){Invoke-TestInstaller 'x'}
 "Remaining appx: "+[bool](Get-AppxPackage -Name $package)
 "Remaining classic: "+(Test-Path -LiteralPath $menu)
 "Remaining executable: "+(Test-Path "$root\FileConverter.exe")
 if(Test-Path "$config/Registration.log"){Get-Content "$config/Registration.log"|Select-Object -First 3}
}
