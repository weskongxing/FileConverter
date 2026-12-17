param([string]$Exe=(Resolve-Path Installer/bin/appFull/FileConverter.exe).Path)
$ErrorActionPreference='Stop'
$child=Join-Path (Split-Path $Exe) 'App/FileConverter.App.exe'
if(Test-Path $child){$Exe=$child}
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
. "$PSScriptRoot/Tray.ps1"
$env:FC_TEST_HOME=[IO.Directory]::CreateDirectory((Join-Path $env:TEMP ("fc-background-"+[Guid]::NewGuid()))).FullName
$video=Join-Path $env:FC_TEST_HOME 'sample.mkv'
$ffmpeg=Join-Path (Split-Path $Exe) 'ffmpeg.exe'
& $ffmpeg -loglevel error -f lavfi -i testsrc2=size=1280x720:rate=30 -t 60 -c:v mpeg4 -q:v 6 $video
if($LASTEXITCODE){throw 'Cannot create fixture'}
$proc=Start-Process -WindowStyle Hidden -FilePath $Exe -ArgumentList ('--conversion-preset "To Mp4" "'+$video+'"') -PassThru
try{
 for($i=0;$i -lt 100;$i++){
  Start-Sleep -Milliseconds 150
  $proc.Refresh()
  if($proc.HasExited){throw 'App exited early'}
  if($proc.MainWindowHandle -eq [IntPtr]::Zero){continue}
  $win=[System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
  $cond=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty,'后台运行')
  $button=$win.FindFirst([System.Windows.Automation.TreeScope]::Descendants,$cond)
  if($button){break}
 }
 if(![TrayProbe]::Present($proc.MainWindowHandle)){throw 'Missing tray on direct conversion'}
 'PASS direct conversion tray'
 function Get-CloseDialog {
    $null=$proc.CloseMainWindow()
    Start-Sleep -Milliseconds 650
    $pidFilter=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty,$proc.Id)
    $windows=[System.Windows.Automation.AutomationElement]::RootElement.FindAll([System.Windows.Automation.TreeScope]::Children,$pidFilter)
    $children=foreach($w in $windows){
        $w.FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition)
    }
    $buttons=@($children | Where-Object {$_.Current.AutomationId -in 'PrimaryButton','SecondaryButton','CloseButton' -and $_.Current.Name -ne ''})
    $labels=@($buttons|ForEach-Object {$_.Current.Name})
    if($labels.Count -ne 2 -or $labels -notcontains '后台隐藏' -or $labels -notcontains '取消'){throw "Unexpected close buttons $labels"}
    $buttons
 }
 $cancel=Get-CloseDialog|Where-Object {$_.Current.Name -eq '取消'}
 $cancel.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
 Start-Sleep -Milliseconds 500
 $hide=Get-CloseDialog|Where-Object {$_.Current.Name -eq '后台隐藏'}
 $hide.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
 'PASS cancel dismissed dialog and hide requested'
 for($i=0;$i -lt 30;$i++){
    Start-Sleep -Milliseconds 100
    $proc.Refresh()
    if($proc.MainWindowHandle -eq [IntPtr]::Zero){break}
 }
 if($proc.HasExited -or $proc.MainWindowHandle -ne [IntPtr]::Zero -or (Test-Path "$env:FC_TEST_HOME/sample.mp4")){throw "Expected hidden running conversion, hwnd=$($proc.MainWindowHandle), exited=$($proc.HasExited), completed=$(Test-Path $env:FC_TEST_HOME/sample.mp4)"}
 if(!$proc.WaitForExit(120000)){throw 'Background conversion timeout'}
 & $ffmpeg -loglevel error -xerror -i "$env:FC_TEST_HOME/sample.mp4" -f null -
 if($LASTEXITCODE){throw 'Decode failed'}
 'PASS hidden conversion, automatic exit and MP4 decode'
}finally{
 if(!$proc.HasExited){$null=$proc.CloseMainWindow();if(!$proc.WaitForExit(5000)){$proc.Kill()}}
}
