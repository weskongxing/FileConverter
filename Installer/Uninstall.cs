using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Uninstall File Converter")]
[assembly: AssemblyProduct("File Converter")]

internal static class Uninstall
{
    const string Upgrade = "{A04C7C13-7DA9-4F81-9FDE-E1F77281DFA4}";
    [DllImport("msi.dll", CharSet=CharSet.Unicode)]
    static extern int MsiEnumRelatedProducts(string upgrade, int reserved, int index, StringBuilder code);

    internal static bool Matches(string folder, string installed, string registered, string related)
    {
        Guid product;
        return !String.IsNullOrEmpty(installed) &&
            String.Equals(Path.GetFullPath(installed).TrimEnd('\\'), folder.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) &&
            Guid.TryParseExact(registered, "B", out product) &&
            String.Equals(registered, related, StringComparison.OrdinalIgnoreCase);
    }

    internal static string FindProduct(string folder)
    {
        var code = new StringBuilder(39);
        for (int i=0; MsiEnumRelatedProducts(Upgrade,0,i,code)==0; i++)
        {
            foreach (string hive in new[]{"HKEY_CURRENT_USER","HKEY_LOCAL_MACHINE"})
            {
                string key = hive + @"\Software\weskongxing\FileConverter";
                if (Matches(folder, Registry.GetValue(key,"InstallPath",null) as string,
                    Registry.GetValue(key,"ProductCode",null) as string, code.ToString()))
                    return code.ToString();
            }
        }
        return null;
    }

    [STAThread]
    static int Main()
    {
        var language = System.Globalization.CultureInfo.CurrentUICulture.Name;
        bool zh = language=="zh-CN" || language=="zh-SG" || language=="zh-Hans";
        try
        {
            string product = FindProduct(AppDomain.CurrentDomain.BaseDirectory);
            if (product == null)
            {
                MessageBox.Show(zh ? "未找到此目录对应的安装记录。请通过 Windows 设置卸载。" :
                    "No matching installation found. Use Windows Settings to uninstall.", "File Converter");
                return 1605;
            }
            // Let MSI confirm and elevate. Exit immediately so the executable can be removed.
            using (Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"msiexec.exe"),
                "/x " + product + " MSIRESTARTMANAGERCONTROL=Disable /norestart")
                { UseShellExecute=false, WorkingDirectory=Environment.SystemDirectory })) {}
            return 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message,"File Converter",MessageBoxButtons.OK,MessageBoxIcon.Error);
            return 1603;
        }
    }
}
