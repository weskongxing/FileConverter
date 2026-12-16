param([Parameter(Mandatory)][string]$Exe,[switch]$Remove,[string]$Destination,[switch]$Machine)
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
 while(!$p.HasExited){
    [Windows.Forms.Application]::DoEvents()
    Start-Sleep -Milliseconds 80
    if($clock.Elapsed.TotalSeconds -gt 180){throw 'Setup timeout'}
    $p.Refresh()
    if($p.MainWindowHandle -eq [IntPtr]::Zero){continue}
    $w=[System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle)
    $all=$w.FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition)
    if(!$started -and !$Remove -and ($Destination -or $Machine)){
        $scope=$all|Where-Object {$_.Current.Name -like '全局安装*' -or $_.Current.Name -like 'All users*'}|Select-Object -First 1
        $edit=$all|Where-Object {$_.Current.ClassName -like '*.EDIT.*'}|Select-Object -First 1
        if(!$scope -or !$edit){continue}
        $null=[ConsoleMonitor]::PostMessage([IntPtr]$scope.Current.NativeWindowHandle,245,[IntPtr]::Zero,[IntPtr]::Zero)
        Start-Sleep -Milliseconds 400
        $value=$edit
        if(!$value.Current.Name.StartsWith($env:ProgramFiles)){throw "Wrong machine path $($value.Current.Name)"}
        if(!$Machine){
            $user=$all|Where-Object {$_.Current.Name -in '为我安装','Just for me'}|Select-Object -First 1
            $null=[ConsoleMonitor]::PostMessage([IntPtr]$user.Current.NativeWindowHandle,245,[IntPtr]::Zero,[IntPtr]::Zero)
            Start-Sleep -Milliseconds 400
        }
        if($Destination){$null=[ConsoleMonitor]::SendMessage([IntPtr]$edit.Current.NativeWindowHandle,12,[IntPtr]::Zero,$Destination)}
        "Target $($value.Current.Name)"
    }
    $button=$all | Where-Object {$_.Current.IsEnabled -and $_.Current.Name -in '安装','卸载','Install','Uninstall','完成','Finish'} |Select-Object -First 1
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
 "Exit=$($p.ExitCode) console shows=$([ConsoleMonitor]::Count)"
 if(!$started -or $p.ExitCode -ne 0 -or [ConsoleMonitor]::Count){throw 'Interactive setup failed'}
}finally{$null=[ConsoleMonitor]::UnhookWinEvent($hook)}
