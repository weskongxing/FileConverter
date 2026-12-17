param([string]$Exe,[string]$Screens,[switch]$Grouped,[switch]$Appearance,[switch]$Numeric,[switch]$Switches,[switch]$Folder)
$ErrorActionPreference='Stop'
$child=Join-Path (Split-Path $Exe) 'App/FileConverter.App.exe'
if(Test-Path $child){$Exe=$child}
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Drawing
Add-Type 'using System; using System.Runtime.InteropServices;public class Snapshot { [DllImport("user32.dll")]public static extern bool PrintWindow(IntPtr hwnd,IntPtr dc,int flags);[DllImport("user32.dll")]public static extern bool SetProcessDPIAware(); }'
$null=[Snapshot]::SetProcessDPIAware()
$env:FC_TEST_HOME=[IO.Directory]::CreateDirectory((Join-Path $env:TEMP ("fc-pages-"+[Guid]::NewGuid()))).FullName
$null=[IO.Directory]::CreateDirectory($Screens)
$opts=@{}
if($Folder){$Grouped=$true}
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
 if($Appearance -or $Numeric -or $Switches){$order=@(4)}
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
  if($i -eq 4 -and !$Numeric){
   $toggle=Get-Items|Where-Object {$_.Current.Name -eq "复制转换结果" -and $_.Current.ClassName -eq "ToggleSwitch"}|Select-Object -First 1
   $file="$env:FC_TEST_HOME/Settings.user.xml"
   $before=[IO.File]::ReadAllText($file)
   $toggle.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle()
   Start-Sleep -Milliseconds 500
   if([IO.File]::ReadAllText($file) -eq $before){throw "Settings did not persist"}
   'PASS settings persisted without saving'
  }
  if($Numeric){
   Add-Type 'using System; using System.Runtime.InteropServices;public class ProbeClick{
   [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(long p);
   [DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr h,uint flag);
   [DllImport("user32.dll")]static extern bool SetCursorPos(int x,int y);
   [DllImport("user32.dll")]static extern bool GetCursorPos(out long p);
   [DllImport("user32.dll")]static extern void mouse_event(uint flags,uint x,uint y,uint data,UIntPtr extra);
   public static void Click(IntPtr h,int x,int y){
     long point;GetCursorPos(out point);
     if(GetAncestor(WindowFromPoint(((long)y<<32)|(uint)x),2)!=h)throw new Exception("Test area covered");
     SetCursorPos(x,y);mouse_event(6,0,0,0,UIntPtr.Zero);SetCursorPos((int)point,(int)(point>>32));
   }}'
   $file="$env:FC_TEST_HOME/Settings.user.xml"
   Get-Items | Where-Object {$_.Current.ClassName -match 'Number|TextBox|Spinner'}|ForEach-Object {$_.Current.ClassName+" "+$_.Current.Name+" "+$_.Current.BoundingRectangle}
   $number=Get-Items|Where-Object {$_.Current.ClassName -match 'NumberBox|TextBox|Spinner'}|Select-Object -First 1
   $r=$number.Current.BoundingRectangle
   [ProbeClick]::Click($proc.MainWindowHandle,($r.X+15),($r.Y+15))
   Start-Sleep -Milliseconds 300
   $focus=[System.Windows.Automation.AutomationElement]::FocusedElement
   if($focus.Current.ProcessId -ne $proc.Id){throw 'Focus outside test window'}
   $focus.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('7')
   [ProbeClick]::Click($proc.MainWindowHandle,($r.X-40),($r.Y+15))
   Start-Sleep -Milliseconds 600
   if($focus.Current.HasKeyboardFocus){throw 'Number retained focus'}
   if(([xml][IO.File]::ReadAllText($file)).Settings.MaximumNumberOfSimultaneousConversions -ne '7'){throw 'Value not committed'}
   'PASS click outside saves value and clears focus'
  }
  if($Appearance){
   function Select-Setting($index,$item){
    $box=@(Get-Items|Where-Object {$_.Current.ClassName -eq 'ComboBox'})[$index]
    if(!$box){Get-Items|Select-Object -First 35|ForEach-Object {$_.Current.ClassName+" "+$_.Current.Name};throw 'No combo'}
    $box.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    Start-Sleep -Milliseconds 300
    $options=@(Get-Items|Where-Object {$_.Current.ClassName -eq 'ComboBoxItem'})
    try{$options[$item].GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()}
    catch [System.Windows.Automation.ElementNotAvailableException]{Write-Verbose 'Selection rebuilt settings controls'}
    Start-Sleep -Milliseconds 700
    if($proc.HasExited){throw "App exited on setting $index"}
   }
   foreach($index in 1,2,3,4,0){
    Select-Setting 2 $index
    $material=([xml][IO.File]::ReadAllText($file)).Settings.Material
    if($material -ne @("Mica","MicaAlt","Acrylic","Thin","Solid")[$index]){throw "Material mismatch $material"}
    "PASS $material"
   }
   Select-Setting 1 1
   Select-Setting 0 2
   if(!(Get-Items|Where-Object {$_.Current.Name -eq "Appearance and layout"})){throw 'Localization failed'}
   "PASS English"
   $button=Get-Items|Where-Object {$_.Current.Name -eq "Accent color" -and $_.Current.ClassName -eq 'Button'}|Select-Object -First 1
   $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
   Start-Sleep -Seconds 1
   Get-Items|Where-Object {$_.Current.ClassName -match 'Color|Dialog|ToggleSwitch'}|ForEach-Object {$_.Current.ClassName+' '+$_.Current.Name}
   if(!(Get-Items|Where-Object {$_.Current.Name -eq 'Apply'})){throw 'Color picker dialog missing'}
   'PASS picker'
  }
  if($i -eq 3 -and !(Get-Items|Where-Object {$_.Current.Name -eq "https://github.com/weskongxing/FileConverter"})){throw 'About dialog missing'}
  if($Folder){
   $options=@(Get-Items|Where-Object {$_.Current.Name -eq "参数" -and $_.Current.ClassName -eq "Button"})
   $options[1].GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
   Start-Sleep -Seconds 1
   if(!(Get-Items|Where-Object {$_.Current.Name -eq '输出目录'})){throw 'Missing output directory'}
  }
  if($Switches){
   $scroll=Get-Items|Where-Object {$_.Current.ClassName -eq 'ScrollViewer' -and $_.Current.BoundingRectangle.Width -gt 480}|Select-Object -First 1
   $scroll.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern).SetScrollPercent(-1,100)
   Start-Sleep -Milliseconds 800
  }
  $rect=$win.Current.BoundingRectangle
  $img=New-Object Drawing.Bitmap ([int]$rect.Width),([int]$rect.Height)
  $g=[Drawing.Graphics]::FromImage($img)
  $dc=$g.GetHdc()
  $null=[Snapshot]::PrintWindow($proc.MainWindowHandle,$dc,2)
  $g.ReleaseHdc($dc);$g.Dispose()
  $name=if($Folder){"folder.png"}elseif($Switches){"switches.png"}elseif($Appearance){"picker.png"}elseif($Grouped){"group.png"}else{"page-$i.png"}
  $img.Save((Join-Path $Screens $name),[Drawing.Imaging.ImageFormat]::Png)
  $img.Dispose()
  if($Appearance){
   $follow=Get-Items|Where-Object {$_.Current.ClassName -eq 'ToggleSwitch' -and $_.Current.Name -eq 'System'}|Select-Object -First 1
   $toggleColor=$follow.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
   if($toggleColor.Current.ToggleState -eq "On"){$toggleColor.Toggle()}
   Start-Sleep -Milliseconds 300
   $apply=Get-Items|Where-Object {$_.Current.ClassName -eq 'Button' -and $_.Current.Name -eq 'Apply'}|Select-Object -First 1
   $apply.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
   Start-Sleep -Seconds 1
   if(([xml][IO.File]::ReadAllText($file)).Settings.Accent -notmatch '^#[0-9A-F]{6}$'){throw 'Accent not saved'}
   'PASS accent saved'
  }
  if($Folder){
   $editor=Get-Items|Where-Object {$_.Current.ClassName -eq "TextBox"}|Select-Object -First 1
   $editor.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue("$env:FC_TEST_HOME/redirect")
   foreach($label in '应用','开始转换'){
    $btn=Get-Items|Where-Object {$_.Current.Name -eq $label -and $_.Current.ClassName -eq 'Button'}|Select-Object -First 1
    $btn.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    Start-Sleep -Seconds 1
   }
   Start-Sleep 2
   if(!(Test-Path "$env:FC_TEST_HOME/redirect/1.gif") -or !(Test-Path "$env:FC_TEST_HOME/2.gif")){throw 'Per-file output paths failed'}
   'PASS isolated output directories'
  }
  if($Grouped -and !$Folder){
   $boxes=@(Get-Items|Where-Object {$_.Current.ClassName -eq "ComboBox"})
   if($boxes.Count -ne 3){throw "Expected three format selectors, got $($boxes.Count)"}
   function Select-Format($box,$index){
    if(!$box){Get-Items|Select-Object -First 35|ForEach-Object {$_.Current.ClassName+" "+$_.Current.Name};throw 'No combo'}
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
