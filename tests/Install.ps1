param([int]$CancelAt=0,[switch]$Upgrade120,[switch]$ClassicOnly,[ValidateSet('Full','Lite')][string]$Edition='Full',[switch]$SwitchEdition,[switch]$TestMenu,[switch]$Interactive,[switch]$CustomPath,[switch]$Machine)
$ErrorActionPreference='Stop'
$version=([xml](Get-Content Installer/Identity/AppxManifest.xml -Raw)).Package.Identity.Version
$release=([xml](Get-Content "$PSScriptRoot/../version.xml" -Raw)).Version.Latest.Display
$root=Join-Path $env:LOCALAPPDATA 'Programs/FileConverter'
$destination=''
if($Machine){
 if(!([Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator))){throw 'Global test requires an elevated account'}
 $root=Join-Path $env:ProgramFiles 'FileConverter'
}
if($CustomPath -and $Machine){throw "Custom installs are per user"}
if($CustomPath){$root=Join-Path $env:LOCALAPPDATA ("FC test 路径 "+[guid]::NewGuid());$destination=$root}
if($Machine -or $CustomPath -or $CancelAt){$Interactive=$true}
if((Test-Path 'HKLM:\Software\weskongxing\FileConverter') -or (Test-Path 'HKCU:\Software\weskongxing\FileConverter')){throw 'Existing installation key'}
$config=Join-Path $env:LOCALAPPDATA 'weskongxing/FileConverter'
$menu='HKCU:\Software\Classes\*\shellex\ContextMenuHandlers\Weskongxing.FileConverter'
$shortcut="$env:APPDATA\Microsoft\Windows\Start Menu\Programs\File Converter.lnk"
$package='weskongxing.FileConverter'
if($Machine){
 $menu=$menu.Replace('HKCU:','HKLM:')
 $shortcut="$env:ProgramData\Microsoft\Windows\Start Menu\Programs\File Converter.lnk"
}
$desktop=Join-Path ([Environment]::GetFolderPath($(if($Machine){'CommonDesktopDirectory'}else{'DesktopDirectory'}))) 'File Converter.lnk'
if((Test-Path $desktop) -or (Get-AppxPackage -Name $package) -or ((Test-Path $root) -and (Get-ChildItem -LiteralPath $root -Force -Recurse -File)) -or (Test-Path -LiteralPath $menu) -or (Test-Path $shortcut)){throw 'An existing installation was detected. Use a clean test account.'}
function Invoke-TestInstaller([string]$mode,[string]$variant){
 $setup=(Resolve-Path "Installer/bin/FileConverter-$release-$variant-Setup-x64.exe").Path
 if($Interactive){
    & "$PSScriptRoot/SetupWindow.ps1" -CancelAt $CancelAt -Exe $setup -Destination $destination -Machine:$Machine -Remove:($mode -eq 'x')
    return
 }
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
 if($Upgrade120){
    if($Machine -or !$Interactive){throw 'Upgrade test requires interactive user install'}
    $legacy=Join-Path $env:LOCALAPPDATA 'weskongxing\FileConverterApp'
    if(Test-Path "$legacy\FileConverter.exe"){throw 'Legacy directory in use'}
    $old=(Resolve-Path 'artifacts/FileConverter-1.2.0-Lite-Setup-x64.exe').Path
    $process=Start-Process $old -ArgumentList '/quiet' -WindowStyle Hidden -PassThru -Wait
    if($process.ExitCode -or !(Test-Path "$legacy\FileConverter.exe")){throw 'Legacy install failed'}
 }
 $variants=@($Edition)
 if($SwitchEdition){$variants+=@('Lite','Full') | Where-Object {$_ -ne $Edition};$variants+=$Edition}
 $hive=if($Machine){'HKLM:'}else{'HKCU:'}
 foreach($variant in $variants){
  Invoke-TestInstaller 'i' $variant
  if($CancelAt){
    if((Test-Path "$root/FileConverter.exe") -or (Test-Path $desktop) -or (Test-Path $shortcut) -or
        (Test-Path -LiteralPath $menu) -or (Get-AppxPackage -Name $package) -or
        (Test-Path "$root/Uninstall.exe") -or
        (Test-Path "$hive\Software\weskongxing\FileConverter")){throw 'Rollback left an installation behind'}
    'PASS rollback'
    break
  }
  $installed=$variant
  if(!(Test-Path "$root/Uninstall.exe")){throw 'Missing uninstall entry'}
  $code=(Get-ItemProperty "$hive\Software\weskongxing\FileConverter").ProductCode
  if(!$code -or !(Test-Path "$hive\Software\Microsoft\Windows\CurrentVersion\Uninstall\$code")){throw 'Missing product registration'}
  if($Upgrade120 -and (Test-Path "$legacy/FileConverter.exe")){throw "Old executable remains"}
  foreach($component in 'coreclr.dll','hostfxr.dll','hostpolicy.dll','System.Private.CoreLib.dll'){
     if((Test-Path "$root/App/$component") -ne ($variant -eq 'Full')){throw "Wrong runtime in $variant ($component)"}
  }
  if(!(Test-Path "$root/App/FileConverter.App.exe")){throw 'Incorrect launcher'}
  $pri='App/FileConverter.App.pri'
  if(!(Test-Path "$root/$pri")){throw "Missing resource index $pri"}
  $files=Get-ChildItem $root -File -Recurse
  "$variant files=$($files.Count) bytes=$(($files | Measure-Object Length -Sum).Sum)"
  & "$env:windir/System32/compact.exe" /Q "/S:$root" | Select-Object -Last 5
  $launch=Start-Process -FilePath "$root/FileConverter.exe" -ArgumentList '--version' -WindowStyle Hidden -PassThru -Wait
  if($launch.ExitCode){throw "$variant installed entry point returned $($launch.ExitCode)"}

  if(!(Test-Path "$root\FileConverter.exe")){throw "Missing executable"}
  if(!(Test-Path -LiteralPath $menu)){throw "Missing classic handler"}
  if(!$ClassicOnly -and [Environment]::OSVersion.Version.Build -ge 22000 -and !(Get-AppxPackage -Name $package)){throw "Missing modern identity"}
  if($ClassicOnly -and (Get-AppxPackage -Name $package)){throw 'Unexpected registration'}
  foreach($dll in 'msvcp140.dll','vcruntime140.dll','vcruntime140_1.dll'){
    if(!(Test-Path "$root/App/$dll")){throw "Missing $dll"}
  }
  if($TestMenu){
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$PSScriptRoot/Compact.ps1" -Exe "$root\FileConverter.exe"
    if($LASTEXITCODE){throw "$variant installed menu failed"}
  }
  if(!(Test-Path $desktop) -or !(Test-Path $shortcut)){throw "Missing shortcut"}
  "PASS installation $variant classicOnly=$ClassicOnly"
 }
}finally{
 if($installed){Invoke-TestInstaller 'x' $installed}
 if($installed -and (Test-Path "$root/Uninstall.exe")){throw 'Uninstall entry remains'}
 if($installed -and (Get-ItemProperty -LiteralPath "$hive\Software\weskongxing\FileConverter" -Name ProductCode -ErrorAction SilentlyContinue)){throw 'Product code remains'}
 if($installed -and (Test-Path $desktop)){throw "Desktop shortcut remains"}
 "Remaining appx: "+[bool](Get-AppxPackage -Name $package)
 "Remaining classic: "+(Test-Path -LiteralPath $menu)
 "Remaining executable: "+(Test-Path "$root\FileConverter.exe")
 foreach($file in $before){
  if((Get-FileHash -LiteralPath $file.Path).Hash -ne $file.Hash){throw "Config changed: $($file.Path)"}
 }
 if(Test-Path "$config/Registration.log"){Get-Content "$config/Registration.log"|Select-Object -First 3}
}
