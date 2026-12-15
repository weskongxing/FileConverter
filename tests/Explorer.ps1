param([string]$Sample="Installer/Identity/Logo.png")
$ErrorActionPreference='Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
$name='weskongxing.FileConverter'
if(Get-AppxPackage -Name $name){throw 'Existing package, use a clean test account.'}
$root=(Resolve-Path 'Installer/bin/full').Path
$manifest=(Resolve-Path 'Installer/Identity/AppxManifest.xml').Path
$probe=[IO.Directory]::CreateDirectory((Join-Path $env:TEMP ('fc-menu-'+[guid]::NewGuid()))).FullName
Copy-Item $Sample ("$probe/FC-menu-probe-5271"+[IO.Path]::GetExtension($Sample))
try{
 Add-AppxPackage -Register $manifest -ExternalLocation $root
 $pkg=Get-AppxPackage -Name $name
 if(!$pkg){throw 'Registration missing'}
 Add-Type 'using System.Runtime.InteropServices;public class Refresh { [DllImport("shell32.dll")]public static extern void SHChangeNotify(int evt,int flags,int p,int q); }'; [Refresh]::SHChangeNotify(0x08000000,0,0,0); Start-Sleep -Seconds 1; $com=[Activator]::CreateInstance([type]::GetTypeFromCLSID([guid]"49C80154-91CB-4235-89B3-3961765A77AB")); $com.ToString();[void][Runtime.InteropServices.Marshal]::ReleaseComObject($com); $shell=New-Object -ComObject Shell.Application
 Start-Process explorer.exe -WindowStyle Hidden -ArgumentList ('"'+$probe+'"')
 Start-Sleep 3
 $window=$shell.Windows()|Where-Object {$_.Document.Folder.Self.Path -eq $probe}|Select-Object -First 1
 if(!$window){throw 'No test window'}
 $window.Visible=$true; Start-Sleep 1; & ./tests/bin/Explorer.exe $window.HWND
 if($LASTEXITCODE){throw "UI Automation request failed $LASTEXITCODE"}
 'PASS File Converter visible in modern menu (main or App extensions)'
}finally{
 if($window){$window.Quit()}
 $pkg=Get-AppxPackage -Name $name
 if($pkg -and $pkg.IsDevelopmentMode -and $pkg.InstallLocation -eq (Split-Path $manifest)){Remove-AppxPackage -Package $pkg.PackageFullName}
 "remaining: "+[bool](Get-AppxPackage -Name $name)
}
