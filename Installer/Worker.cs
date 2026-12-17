using System.Diagnostics;
using System.IO;
using System;

// Windows Installer launches this embedded GUI-subsystem executable for deferred actions.
internal static class Worker
{
    static int Main(string[] args)
    {
        if (args.Length != 2) return 87;
        string exe, options;
        switch (args[0])
        {
            case "CheckCancel":
                Guid id;
                if(!Guid.TryParseExact(args[1],"N",out id))return 87;
                try{
                    using(var request=System.Threading.EventWaitHandle.OpenExisting(@"Global\FileConverter.Cancel."+id.ToString("N")))
                        return request.WaitOne(0)?1602:0;
                }catch(Exception){return 1603;}
            case "AddIdentity":
                exe = @"WindowsPowerShell\v1.0\powershell.exe";
                string subject=Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(ShellIdentity.Publisher));
                string script=@"$ErrorActionPreference='Stop'
if ([Environment]::OSVersion.Version.Build -lt 22000 -and [int](Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion').CurrentBuildNumber -lt 22000){exit 0}
$root=(Get-Location).Path.TrimEnd('\')
try {
    if(Test-Path -LiteralPath '.\DeveloperIdentity\AppxManifest.xml'){
        Add-AppxPackage -Register (Join-Path $root 'DeveloperIdentity\AppxManifest.xml') -ExternalLocation $root
    }else{
        $file=Join-Path $root 'Identity.msix'
        $expected='" + MenuTrust.Thumbprint + @"'
        if($expected){
            $sig=Get-AuthenticodeSignature -LiteralPath $file
            if($sig.Status -ne 'Valid' -or $sig.SignerCertificate.Thumbprint -ne $expected){throw 'Invalid menu signature'}
        }
        Add-AppxPackage -Path $file -ExternalLocation $root
    }
    $publisher=[Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('" + subject + @"'))
    $manager=[Windows.Management.Deployment.PackageManager,Windows.Management.Deployment,ContentType=WindowsRuntime]::new()
    $name='weskongxing.FileConverter'
    $current=$manager.FindPackagesForUser('',$name,$publisher) | Where-Object {
        $_.Status.VerifyIsOK() -and $_.EffectiveExternalLocation.Path.TrimEnd('\') -eq $root
    }
    if(!$current){throw 'Registration not verified'}
    $dev='CN=weskongxing.FileConverter'
    if($publisher -ne $dev){
        foreach($old in $manager.FindPackagesForUser('',$name,$dev)){
            if($old.EffectiveExternalLocation.Path.TrimEnd('\') -eq (Split-Path $root -Parent)){
                Remove-AppxPackage -Package $old.Id.FullName
            }
        }
    }
}catch{
    $_ | Out-String | Set-Content -Encoding UTF8 (Join-Path $env:TEMP 'FileConverter-Registration.log')
    exit 1
}";
                options="-NoProfile -NonInteractive -WindowStyle Hidden -EncodedCommand "+
                    Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script));
                break;
            case "RemoveIdentity":
                exe = @"WindowsPowerShell\v1.0\powershell.exe";
                options = ShellIdentity.RemoveCommand();
                break;
            case "CompactBinaries":
                exe = @"compact.exe";
                options = @"/C /EXE:LZX /I /Q ffmpeg.exe Magick.Native-Q16-x64.dll gsdll64.dll Microsoft.ui.xaml.dll Microsoft.UI.Xaml.Controls.dll WinUIEdit.dll ExcelApi.dll WordApi.dll FileConverter*.pri Microsoft.UI.Xaml.Controls.pri";
                break;
            default: return 87;
        }
        try
        {
            var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, exe), options) {
                WorkingDirectory = args[0]=="RemoveIdentity" ? Environment.SystemDirectory : args[1], UseShellExecute = false, CreateNoWindow = true
            };
            using (var child = Process.Start(start))
            {
                child.WaitForExit();
                if(child.ExitCode==0 && args[0]=="RemoveIdentity")MenuTrust.Change(false);
                if(child.ExitCode==0 && args[0]=="AddIdentity" && MenuTrust.Enabled){
                    try{MenuTrust.RetirePrevious();}
                    catch(Exception ex){
                        // Registration has committed. Preserve trust and retry cleanup on repair.
                        try{File.WriteAllText(Path.Combine(Path.GetTempPath(),"FileConverter-Trust.log"),ex.Message);}catch(IOException){}
                    }
                }
                return child.ExitCode;
            }
        }
        catch (Exception) { return 1603; }
    }
}
