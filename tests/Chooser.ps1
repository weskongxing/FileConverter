$ErrorActionPreference="Stop"
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
$env:FC_TEST_HOME=[IO.Directory]::CreateDirectory((Join-Path $env:TEMP ("fc-picker-"+[Guid]::NewGuid()))).FullName
foreach($i in 1,2){ Copy-Item Installer/Identity/Logo.png "$env:FC_TEST_HOME/$i.png" }
$proc=Start-Process -FilePath (Resolve-Path Installer/bin/app/FileConverter.exe).Path -WindowStyle Hidden -ArgumentList ('--choose-preset "'+$env:FC_TEST_HOME+'/1.png" "'+$env:FC_TEST_HOME+'/2.png"') -PassThru
try {
 Start-Sleep 4
 $proc.Refresh()
 $win=[System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
 function Get-ChooserItems { $win.FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition) }
 $scroll=Get-ChooserItems|Where-Object {$_.Current.ClassName -eq 'ScrollViewer'}|Select-Object -First 1
 $pattern=$scroll.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern)
 if(!$pattern.Current.VerticallyScrollable){throw "Cannot scroll"}
 $pattern.SetScrollPercent(-1,100)
 Start-Sleep -Milliseconds 600
 if($pattern.Current.VerticalScrollPercent -lt 99){throw "Scroll failed"}
 "PASS scroll to end"
 $pattern.SetScrollPercent(-1,0)
 Start-Sleep -Milliseconds 400
 $btn=Get-ChooserItems|Where-Object {$_.Current.Name -eq 'To Jpg' -and $_.Current.ClassName -eq 'Button'}|Select-Object -First 1
 $btn.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
 Start-Sleep 3
 if(@(Get-ChildItem $env:FC_TEST_HOME -Filter *.jpg).Count -ne 2){throw "Missing outputs"}
 "PASS two selected files converted"
}finally{
 if(!$proc.HasExited){$proc.Refresh();$null=$proc.CloseMainWindow();if(!$proc.WaitForExit(4000)){Stop-Process -Id $proc.Id}}
}
