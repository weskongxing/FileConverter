param([int]$CancelAt=0,[Parameter(Mandatory)][string]$Exe,[switch]$Repair,[switch]$Remove,[string]$Destination,[switch]$Machine)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type 'using System;
using System.Runtime.InteropServices;
using System.Text;
public static class ConsoleMonitor {
 delegate void Callback(IntPtr h,uint e,IntPtr hwnd,int obj,int child,uint thread,uint time);
 [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min,uint max,IntPtr m,Callback cb,uint pid,uint tid,uint flags);
 [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr h);
 [DllImport("user32.dll")] static extern int GetClassName(IntPtr hwnd,StringBuilder s,int count);
 static Callback callback=OnShow;
 [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hwnd,int msg,IntPtr w,IntPtr l);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,string text);
 public static int Count;
 static void OnShow(IntPtr h,uint e,IntPtr hwnd,int obj,int child,uint thread,uint time){
    if(obj!=0)return;
    var s=new StringBuilder(128);
    GetClassName(hwnd,s,128);
    if(s.ToString()=="ConsoleWindowClass" || s.ToString()=="CASCADIA_HOSTING_WINDOW_CLASS")Count++;
 }
 public static IntPtr Begin(){return SetWinEventHook(0x8002,0x8002,IntPtr.Zero,callback,0,0,0);}
}'
$hook=[ConsoleMonitor]::Begin()
if(!$hook.ToInt64()){throw 'Cannot monitor windows'}
try{
 $arg=if($Remove){'/uninstall'}else{''}
 $p=[Diagnostics.Process]::Start($Exe,$arg)
 $clock=[Diagnostics.Stopwatch]::StartNew()
 $started=$false
 $lastProgress=0
 while(!$p.HasExited){
    [Windows.Forms.Application]::DoEvents()
    Start-Sleep -Milliseconds 80
    if($clock.Elapsed.TotalSeconds -gt 180){throw 'Setup timeout'}
    $p.Refresh()
    if($p.MainWindowHandle -eq [IntPtr]::Zero){continue}
    $w=[System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle)
    $all=$w.FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition)
    if($started){
        $bar=$all|Where-Object {$_.Current.ClassName -like '*PROGRESS*'}|Select-Object -First 1
        if($bar){
            $value=[ConsoleMonitor]::SendMessage([IntPtr]$bar.Current.NativeWindowHandle,1032,[IntPtr]::Zero,$null).ToInt32()
            if($value -gt 0 -and $value -lt 98 -and !$Remove -and !$clicked){
                if($all|Where-Object {$_.Current.Name -in '安装','Install' -and !$_.Current.IsOffscreen}){throw 'Install action still visible'}
                $cancel=$all|Where-Object {$_.Current.Name -in '取消','Cancel' -and $_.Current.IsEnabled}|Select-Object -First 1
                if(!$cancel){throw 'Missing Cancel'}
                if($CancelAt -and $value -ge $CancelAt){
                    $clicked=[ConsoleMonitor]::PostMessage([IntPtr]$cancel.Current.NativeWindowHandle,245,[IntPtr]::Zero,[IntPtr]::Zero)
                    "Requested cancellation at $value"
                }
            }
            if($value -gt $lastProgress){ if($value -gt 10 -and $value -lt 100){$intermediate=$true};$lastProgress=$value }
        }
    }
    if(!$started -and !$Remove -and !$Repair){
        $custom=$all|Where-Object {$_.Current.Name -in '自定义安装','Custom installation'}|Select-Object -First 1
        if(!$custom){continue}
        $scope=$all|Where-Object {$_.Current.Name -like '为所有用户安装*' -or $_.Current.Name -like 'Install for all users*'}|Select-Object -First 1
        $user=$all|Where-Object {$_.Current.Name -in '为我安装','Just for me'}|Select-Object -First 1
        if(!($user.Current.BoundingRectangle.Bottom -le $scope.Current.BoundingRectangle.Top -and
             $scope.Current.BoundingRectangle.Bottom -le $custom.Current.BoundingRectangle.Top)){throw 'Expected three rows'}
        foreach($choice in @($user,$custom,$scope,$user)){
            $null=[ConsoleMonitor]::PostMessage([IntPtr]$choice.Current.NativeWindowHandle,245,[IntPtr]::Zero,[IntPtr]::Zero)
            Start-Sleep -Milliseconds 300
            $visible=$w.FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition)
            $edit=$visible|Where-Object {$_.Current.ClassName -like '*.EDIT.*' -and !$_.Current.IsOffscreen}|Select-Object -First 1
            $browse=$visible|Where-Object {$_.Current.Name -like '浏览*' -or $_.Current.Name -like 'Browse*'}|Select-Object -First 1
            $show=$choice -eq $custom
            if(([bool]$edit -ne $show) -or ([bool]$browse -ne $show)){throw "Wrong folder visibility for $($choice.Current.Name)"}
            if($show -and $Destination){
                $null=[ConsoleMonitor]::SendMessage([IntPtr]$edit.Current.NativeWindowHandle,12,[IntPtr]::Zero,$Destination)
                break
            }
            if($Machine -and $choice -eq $scope){break}
        }
    }
    $actions=if($Repair){@('修复安装','Repair','完成','Finish')}else{@('安装','卸载','Install','Uninstall','完成','Finish')}
    $button=$all | Where-Object {$_.Current.IsEnabled -and $_.Current.Name -in $actions} |Select-Object -First 1
    if(!$button){continue}
    $finish=$button.Current.Name -in '完成','Finish'
    if(!$started -or $finish){
      $button.Current.Name
      if(![ConsoleMonitor]::PostMessage([IntPtr]$button.Current.NativeWindowHandle,245,[IntPtr]::Zero,[IntPtr]::Zero)){throw 'Click failed'}
      $started=$true
      if($finish){$null=$p.WaitForExit(3000);break}
    }
 }
 [Windows.Forms.Application]::DoEvents()
 if(!$Remove -and !$intermediate){throw "No intermediate installation progress"}
 "Progress $lastProgress"
 "Exit=$($p.ExitCode) console shows=$([ConsoleMonitor]::Count)"
 if($CancelAt -and $clicked -and $p.ExitCode -eq 1602 -and ![ConsoleMonitor]::Count){return}
 if($CancelAt -or !$started -or $p.ExitCode -ne 0 -or [ConsoleMonitor]::Count){throw 'Interactive setup failed'}
}finally{$null=[ConsoleMonitor]::UnhookWinEvent($hook)}
