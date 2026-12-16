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
                options = @"-NoProfile -NonInteractive -WindowStyle Hidden -Command ""$ErrorActionPreference='Stop'; if ((Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion').CurrentBuildNumber -lt '22000') { exit 0 }; $root=(Get-Location).Path; try { if (Test-Path -LiteralPath '.\DeveloperIdentity\AppxManifest.xml') { Add-AppxPackage -Register (Join-Path $root 'DeveloperIdentity\AppxManifest.xml') -ExternalLocation $root } else { Add-AppxPackage -Path (Join-Path $root 'Identity.msix') -ExternalLocation $root } } catch { $_ | Out-String | Set-Content -Encoding UTF8 (Join-Path $env:TEMP 'FileConverter-Registration.log'); exit 1 }""";
                break;
            case "RemoveIdentity":
                exe = @"WindowsPowerShell\v1.0\powershell.exe";
                options = @"-NoProfile -NonInteractive -WindowStyle Hidden -Command ""$ErrorActionPreference='Stop'; Get-AppxPackage -Name weskongxing.FileConverter | Where-Object { $_.Publisher -eq 'CN=weskongxing.FileConverter' } | Remove-AppxPackage""";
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
                WorkingDirectory = args[1], UseShellExecute = false, CreateNoWindow = true
            };
            using (var child = Process.Start(start))
            {
                child.WaitForExit();
                return child.ExitCode;
            }
        }
        catch (Exception) { return 1603; }
    }
}
