param([string]$Exe,[string]$Screens)
$ErrorActionPreference='Stop'
$child=Join-Path (Split-Path $Exe) 'App/FileConverter.App.exe'
if(Test-Path $child){$Exe=$child}
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition 'using System;using System.Runtime.InteropServices;public class TrayClick {
[DllImport("user32.dll")]public static extern int GetWindowLongW(IntPtr hwnd,int n);
[DllImport("user32.dll")]public static extern bool GetClientRect(IntPtr hwnd,out System.Drawing.Rectangle r);
[DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hwnd,int msg,int w,int l);
[DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hwnd,IntPtr dc,int flags);
[DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
}'
$null=[TrayClick]::SetProcessDPIAware()
$env:FC_TEST_HOME=[IO.Directory]::CreateDirectory((Join-Path $env:TEMP ("fc-tray-"+[Guid]::NewGuid()))).FullName
$null=[IO.Directory]::CreateDirectory($Screens)
foreach($theme in 'Light','Dark'){
    $xml=[xml](Get-Content (Join-Path (Split-Path $Exe) Settings.default.xml) -Raw)
    $node=$xml.CreateElement('Theme')
    $node.InnerText=$theme
    $null=$xml.DocumentElement.AppendChild($node)
    $xml.Save("$env:FC_TEST_HOME/Settings.user.xml")
    $p=Start-Process $Exe -WindowStyle Hidden -PassThru
    try{
        Start-Sleep 4
        $p.Refresh()
        foreach($attempt in 1..3){
            if(![TrayClick]::PostMessage($p.MainWindowHandle,0x8041,1,0x205)){throw 'Tray callback failed'}
            Start-Sleep 1
            $cond=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ProcessIdProperty,$p.Id)
            $windows=[System.Windows.Automation.AutomationElement]::RootElement.FindAll([System.Windows.Automation.TreeScope]::Children,$cond)
            $menu=$windows|Where-Object {$_.Current.BoundingRectangle.Width -lt 450 -and $_.Current.BoundingRectangle.Width -gt 80}|Select-Object -First 1
            if($menu){break}
        }
        if(!$menu){
            $windows|ForEach-Object {"Window $($_.Current.Name) $($_.Current.BoundingRectangle)"}
            $p.Refresh()
            "Process exited $($p.HasExited)"
            Get-ChildItem $env:FC_TEST_HOME -Filter *.log|ForEach-Object {Get-Content $_.FullName -First 6}
            throw 'No tray menu'
        }
        $r=$menu.Current.BoundingRectangle
        $hwnd=[IntPtr]$menu.Current.NativeWindowHandle
        $rect=New-Object Drawing.Rectangle
        $null=[TrayClick]::GetClientRect($hwnd,[ref]$rect)
        "Style {0:X} ex {1:X} frame {2} client {3}" -f [TrayClick]::GetWindowLongW($hwnd,-16),[TrayClick]::GetWindowLongW($hwnd,-20),$r,$rect
        if($r.Width -ne $rect.Width -or $r.Height -ne $rect.Height){throw "Unexpected tray border"}
        $bmp=[Drawing.Bitmap]::new([int]$r.Width,[int]$r.Height)
        $g=[Drawing.Graphics]::FromImage($bmp)
        $dc=$g.GetHdc()
        $null=[TrayClick]::PrintWindow([IntPtr]$menu.Current.NativeWindowHandle,$dc,2)
        $g.ReleaseHdc($dc)
        $bmp.Save("$Screens/tray-$theme.png",[Drawing.Imaging.ImageFormat]::Png)
        $g.Dispose();$bmp.Dispose()
        $buttons=$menu.FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition)|Where-Object {$_.Current.ClassName -eq 'Button'}
        $buttons|ForEach-Object {$_.Current.Name}
        if($buttons.Count -ne 3){throw 'Expected three actions'}
        $top=$buttons[0].Current.BoundingRectangle.Top-$r.Top
        $bottom=$r.Bottom-$buttons[-1].Current.BoundingRectangle.Bottom
        "Menu padding $top / $bottom"
        if([Math]::Abs($top-$bottom) -gt 1){throw 'Asymmetric tray padding'}
        $buttons[-1].GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
        if(!$p.WaitForExit(4000)){throw 'Exit failed'}
    }finally{if(!$p.HasExited){$null=$p.CloseMainWindow()}}
}
