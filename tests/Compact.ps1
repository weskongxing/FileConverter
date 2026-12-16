param([string]$Exe=(Resolve-Path Installer/bin/appFull/FileConverter.exe).Path)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
$env:FC_TEST_HOME=[IO.Directory]::CreateDirectory((Join-Path $env:TEMP ("fc-compact-"+[Guid]::NewGuid()))).FullName
. "$PSScriptRoot/Tray.ps1"
$source=Join-Path $env:FC_TEST_HOME '菜单 sample.png'
Copy-Item Installer/Identity/Logo.png $source
$shell=Join-Path (Split-Path $Exe) 'FileConverterShell.dll'
& "$PSScriptRoot/Shell.cmd" build
if($LASTEXITCODE){throw 'Shell test compilation failed'}
$proc=Start-Process -WindowStyle Hidden -FilePath $Exe -ArgumentList '--settings' -PassThru
try{
    $child=Join-Path (Split-Path $Exe) 'FileConverter.App.exe'
    if((Test-Path $child) -and $Exe -ne $child){
        if(!$proc.WaitForExit(15000) -or $proc.ExitCode){throw 'Lite launcher failed'}
        $started=$proc.StartTime
        $proc=Get-Process -Name FileConverter.App|Where-Object {$_.Path -eq $child -and $_.StartTime -ge $started}|Select-Object -First 1
        if(!$proc){throw 'No Lite application window'}
    }
    Start-Sleep 4
    $proc.Refresh()
    $handle=$proc.MainWindowHandle
    if(![TrayProbe]::Present($handle)){throw 'Missing tray icon on startup'}
    'PASS startup tray'
    $win=[System.Windows.Automation.AutomationElement]::FromHandle($handle)
    function Get-Elements { $win.FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition) }
    $toggle=Get-Elements | Where-Object {$_.Current.Name -eq '精简右键菜单' -and $_.Current.ClassName -eq 'ToggleSwitch'}|Select-Object -First 1
    if(!(Get-Elements|Where-Object {$_.Current.Name -eq '转换完成后延后关闭窗口的时间'})){throw 'Wrong description'}
    & "$PSScriptRoot/bin/ShellTest.exe" $shell $source
    if($LASTEXITCODE){throw 'Full menu failed'}
    $toggle.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle()
    Start-Sleep -Milliseconds 600
    if(!([IO.File]::ReadAllText("$env:FC_TEST_HOME/Settings.user.xml").Contains('<CompactMenu>true</CompactMenu>'))){throw 'Toggle was not saved'}
    & "$PSScriptRoot/bin/ShellTest.exe" $shell $source invoke
    if($LASTEXITCODE){throw 'Compact menu failed'}
    $clock=[Diagnostics.Stopwatch]::StartNew()
    do{
        Start-Sleep -Milliseconds 200
        if($proc.HasExited){throw "App exited before import $($proc.ExitCode)"}
        $imported=Get-Elements|Where-Object {$_.Current.Name -eq '菜单 sample.png'}
    }while(!$imported -and $clock.ElapsedMilliseconds -lt 15000)
    if(!$imported){throw 'More did not import the PNG'}
    "Import observed after $($clock.ElapsedMilliseconds) ms"
    if(Test-Path "$env:FC_TEST_HOME/History.json"){throw 'Unexpected conversion'}
    'PASS More imported selection into existing window'
}finally{
    if(!$proc.HasExited){$null=$proc.CloseMainWindow();$null=$proc.WaitForExit(5000)}
}
