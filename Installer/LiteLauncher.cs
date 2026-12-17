// Compiled for Windows' inbox .NET Framework so a missing .NET 10 cannot prevent the prompt.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;

[assembly: AssemblyTitle("File Converter")]
[assembly: AssemblyProduct("File Converter")]
[assembly: AssemblyCompany("weskongxing")]

internal static class LiteLauncher
{
    const string Download = "https://aka.ms/dotnet/10.0/dotnet-runtime-win-x64.exe";
    const uint HostMissing = 0x80008083, FrameworkMissing = 0x80008096, HostLoadFailure = 0x80008082;
    static readonly bool Chinese = (CultureInfo.CurrentUICulture.Name=="zh-CN" || CultureInfo.CurrentUICulture.Name=="zh-SG" || CultureInfo.CurrentUICulture.Name=="zh-Hans");

    // Keep the original quoting for Unicode filenames, preset names and --input-files.
    static string Arguments()
    {
        string command = Environment.CommandLine;
        bool quoted = false;
        for (int i = 0; i < command.Length; i++)
        {
            if (command[i] == '"') quoted = !quoted;
            if (!quoted && (command[i] == ' ' || command[i] == '\t')) return command.Substring(i + 1);
        }
        return "";
    }

    static int Launch()
    {
        var info = new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
            @"App\FileConverter.App.exe"), Arguments()) { UseShellExecute = false };
        var id = Guid.NewGuid().ToString("N");
        info.EnvironmentVariables["FC_LAUNCH_ID"] = id;
        info.EnvironmentVariables["DOTNET_DISABLE_GUI_ERRORS"] = "1";
        // Let Microsoft's apphost perform the actual machine, architecture and roll-forward checks.
        using (var ready = new EventWaitHandle(false, EventResetMode.ManualReset, @"Local\FileConverter-" + id))
        using (var app = Process.Start(info))
        using (var exited = new ManualResetEvent(false))
        {
            exited.SafeWaitHandle = new SafeWaitHandle(app.Handle, false);
            return WaitHandle.WaitAny(new WaitHandle[] { ready, exited }) == 0 ? 0 : app.ExitCode;
        }
    }

    internal static void Prompt(Action<string> browse)
    {
        var text = Chinese
            ? "File Converter Lite 需要 .NET 10 运行时 (x64)。\n\n未找到可用的运行时。点击“确定”从微软官网下载，安装后请重新打开应用。"
            : "File Converter Lite requires .NET 10 Runtime (x64).\n\nNo compatible runtime was found. Click OK to download it from Microsoft. Reopen the app after installation.";
        if (MessageBox.Show(text, "File Converter Lite", MessageBoxButtons.OKCancel,
            MessageBoxIcon.Information) == DialogResult.OK) browse(Download);
    }

    [STAThread]
    static int Main()
    {
        try
        {
            int result = Launch();
            switch (unchecked((uint)result))
            {
                case HostMissing:
                case FrameworkMissing:
                case HostLoadFailure:
#if Full
                    MessageBox.Show(Chinese ? "应用文件缺失，请修复安装。" : "Missing application files. Repair the installation.", "File Converter");
#else
                    Prompt(url => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }));
#endif
                    break;
            }
            return result;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "File Converter", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }
}
