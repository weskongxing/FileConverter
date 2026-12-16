param([switch]$ClassicOnly)
$ErrorActionPreference='Stop'
$version=([xml](Get-Content Installer/Identity/AppxManifest.xml -Raw)).Package.Identity.Version
$setup=(Resolve-Path "Installer/bin/FileConverter-$($version -replace '\.0$','')-Setup-x64.exe").Path
$root=Join-Path $env:LOCALAPPDATA 'weskongxing/FileConverterApp'
$config=Join-Path $env:LOCALAPPDATA 'weskongxing/FileConverter'
$menu='HKCU:\Software\Classes\*\shellex\ContextMenuHandlers\Weskongxing.FileConverter'
$shortcut="$env:APPDATA\Microsoft\Windows\Start Menu\Programs\File Converter (WinUI 3).lnk"
$package='weskongxing.FileConverter'
if((Get-AppxPackage -Name $package) -or ((Test-Path $root) -and (Get-ChildItem -LiteralPath $root -Force -Recurse -File)) -or (Test-Path -LiteralPath $menu) -or (Test-Path $shortcut)){throw 'An existing installation was detected. Use a clean test account.'}
function Invoke-TestInstaller([string]$mode){
 $options='/quiet'
 if($ClassicOnly){$options+=' /classic-only'}
 if($mode -eq 'x'){$options+=' /uninstall'}
 $p=Start-Process -FilePath $setup -WindowStyle Hidden -ArgumentList $options -Wait -PassThru
 "setup $mode code $($p.ExitCode)"
 if($p.ExitCode -notin 0,3010){throw "Installer failed. Check $env:TEMP/FileConverter-*.log"}
}
$before=@(Get-ChildItem $config -File -ErrorAction SilentlyContinue | Get-FileHash)
$installed=$false
try{
 Invoke-TestInstaller 'i'
 $installed=$true
 if(!(Test-Path "$root\FileConverter.exe")){throw "Missing executable"}
 if(!(Test-Path -LiteralPath $menu)){throw "Missing classic handler"}
 if(!$ClassicOnly -and [Environment]::OSVersion.Version.Build -ge 22000 -and !(Get-AppxPackage -Name $package)){throw "Missing modern identity"}
 if($ClassicOnly -and (Get-AppxPackage -Name $package)){throw 'Unexpected registration'}
 foreach($dll in 'msvcp140.dll','vcruntime140.dll','vcruntime140_1.dll'){
   if(!(Test-Path "$root/$dll")){throw "Missing $dll"}
 }
 "PASS installation classicOnly=$ClassicOnly"
}finally{
 if($installed){Invoke-TestInstaller 'x'}
 "Remaining appx: "+[bool](Get-AppxPackage -Name $package)
 "Remaining classic: "+(Test-Path -LiteralPath $menu)
 "Remaining executable: "+(Test-Path "$root\FileConverter.exe")
 foreach($file in $before){
  if((Get-FileHash -LiteralPath $file.Path).Hash -ne $file.Hash){throw "Config changed: $($file.Path)"}
 }
 if(Test-Path "$config/Registration.log"){Get-Content "$config/Registration.log"|Select-Object -First 3}
}
