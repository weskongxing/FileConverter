param([Parameter(Mandatory)][string]$Exe,[int]$Cycles=8,[switch]$RequireRegisteredMenu)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type 'using System;using System.Runtime.InteropServices;public static class FocusProbe {
[DllImport("user32.dll")]public static extern bool SetForegroundWindow(IntPtr h);
[DllImport("user32.dll")]public static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")]public static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int width,int height,int flags);
[DllImport("user32.dll")]public static extern bool PostMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
}'
$env:FC_TEST_HOME=[IO.Directory]::CreateDirectory((Join-Path $env:TEMP ("fc-focus-"+[Guid]::NewGuid()))).FullName
$probe=[IO.Directory]::CreateDirectory("$env:FC_TEST_HOME/selection").FullName
$file=Join-Path $probe 'FC-menu-probe-5271.png'
Copy-Item Installer/Identity/Logo.png $file
$extension=Join-Path (Split-Path $Exe) 'App/FileConverterShell.dll'
& "$PSScriptRoot/Explorer.cmd"
if($LASTEXITCODE){throw 'Explorer test compilation failed'}
& "$PSScriptRoot/Shell.cmd" build
if($LASTEXITCODE){throw 'Shell test compilation failed'}
$shell=New-Object -ComObject Shell.Application
Start-Process explorer.exe -WindowStyle Hidden -ArgumentList ('"'+$probe+'"')
$proc=Start-Process $Exe -WindowStyle Hidden -ArgumentList '--settings' -PassThru
$child=Join-Path (Split-Path $Exe) 'App\FileConverter.App.exe'
if((Test-Path $child) -and $Exe -ne $child){
    if(!$proc.WaitForExit(15000) -or $proc.ExitCode){throw 'Lite launcher failed'}
    $started=$proc.StartTime
    $proc=Get-Process -Name FileConverter.App|Where-Object {$_.Path -eq $child -and $_.StartTime -ge $started}|Select-Object -First 1
    if(!$proc){throw 'No Lite application window'}
}
"Testing PID $($proc.Id)"
$null=$proc.Handle
try{
 Start-Sleep 4
 $window=$shell.Windows()|Where-Object {$_.Document.Folder.Self.Path -eq $probe}|Select-Object -First 1
 if(!$window){throw 'Test folder unavailable'}
 $window.Visible=$true
 $proc.Refresh()
 $handle=$proc.MainWindowHandle
 $win=[System.Windows.Automation.AutomationElement]::FromHandle($handle)
 $control=$win.FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition)|Where-Object {$_.Current.Name -eq '精简右键菜单' -and $_.Current.ClassName -eq 'ToggleSwitch'}|Select-Object -First 1
 foreach($i in 1..$Cycles){
    $null=[FocusProbe]::SetForegroundWindow($handle)
    Start-Sleep -Milliseconds 200
    $control.SetFocus()
    $control.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle()
    if([FocusProbe]::GetForegroundWindow() -ne $handle){
        'Foreground restricted, sending activation to test window'
        $null=[FocusProbe]::PostMessage($handle,6,[IntPtr]1,[IntPtr]$window.HWND)
        $null=[FocusProbe]::PostMessage($handle,6,[IntPtr]::Zero,[IntPtr]$window.HWND)
    }
    $null=[FocusProbe]::SetWindowPos([IntPtr]$window.HWND,[IntPtr](-1),50,50,840,640,0x40)
    Start-Sleep -Milliseconds 400
    & "$PSScriptRoot/bin/Explorer.exe" $window.HWND |Out-Null
    $rc=$LASTEXITCODE
    $null=[FocusProbe]::SetWindowPos([IntPtr]$window.HWND,[IntPtr](-2),0,0,0,0,0x13)
    $mode=if($i%2){'compact'}
    & "$PSScriptRoot/bin/ShellTest.exe" $extension $file $mode
    if($LASTEXITCODE){throw "Menu enumeration failed $i"}
    $proc.Refresh()
    if(!$proc.HasExited -and !$proc.Responding){throw "Unresponsive on focus change $i"}
    if($proc.HasExited){throw "Exited on focus change $i code $($proc.ExitCode)"}
    if($RequireRegisteredMenu -and $rc -ne 0){throw "Registered menu not found ($rc)"}
    if($rc -notin 0,10){throw "Right click failed $rc"}
    if([FocusProbe]::GetForegroundWindow() -eq $handle){throw 'Focus unchanged'}
    "PASS focus loss and right click $i, menu probe $rc"
    $null=[FocusProbe]::PostMessage([IntPtr]$window.HWND,31,[IntPtr]::Zero,[IntPtr]::Zero)
 }
 if($Cycles%2 -eq 0){
    & "$PSScriptRoot/bin/ShellTest.exe" $extension $file convert
    if($LASTEXITCODE){throw 'Conversion invocation failed'}
    $output=[IO.Path]::ChangeExtension($file,'jpg')
    for($j=0;$j -lt 60 -and !(Test-Path $output);$j++){Start-Sleep -Milliseconds 250}
    Start-Sleep 1
    if($proc.HasExited -or !(Test-Path $output) -or (Get-Item $output).Length -eq 0){throw 'Conversion failed or application closed'}
    'PASS converted PNG via To Jpg'
 }
}finally{
 if($proc.HasExited){"Exit code $($proc.ExitCode)"}
 if($window){$window.Quit()}
 # A conversion may leave both the main window and the progress window visible.
 foreach($attempt in 1..2){
    if($proc.HasExited){break}
    $proc.Refresh()
    $null=$proc.CloseMainWindow()
    $null=$proc.WaitForExit(4000)
 }
}
