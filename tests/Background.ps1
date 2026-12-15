param([string]$Exe=(Resolve-Path Installer/bin/full/FileConverter.exe).Path)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
$env:FC_TEST_HOME=[IO.Directory]::CreateDirectory((Join-Path $env:TEMP ("fc-background-"+[Guid]::NewGuid()))).FullName
$video=Join-Path $env:FC_TEST_HOME 'sample.mkv'
$ffmpeg=Join-Path (Split-Path $Exe) ffmpeg.exe
& $ffmpeg -loglevel error -f lavfi -i testsrc2=size=1280x720:rate=30 -t 25 -c:v mpeg4 -q:v 6 $video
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
 $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
 Start-Sleep -Milliseconds 500
 $proc.Refresh()
 if($proc.HasExited -or $proc.MainWindowHandle -ne [IntPtr]::Zero -or (Test-Path "$env:FC_TEST_HOME/sample.mp4")){throw 'Expected hidden running conversion'}
 if(!$proc.WaitForExit(120000)){throw 'Background conversion timeout'}
 & $ffmpeg -loglevel error -xerror -i "$env:FC_TEST_HOME/sample.mp4" -f null -
 if($LASTEXITCODE){throw 'Decode failed'}
 'PASS hidden conversion, automatic exit and MP4 decode'
}finally{
 if(!$proc.HasExited){$null=$proc.CloseMainWindow()}
}
