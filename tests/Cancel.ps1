param([string]$Exe=(Resolve-Path Installer/bin/appFull/FileConverter.exe).Path)
$ErrorActionPreference='Stop'
$child=Join-Path (Split-Path $Exe) 'App/FileConverter.App.exe'
if(Test-Path $child){$Exe=$child}
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
$env:FC_TEST_HOME=[IO.Directory]::CreateDirectory((Join-Path $env:TEMP ("fc-cancel-"+[Guid]::NewGuid()))).FullName
$video=Join-Path $env:FC_TEST_HOME 'large.mkv'
$ffmpeg=Join-Path (Split-Path $Exe) 'ffmpeg.exe'
function Find-ProgressElement([string]$name){
    $condition=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty,$name)
    $win.FindFirst([System.Windows.Automation.TreeScope]::Descendants,$condition)
}
try{
    & $ffmpeg -loglevel error -f lavfi -i testsrc2=size=1280x720:rate=30 -t 20 -c:v rawvideo $video
    if($LASTEXITCODE){throw 'Video fixture failed'}
    $size=(Get-Item $video).Length
    $hash=(Get-FileHash $video).Hash
    $proc=Start-Process -WindowStyle Hidden -FilePath $Exe -ArgumentList ('--conversion-preset "To Mp4" "'+$video+'"') -PassThru
    for($i=0;$i -lt 150;$i++){
        Start-Sleep -Milliseconds 100
        $proc.Refresh()
        if($proc.HasExited){throw "Early exit $($proc.ExitCode)"}
        if($proc.MainWindowHandle -eq [IntPtr]::Zero){continue}
        $win=[System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
        $button=Find-ProgressElement '取消'
        if($button -and $button.Current.IsEnabled -and (Get-ChildItem $env:FC_TEST_HOME -Filter '.fc-*.mp4')){break}
    }
    Start-Sleep -Milliseconds 1000
    if(!(Get-ChildItem $env:FC_TEST_HOME -Filter '.fc-*.mp4')){throw 'Encoder not active'}
    $invoke=$button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
    $timer=[Diagnostics.Stopwatch]::StartNew()
    $invoke.Invoke()
    while(Get-ChildItem $env:FC_TEST_HOME -Filter '.fc-*.mp4'){
        if($timer.ElapsedMilliseconds -gt 4000){throw 'Cleanup timeout'}
        Start-Sleep -Milliseconds 20
    }
    $cleanup=$timer.ElapsedMilliseconds
    while(!(Find-ProgressElement '已取消')){
        if($timer.ElapsedMilliseconds -gt 5000){throw 'UI timeout'}
        Start-Sleep -Milliseconds 40
    }
    $shown=$timer.ElapsedMilliseconds
    if(!$proc.Responding -or (Test-Path "$env:FC_TEST_HOME/large.mp4") -or (Get-FileHash $video).Hash -ne $hash){throw 'Unexpected output, modified source or hung window'}
    "PASS $size bytes, staging removed $cleanup ms, canceled UI $shown ms, original SHA256 unchanged"
}finally{
    if($proc -and !$proc.HasExited){$null=$proc.CloseMainWindow();$null=$proc.WaitForExit(4000)}
    if(Test-Path -LiteralPath $video){Remove-Item -LiteralPath $video}
}
