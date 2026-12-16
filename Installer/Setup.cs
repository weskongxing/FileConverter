// Single-file x64 bootstrapper using the Windows inbox .NET Framework.
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

[assembly: AssemblyTitle("File Converter Setup")]
[assembly: AssemblyProduct("File Converter")]
[assembly: AssemblyCompany("weskongxing")]

internal static class Setup
{
    [STAThread]
    static int Main(string[] args)
    {
        bool quiet = false, classic = false, uninstall = false;
        foreach (var arg in args)
        {
            switch (arg.ToLowerInvariant())
            {
                case "/quiet": quiet = true; break;
                case "/classic-only": classic = true; break;
                case "/uninstall": uninstall = true; break;
                default: return 87;
            }
        }

        var stem = Path.Combine(Path.GetTempPath(), "FileConverter-" + Guid.NewGuid().ToString("N"));
        var package = stem + ".msi";
        var log = stem + ".log";
        bool created = false;
        try
        {
            using (var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("FileConverter.msi"))
            using (var output = new FileStream(package, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                resource.CopyTo(output);
            }
            var options = (uninstall ? "/x " : "/i ") + "\"" + package + "\" /norestart /L*v \"" + log + "\"";
            if (quiet) options += " /qn";
            if (classic && !uninstall) options += " FC_CLASSIC_ONLY=1";
            using (var installer = Process.Start(new ProcessStartInfo(
                Path.Combine(Environment.SystemDirectory, "msiexec.exe"), options) { UseShellExecute = false }))
            {
                installer.WaitForExit();
                int code = installer.ExitCode;
                if (!quiet && code != 0 && code != 3010 && code != 1602)
                    MessageBox.Show("Windows Installer (" + code + ")\n" + log, "File Converter Setup",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                return code;
            }
        }
        catch (Exception ex)
        {
            if (!quiet) MessageBox.Show(ex.Message, "File Converter Setup", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1603;
        }
        finally
        {
            if (created)
            {
                try { File.Delete(package); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
