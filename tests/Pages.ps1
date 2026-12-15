param([string]$Exe,[string]$Screens,[switch]$Grouped)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Drawing
Add-Type 'using System; using System.Runtime.InteropServices;public class Snapshot { [DllImport("user32.dll")]public static extern bool PrintWindow(IntPtr hwnd,IntPtr dc,int flags);[DllImport("user32.dll")]public static extern bool SetProcessDPIAware(); }'
$null=[Snapshot]::SetProcessDPIAware()
$env:FC_TEST_HOME=[IO.Directory]::CreateDirectory((Join-Path $env:TEMP ("fc-pages-"+[Guid]::NewGuid()))).FullName
$null=[IO.Directory]::CreateDirectory($Screens)
$opts=@{}
if($Grouped){
 foreach($id in 1,2){Copy-Item Installer/Identity/Logo.png "$env:FC_TEST_HOME/$id.png"}
 $opts.ArgumentList='"'+$env:FC_TEST_HOME+'\1.png" "'+$env:FC_TEST_HOME+'\2.png"'
}
$proc=Start-Process -WindowStyle Hidden -FilePath $Exe -PassThru @opts
try{
 Start-Sleep 4
 $proc.Refresh()
 $win=[System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
 function Get-Items { $win.FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition) }
 $tabs=@(Get-Items | Where-Object {$_.Current.ClassName -like "*NavigationViewItem"})
 if($tabs.Count -lt 5){Get-Items|Select-Object -First 20|ForEach-Object {$_.Current.ClassName+" "+$_.Current.Name};throw 'Navigation not found'}
 $order=0,1,2,4,3
 if($Grouped){$order=@(0)}
 foreach($i in $order){
  $tab=$tabs[$i]
  $tab.Current.Name
  if($i -ne 0){
   $pat=$null
   if($tab.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern,[ref]$pat)){$pat.Select()}
   else{$tab.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()}
  }
  Start-Sleep -Milliseconds 850
  if($proc.HasExited){throw 'Unexpected exit'}
  if($i -eq 4){
   $toggle=Get-Items|Where-Object {$_.Current.Name -eq "复制转换结果" -and $_.Current.ClassName -eq "ToggleSwitch"}|Select-Object -First 1
   $file="$env:FC_TEST_HOME/Settings.user.xml"
   $before=[IO.File]::ReadAllText($file)
   $toggle.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle()
   Start-Sleep -Milliseconds 500
   if([IO.File]::ReadAllText($file) -eq $before){throw "Settings did not persist"}
   'PASS settings persisted without saving'
  }
  if($i -eq 3 -and !(Get-Items|Where-Object {$_.Current.Name -eq "使用帮助"})){throw 'About dialog missing'}
  $rect=$win.Current.BoundingRectangle
  $img=New-Object Drawing.Bitmap ([int]$rect.Width),([int]$rect.Height)
  $g=[Drawing.Graphics]::FromImage($img)
  $dc=$g.GetHdc()
  $null=[Snapshot]::PrintWindow($proc.MainWindowHandle,$dc,2)
  $g.ReleaseHdc($dc);$g.Dispose()
  $name=if($Grouped){"group.png"}else{"page-$i.png"}
  $img.Save((Join-Path $Screens $name),[Drawing.Imaging.ImageFormat]::Png)
  $img.Dispose()
  if($Grouped){
   $boxes=@(Get-Items|Where-Object {$_.Current.ClassName -eq "ComboBox"})
   if($boxes.Count -ne 3){throw "Expected three format selectors, got $($boxes.Count)"}
   function Select-Format($box,$index){
    $box.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    Start-Sleep -Milliseconds 450
    $choices=@(Get-Items|Where-Object {$_.Current.ClassName -eq "ComboBoxItem"})
    $choices[$index].GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    Start-Sleep -Milliseconds 450
   }
   function Selected-Name($box){$box.GetCurrentPattern([System.Windows.Automation.SelectionPattern]::Pattern).Current.GetSelection()[0].Current.Name}
   $old=Selected-Name $boxes[2]
   Select-Format $boxes[1] 1
   if((Selected-Name $boxes[0]) -ne '自定义' -or (Selected-Name $boxes[2]) -ne $old){throw 'Edit leaked'}
   Select-Format $boxes[0] 2
   if((Selected-Name $boxes[1]) -ne (Selected-Name $boxes[2])){throw 'Group selection failed'}
   'PASS per-file isolation + group reset'
  }
  (Get-Items | ForEach-Object {$_.Current.Name}|Where-Object {$_}|Select-Object -Last 5) -join ' '
 }
}finally{
 if(!$proc.HasExited){$null=$proc.CloseMainWindow(); if(!$proc.WaitForExit(4000)){Stop-Process -Id $proc.Id}}
}
