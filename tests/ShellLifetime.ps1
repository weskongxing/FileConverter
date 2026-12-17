param([Parameter(Mandatory)][string]$Exe,[int]$Cycles=3)
$ErrorActionPreference='Stop'
$child=Join-Path (Split-Path $Exe) 'App/FileConverter.App.exe'
if(Test-Path $child){$Exe=$child}
# Use the real registered surrogate without invoking a command or touching personal settings.
Add-Type @'
using System;
using System.Text;
using System.Runtime.InteropServices;
public static class LifetimeProbe {
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int GetPackageFullName(IntPtr h, ref uint size, StringBuilder name);
    [DllImport("ole32.dll")]
    static extern int CoCreateInstance(ref Guid cls,IntPtr outer,uint context,ref Guid iid,out IntPtr obj);
    public static string Package(IntPtr h){
        uint size=256;
        var name=new StringBuilder((int)size);
        int rc=GetPackageFullName(h,ref size,name);
        if(rc==15700)return "unpackaged";
        if(rc!=0)throw new System.ComponentModel.Win32Exception(rc);
        return name.ToString();
    }
    public static void Activate(){
        var cls=new Guid("49C80154-91CB-4235-89B3-3961765A77AB");
        var iid=new Guid("00000000-0000-0000-C000-000000000046");
        IntPtr obj;
        Marshal.ThrowExceptionForHR(CoCreateInstance(ref cls,IntPtr.Zero,4,ref iid,out obj));
        Marshal.Release(obj);
    }
}
'@
$env:FC_TEST_HOME=[IO.Directory]::CreateDirectory((Join-Path $env:TEMP ("fc-lifetime-"+[Guid]::NewGuid()))).FullName
$proc=Start-Process -WindowStyle Hidden -FilePath $Exe -ArgumentList '--settings' -PassThru
try{
    $null=$proc.Handle
    Start-Sleep 4
    $identity=[LifetimeProbe]::Package($proc.Handle)
    "PID $($proc.Id) package $identity"
    foreach($i in 1..$Cycles){
        $failure=$null
        try{[LifetimeProbe]::Activate()}catch{$failure=$_}
        if($proc.WaitForExit(2000)){throw "Exited during COM activation $i with code $($proc.ExitCode)"}
        if($failure){throw $failure}
        $proc.Refresh()
        if(!$proc.Responding -or !$proc.MainWindowHandle){throw 'Unresponsive main window'}
        "PASS registered shell activation $i"
    }
    if($identity -ne 'unpackaged'){throw 'The app shares the extension identity'}
}finally{
    if(!$proc.HasExited){$null=$proc.CloseMainWindow();$null=$proc.WaitForExit(5000)}
}
