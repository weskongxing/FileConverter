using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Windows.Forms;

// Only the identity-signed build embeds a DER public certificate.
internal static class MenuTrust
{
    static readonly X509Certificate2 Certificate = ReadCertificate();
    static X509Certificate2 ReadCertificate()
    {
        using(var stream=typeof(MenuTrust).Assembly.GetManifestResourceStream("MenuTrust.cer"))
        {
            if(stream==null)return null;
            using(var buffer=new MemoryStream())
            {
                stream.CopyTo(buffer);
                return new X509Certificate2(buffer.ToArray());
            }
        }
    }

    static string Marker { get { return "FileConverter.Menu."+Certificate.Thumbprint; } }
    static X509Certificate2 Find()
    {
        using(var store=new X509Store(StoreName.TrustedPeople,StoreLocation.LocalMachine))
        {
            store.Open(OpenFlags.ReadOnly);
            foreach(var item in store.Certificates.Find(X509FindType.FindByThumbprint,Certificate.Thumbprint,false))
                if(Convert.ToBase64String(item.RawData)==Convert.ToBase64String(Certificate.RawData))return item;
            return null;
        }
    }

    internal static bool Enabled { get { return Certificate!=null; } }
    internal static string Thumbprint { get { return Certificate==null?"":Certificate.Thumbprint; } }

    // Only retire app-managed certificates after the new registration is verified.
    internal static void RetirePrevious()
    {
        if(!Enabled)return;
        using(var store=new X509Store(StoreName.TrustedPeople,StoreLocation.LocalMachine)){
            store.Open(OpenFlags.ReadOnly);
            foreach(var item in store.Certificates)
                if(item.Subject==Certificate.Subject && item.Issuer==item.Subject &&
                   item.Thumbprint!=Thumbprint && item.FriendlyName=="FileConverter.Menu."+item.Thumbprint)
                    Update(item,false,true);
        }
    }

    internal static DialogResult Ask(IWin32Window owner,bool zh)
    {
        if(Certificate==null || Find()!=null ||
            Convert.ToInt32(Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion","CurrentBuildNumber","0"))<22000)
            return DialogResult.No;
        string message=zh ?
            "为 Windows 11 现代右键菜单信任此自签名证书？\n\n选择“是”将公钥加入本机的“受信任人”，影响所有用户及此证书签署的其他软件。需要管理员授权。卸载时移除由本安装程序添加的信任。\n选择“否”仅安装经典菜单。选择“取消”退出安装。" :
            "Trust this self-signed certificate for the Windows 11 context menu?\n\nYes adds the public certificate to Local Machine Trusted People for all users. This also trusts other software signed with this certificate. Administrator approval is required. Setup removes the trust it added on uninstall.\nNo installs only the classic menu. Cancel stops setup.";
        return MessageBox.Show(owner,message+"\n\n"+Certificate.Subject+"\nSHA-1: "+Certificate.Thumbprint,
            "File Converter",MessageBoxButtons.YesNoCancel,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2);
    }

    internal static bool Missing { get { return Certificate!=null && Find()==null; } }

    internal static bool Change(bool add)
    {
        if(Certificate==null)return false;
        var existing=Find();
        if(add ? existing!=null : existing==null || existing.FriendlyName!=Marker)return false;
        return Update(Certificate,add,false);
    }

    static bool Update(X509Certificate2 target,bool add,bool rotate)
    {
        // Recheck ownership after elevation. Never read certificate bytes from a user-writable file.
        string script=@"$ErrorActionPreference='Stop'
$c=[Security.Cryptography.X509Certificates.X509Certificate2]::new([Convert]::FromBase64String('"+Convert.ToBase64String(target.RawData)+@"'))
$s=[Security.Cryptography.X509Certificates.X509Store]::new('TrustedPeople','LocalMachine')
$s.Open('ReadWrite')
try {
    $old=$s.Certificates.Find('FindByThumbprint',$c.Thumbprint,$false)
    $marker='FileConverter.Menu.'+$c.Thumbprint
    if("+(add?"$true":"$false")+@"){
        if($old.Count){exit 10}
        $c.FriendlyName=$marker
        $s.Add($c)
    }elseif($old.Count -eq 1 -and $old[0].FriendlyName -ceq $marker -and
        [Convert]::ToBase64String($old[0].RawData) -ceq [Convert]::ToBase64String($c.RawData)){
        $packages=@(Get-AppxPackage -AllUsers -Name weskongxing.FileConverter | Where-Object { $_.Publisher -eq $c.Subject })
        if("+(rotate?"$true":"$false")+@"){
            if($packages.Count -ne 1){exit 11}
            $users=@($packages[0].PackageUserInformation)
            if($users.Count -ne 1 -or $users[0].UserSecurityId.Sid.ToString() -ne '"+System.Security.Principal.WindowsIdentity.GetCurrent().User.Value+@"'){exit 11}
        }elseif($packages.Count){exit 11}
        $s.Remove($old[0])
    }
}finally{$s.Close()}";
        var start=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),
            "-NoProfile -NonInteractive -EncodedCommand "+Convert.ToBase64String(Encoding.Unicode.GetBytes(script))){
            UseShellExecute=true,Verb="runas",WorkingDirectory=Environment.SystemDirectory,WindowStyle=ProcessWindowStyle.Hidden};
        using(var proc=Process.Start(start)){
            proc.WaitForExit();
            if(!add && proc.ExitCode==11)return false;
            if(add && proc.ExitCode==10 && Find()!=null)return false;
            if(proc.ExitCode!=0 || (!rotate && (Find()!=null)!=add))throw new InvalidOperationException("TrustedPeople update failed.");
        }
        return true;
    }
}
