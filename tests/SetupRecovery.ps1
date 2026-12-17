param([string]$InstalledVersion,[ValidateSet('Lite','Full')][string]$Edition='Lite')
$ErrorActionPreference='Stop'
Push-Location "$PSScriptRoot/../Installer"
try {
$version=if($InstalledVersion){[version]$InstalledVersion}else{[version]'0.0.0.0'}
@"
using System;
using System.Windows.Forms;
[assembly:System.Reflection.AssemblyVersion("$version")]
class Probe {
    static void Check(bool pass,string what){
        if(!pass){Console.WriteLine("FAIL "+what);Environment.Exit(1);}
        Console.WriteLine("PASS "+what);
    }
    [STAThread] static void Main(){
        int calls=0, waits=0, probes=0;
        int rc=Setup.Retry(()=>++probes<3,()=>++calls==1?1618:0,ms=>false,()=>waits++);
        Check(rc==0 && calls==2 && waits==2 && probes==4,"busy then MSI 1618 then success");
        Check(Setup.Retry(()=>true,()=>{throw new Exception();},ms=>ms>0,()=>{})==1602,"cancel without running MSI");
        Check(Setup.Retry(()=>false,()=>1603,ms=>false,()=>{})==1603,"do not retry other failures");
        foreach(string lang in new[]{"zh-CN","en-US"}){
            System.Threading.Thread.CurrentThread.CurrentUICulture=new System.Globalization.CultureInfo(lang);
            using(var w=new Wizard(false,false)){
                w.Show();Application.DoEvents();
                Check(w.Repair==$(($InstalledVersion.Length -gt 0).ToString().ToLower()),"same edition/version "+lang);
                if(w.Repair){
                    Check(((Button)w.AcceptButton).Text==(lang=="zh-CN"?"修复安装":"Repair"),"repair button");
                    Check(Setup.SameVersion(Setup.Existing(false)==null,"$Edition"=="Lite"?"Full":"Lite")==false,"other edition");
                }
                foreach(int n in new[]{1618,1603,1605,1619,1625,1638,112,5})
                    if(!w.Explain(n).Contains(n.ToString()) || (w.Explain(n)[0]>127)!=(lang=="zh-CN"))throw new Exception("message "+n);
                w.Waiting();Application.DoEvents();
                Check(w.AccessibleName.Contains(lang=="zh-CN"?"自动继续":"automatically"),"waiting and localized messages");
                w.Close();
            }
        }
    }
}
"@ | Set-Content bin/RecoveryProbe.cs -Encoding utf8
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:exe /main:Probe /platform:x64 "/define:$Edition" /resource:..\src\App\Logo.svg,Logo.svg /resource:..\src\App\App.ico,App.ico /out:bin\RecoveryProbe.exe Setup.cs MenuTrust.cs LogoArt.cs "bin\Count$Edition.cs" bin\RecoveryProbe.cs
if($LASTEXITCODE){throw 'Compile failed'}
& ./bin/RecoveryProbe.exe
if($LASTEXITCODE){throw 'Probe failed'}
}finally{Pop-Location}
