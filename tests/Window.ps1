param([string]$Exe)
$ErrorActionPreference='Stop'
$child=Join-Path (Split-Path $Exe) 'App/FileConverter.App.exe'
if(Test-Path $child){$Exe=$child}
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Drawing
$env:FC_TEST_HOME=[IO.Directory]::CreateDirectory((Join-Path $env:TEMP ("fc-ui-"+[Guid]::NewGuid()))).FullName
$bmp=Join-Path $env:FC_TEST_HOME 'test.bmp'
$image=New-Object Drawing.Bitmap 350,200
$image.Save($bmp,[Drawing.Imaging.ImageFormat]::Bmp)
$image.Dispose()
function Get-ConverterWindows {
 $root=[System.Windows.Automation.AutomationElement]::RootElement
 $condition=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty,$proc.Id)
 $root.FindAll([System.Windows.Automation.TreeScope]::Children,$condition) | Where-Object {$_.Current.Name -like 'File Converter*'}
}
$arglist='--conversion-preset "To Png" "'+$bmp+'"'
$proc=Start-Process -WindowStyle Hidden -FilePath $Exe -ArgumentList $arglist -PassThru
try{
 Start-Sleep 4
 $before=@(Get-ConverterWindows)
 $before | ForEach-Object {$_.Current.Name}
 if($before.Count -ne 1){throw "Unexpected first window count $($before.Count) / exit $($proc.ExitCode)"}
 $next=Start-Process -WindowStyle Hidden -FilePath $Exe -ArgumentList $arglist -PassThru
 if(!$next.WaitForExit(12000)){throw 'Activation timeout'}
 Start-Sleep 2
 $after=@(Get-ConverterWindows)
 $labels=$after[0].FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition) | ForEach-Object {$_.Current.Name}
 $edges=$after[0].FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition) | Where-Object {$_.Current.Name -in '取消组','取消'}|ForEach-Object {$_.Current.BoundingRectangle.Right}
 if($edges.Count -lt 2 -or (($edges|Measure-Object -Maximum).Maximum - ($edges|Measure-Object -Minimum).Minimum) -gt 1){throw "Cancel button edges: $edges"}
 "Aligned edges $edges"
 if($after.Count -ne 1 -or $before[0].Current.NativeWindowHandle -ne $after[0].Current.NativeWindowHandle){throw 'Window was duplicated'}
 if(@(Get-ChildItem $env:FC_TEST_HOME -Filter *.png).Count -ne 2){throw 'Missing outputs'}
 'PASS single window + two outputs'
 $history="$env:FC_TEST_HOME/History.json"
 function Assert-HistoryCount($expected){
   $rows=@(Get-Content $history -Raw -Encoding UTF8|ConvertFrom-Json|ForEach-Object {foreach($item in $_){$item}})
   if($rows.Count -ne $expected){throw "Expected $expected history entries, got $($rows.Count)"}
 }
 Assert-HistoryCount 2
 $null=$proc.CloseMainWindow()
 if(!$proc.WaitForExit(5000)){throw 'Progress window did not close'}
 $proc=Start-Process -WindowStyle Hidden -FilePath $Exe -PassThru
 Start-Sleep 4
 $main=@(Get-ConverterWindows)[0]
 function Find-TestElement($label){
   $condition=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty,$label)
   $main.FindFirst([System.Windows.Automation.TreeScope]::Descendants,$condition)
 }
 function Invoke-TestButton($label){
   (Find-TestElement $label).GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
   Start-Sleep -Milliseconds 750
 }
 (Find-TestElement '历史任务').GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
 Start-Sleep -Milliseconds 750
 Invoke-TestButton '删除'
 Assert-HistoryCount 1
 Invoke-TestButton '全部删除'
 Invoke-TestButton '删除'
 Assert-HistoryCount 0
 if(!(Test-Path $bmp) -or @(Get-ChildItem $env:FC_TEST_HOME -Filter *.png).Count -ne 2){throw 'History removal touched files'}
 'PASS history survives restart, individual and bulk removal preserve files'
}finally{
 if(!$proc.HasExited){$null=$proc.CloseMainWindow(); if(!$proc.WaitForExit(4000)){Stop-Process -Id $proc.Id}}
}
