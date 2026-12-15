param([string]$Exe,[string]$Screens)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Drawing
Add-Type 'using System; using System.Runtime.InteropServices;public class Snapshot { [DllImport("user32.dll")]public static extern bool PrintWindow(IntPtr hwnd,IntPtr dc,int flags);[DllImport("user32.dll")]public static extern bool SetProcessDPIAware(); }'
$null=[Snapshot]::SetProcessDPIAware()
$env:FC_TEST_HOME=[IO.Directory]::CreateDirectory((Join-Path $env:TEMP ("fc-pages-"+[Guid]::NewGuid()))).FullName
$null=[IO.Directory]::CreateDirectory($Screens)
$proc=Start-Process -WindowStyle Hidden -FilePath $Exe -PassThru
try{
 Start-Sleep 4
 $proc.Refresh()
 $win=[System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
 function Get-Items { $win.FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition) }
 $tabs=@(Get-Items | Where-Object {$_.Current.ClassName -like "*NavigationViewItem"})
 if($tabs.Count -lt 5){Get-Items|Select-Object -First 20|ForEach-Object {$_.Current.ClassName+" "+$_.Current.Name};throw 'Navigation not found'}
 foreach($i in 0..4){
  $tab=$tabs[$i]
  $tab.Current.Name
  if($i -ne 0){
   $pat=$null
   if($tab.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern,[ref]$pat)){$pat.Select()}
   else{$tab.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()}
  }
  Start-Sleep -Milliseconds 850
  if($proc.HasExited){throw 'Unexpected exit'}
  $rect=$win.Current.BoundingRectangle
  $img=New-Object Drawing.Bitmap ([int]$rect.Width),([int]$rect.Height)
  $g=[Drawing.Graphics]::FromImage($img)
  $dc=$g.GetHdc()
  $null=[Snapshot]::PrintWindow($proc.MainWindowHandle,$dc,2)
  $g.ReleaseHdc($dc);$g.Dispose()
  $img.Save((Join-Path $Screens "page-$i.png"),[Drawing.Imaging.ImageFormat]::Png)
  $img.Dispose()
  (Get-Items | ForEach-Object {$_.Current.Name}|Where-Object {$_}|Select-Object -Last 5) -join ' '
 }
}finally{
 if(!$proc.HasExited){$null=$proc.CloseMainWindow(); if(!$proc.WaitForExit(4000)){Stop-Process -Id $proc.Id}}
}
