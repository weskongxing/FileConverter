// Single-file x64 bootstrapper using the Windows inbox .NET Framework.
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading.Tasks;
using System.Runtime.InteropServices;

[assembly: AssemblyTitle("File Converter Setup")]
[assembly: AssemblyProduct("File Converter")]
[assembly: AssemblyCompany("weskongxing")]

internal static class Setup
{
    internal static string Existing(bool machine)
    {
        string root=machine?"HKEY_LOCAL_MACHINE":"HKEY_CURRENT_USER";
        return Microsoft.Win32.Registry.GetValue(root+@"\Software\weskongxing\FileConverter","InstallPath",null) as string;
    }

    internal static string DefaultPath(bool machine)
    {
        return Existing(machine) ?? Path.Combine(Environment.GetFolderPath(machine?
            Environment.SpecialFolder.ProgramFiles:Environment.SpecialFolder.LocalApplicationData),
            "weskongxing","FileConverterApp");
    }

    internal static bool HasContent(string path)
    {
        // Uninstall may leave empty resource directories. Never follow directory junctions.
        foreach (var entry in new DirectoryInfo(path).EnumerateFileSystemInfos())
        {
            if (!(entry is DirectoryInfo) || (entry.Attributes & FileAttributes.ReparsePoint) != 0 ||
                HasContent(entry.FullName)) return true;
        }
        return false;
    }

    internal static string Normalize(string path)
    {
        path=path.Trim();
        if(path.Length<4 || !char.IsLetter(path[0]) || path[1]!=':' || path[2]!='\\' ||
            path.IndexOfAny(Path.GetInvalidPathChars())>=0 || path.IndexOfAny(new[]{'*','?','"','/'})>=0)
            throw new ArgumentException();
        var full=Path.GetFullPath(path).TrimEnd('\\');
        if(full.Length<4 || full.Length>200 || full.Substring(2).Contains(":") ||
           !Directory.Exists(Path.GetPathRoot(full)) || File.Exists(full))throw new ArgumentException();
        return full;
    }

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

        bool machine=Existing(false)==null && Existing(true)!=null;
        if (quiet) return Run(classic, uninstall, null, machine, DefaultPath(machine));
        try { SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch (EntryPointNotFoundException) { }
        Application.EnableVisualStyles();
        using (var window = new Wizard(classic, uninstall))
        {
            Application.Run(window);
            return window.Result;
        }
    }

    [DllImport("user32.dll")]
    static extern bool SetProcessDpiAwarenessContext(IntPtr context);

    internal static int Run(bool classic, bool uninstall, Wizard window, bool machine, string directory)
    {
        var stem = Path.Combine(Path.GetTempPath(), "FileConverter-" + Guid.NewGuid().ToString("N"));
        var package = stem + ".msi";
        var log = stem + ".log";
        if (window != null) window.Log = log;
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
            options += " /qn";
            options += " ALLUSERS=2 MSIINSTALLPERUSER=" + (machine ? "\"\"" : "1");
            if (!uninstall)
                options += " INSTALLFOLDER=\"" + Normalize(directory) + "\"";
            if (window != null) window.Installing();
            if (classic && !uninstall) options += " FC_CLASSIC_ONLY=1";
            using (var installer = Process.Start(new ProcessStartInfo(
                Path.Combine(Environment.SystemDirectory, "msiexec.exe"), options) { UseShellExecute = machine, Verb = machine ? "runas" : "", CreateNoWindow = true }))
            {
                installer.WaitForExit();
                return installer.ExitCode;
            }
        }
        catch (Exception ex)
        {
            if (window != null) window.Failure = ex.Message;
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

internal sealed class Wizard : Form
{
#if Lite
    const string Edition = "Lite";
#else
    const string Edition = "Full";
#endif
    public int Result = 1602;
    public string Log, Failure;
    readonly bool classic, uninstall;
    readonly bool zh = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh";
    readonly Button primary = new Button(), secondary = new Button();
    readonly RadioButton user = new RadioButton(), global = new RadioButton(), custom = new RadioButton();
    readonly CheckBox allUsers = new CheckBox();
    readonly TextBox path = new TextBox();
    readonly Button browse = new Button();
    readonly Panel choices = new Panel();
    readonly ProgressBar progress = new ProgressBar();
    readonly Color accent = Color.FromArgb(0, 99, 177);
    readonly Color ink = Color.FromArgb(24, 36, 56);
    readonly Color muted = Color.FromArgb(74, 93, 116);
    readonly float scale;
    string heading, detail;
    bool busy, finished;
    string L(string cn, string en) { return zh ? cn : en; }
    int S(int n) { return (int)Math.Round(n * scale); }

    internal Wizard(bool classicOnly, bool remove)
    {
        classic=classicOnly; uninstall=remove;
        using(var g=CreateGraphics()) scale=g.DpiX/96f;
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Text="File Converter "+Edition+L(remove?" 卸载":" 安装",remove?" Uninstall":" Setup");
        FormBorderStyle=FormBorderStyle.FixedSingle;
        MaximizeBox=false;
        StartPosition=FormStartPosition.CenterScreen;
        AutoScaleMode=AutoScaleMode.None;
        DoubleBuffered=true;
        ClientSize=new Size(S(536),S(remove?374:390));
        BackColor=Color.White;
        Font=new Font(zh?"Microsoft YaHei UI":"Segoe UI",10);
        heading=remove?L("卸载 File Converter","Uninstall File Converter"):L("安装 File Converter","Install File Converter");
        detail=remove?L("将移除应用和右键菜单，保留你的预设、历史和转换文件。","Remove the app and Explorer commands. Presets, history and converted files will be kept."):
            string.Empty;
        Configure(primary,370,remove?L("卸载","Uninstall"):L("安装","Install"),true);
        Configure(secondary,234,L("取消","Cancel"),false);
        bool machine=Setup.Existing(false)==null && Setup.Existing(true)!=null;
        global.Checked=machine;
        user.Checked=!machine;
        if(!remove)
        {
            choices.SetBounds(S(34),S(182),S(468),S(108));
            user.Text=L("为我安装","Just for me");
            global.Text=L("全局安装（需要管理员权限）","All users (administrator required)");
            custom.Text=L("自定义安装","Custom installation");
            user.SetBounds(0,0,S(468),S(34));
            global.SetBounds(0,S(36),S(468),S(34));
            custom.SetBounds(0,S(72),S(468),S(34));
            allUsers.Text=L("为所有用户安装（需要管理员权限）","Install for all users (administrator required)");
            allUsers.SetBounds(0,S(187),S(468),S(30));
            allUsers.Checked=machine;
            var label=new Label{Text=L("安装位置","Install location"),ForeColor=muted};
            label.SetBounds(0,S(115),S(300),S(24));
            path.AccessibleName=label.Text;
            path.Text=Setup.DefaultPath(machine);
            path.SetBounds(0,S(146),S(368),S(30));
            browse.Text=L("浏览…","Browse…");
            browse.SetBounds(S(378),S(143),S(90),S(32));
            browse.FlatStyle=FlatStyle.Flat;
            browse.FlatAppearance.BorderColor=Color.Gainsboro;
            browse.Click+=delegate {
                using(var pick=new FolderBrowserDialog{SelectedPath=path.Text,Description=label.Text})
                    if(pick.ShowDialog(this)==DialogResult.OK)path.Text=pick.SelectedPath;
            };
            label.Visible=path.Visible=browse.Visible=allUsers.Visible=false;
            allUsers.CheckedChanged+=delegate {
                if(path.Text==Setup.DefaultPath(!allUsers.Checked))
                    path.Text=Setup.DefaultPath(allUsers.Checked);
            };
            custom.CheckedChanged+=delegate {
                bool show=custom.Checked;
                SuspendLayout();
                choices.Height=S(show?220:108);
                label.Visible=path.Visible=browse.Visible=allUsers.Visible=show;
                ClientSize=new Size(S(536),S(show?502:390));
                primary.Top=secondary.Top=ClientSize.Height-S(59);
                ResumeLayout();
                Invalidate();
            };
            choices.Controls.AddRange(new Control[]{user,global,custom,label,path,browse,allUsers});
            Controls.Add(choices);
        }
        AcceptButton=primary; CancelButton=secondary;
        secondary.Click+=delegate { Close(); };
        primary.Click+=Start;
        FormClosing+=delegate(object sender,FormClosingEventArgs e){ if(busy && e.CloseReason==CloseReason.UserClosing)e.Cancel=true; };
        progress.SetBounds(S(34),S(260),S(468),S(6));
        progress.Style=ProgressBarStyle.Marquee;
        progress.Visible=false;
        Controls.Add(progress);
    }

    void Configure(Button b,int x,string title,bool main)
    {
        b.SetBounds(S(x),ClientSize.Height-S(59),S(132),S(37));
        b.Text=title;
        b.BackColor=main?accent:Color.FromArgb(239,243,248);
        b.ForeColor=main?Color.White:ink;
        b.FlatStyle=FlatStyle.Flat;
        b.FlatAppearance.BorderSize=0;
        b.Cursor=Cursors.Hand;
        using(var path=Round(new Rectangle(0,0,b.Width,b.Height),S(6)))b.Region=new Region(path);
        Controls.Add(b);
    }

    static GraphicsPath Round(Rectangle r,int radius)
    {
        int d=2*radius;
        var path=new GraphicsPath();
        path.AddArc(r.Left,r.Top,d,d,180,90);
        path.AddArc(r.Right-d,r.Top,d,d,270,90);
        path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
        path.AddArc(r.Left,r.Bottom-d,d,d,90,90);
        path.CloseFigure();
        return path;
    }

    void Draw(Graphics g,string value,int x,int y,int width,int height,int size,Color color,bool bold)
    {
        using(var font=new Font(Font.FontFamily,size,bold?FontStyle.Bold:FontStyle.Regular))
            TextRenderer.DrawText(g,value,font,new Rectangle(S(x),S(y),S(width),S(height)),color,
                TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        var banner=new Rectangle(0,0,S(536),S(112));
        using(var fill=new LinearGradientBrush(banner,Color.FromArgb(221,239,255),Color.FromArgb(230,229,255),18f))
            g.FillRectangle(fill,banner);
        using(var pen=new Pen(Color.FromArgb(90,255,255,255),S(16)))
            for(int i=0;i<3;i++)g.DrawEllipse(pen,S(350+42*i),S(-66),S(210),S(210));
        g.DrawIcon(Icon,new Rectangle(S(34),S(24),S(64),S(64)));
        Draw(g,"File Converter",116,26,370,38,19,ink,true);
        Draw(g,Edition+"    ·    "+Assembly.GetExecutingAssembly().GetName().Version.ToString(3)+"    ·    Windows x64",117,66,370,28,10,muted,false);
        Draw(g,heading,34,137,468,38,16,ink,true);
        Draw(g,detail,34,183,468,68,11,muted,false);
        if(uninstall && !busy && !finished)Draw(g,global.Checked?L("所有用户","All users"):L("仅对当前用户生效","For the current user"),34,254,468,28,10,muted,false);
        g.DrawLine(Pens.Gainsboro,0,ClientSize.Height-S(82),ClientSize.Width,ClientSize.Height-S(82));
    }

    void UpdatePage(string title,string description)
    {
        heading=title;detail=description;
        AccessibleName=title+" "+description;
        Invalidate();
    }
    public void Installing()
    {
        BeginInvoke((Action)delegate {
            UpdatePage(uninstall?L("正在卸载","Uninstalling"):L("正在安装","Installing"),
                uninstall?L("正在移除应用及资源管理器菜单。","Removing the app and Explorer commands."):
                L("正在复制并压缩程序文件，配置资源管理器右键菜单。","Copying and compressing files and configuring Explorer commands."));
        });
    }

    async void Start(object sender,EventArgs e)
    {
        if(finished)
        {
            if(Result!=0 && Result!=3010 && File.Exists(Log))
            {
                try { Process.Start(Path.Combine(Environment.SystemDirectory,"notepad.exe"),"\""+Log+"\""); }
                catch(Exception ex){MessageBox.Show(ex.Message);}
            }
            else Close();
            return;
        }
        if(busy)return;
        bool machine=global.Checked || (custom.Checked && allUsers.Checked);
        var directory=custom.Checked?path.Text:Setup.DefaultPath(machine);
        if(!uninstall)
        {
            try
            {
                directory=Setup.Normalize(directory);
                var existing=Setup.Existing(machine);
                if(Setup.Existing(!machine)!=null && existing==null){
                    MessageBox.Show(this,L("请先卸载另一安装范围的版本，个人设置会保留。","Uninstall the other scope first. Personal settings will be kept."));
                    return;
                }
                if(Directory.Exists(directory) && Setup.HasContent(directory) &&
                    !string.Equals(directory,(existing??"").TrimEnd('\\'),StringComparison.OrdinalIgnoreCase)){
                    MessageBox.Show(this,L("请选择一个空文件夹，或在路径末尾添加新的子目录。","Select an empty folder or append a new subfolder."));
                    return;
                }
            }
            catch(Exception){
                MessageBox.Show(this,L("请输入有效的本地安装路径（最多 200 个字符）。","Enter a valid local folder path (up to 200 characters)."));
                return;
            }
        }
        choices.Visible=false;
        ClientSize=new Size(S(536),S(374));
        primary.Top=secondary.Top=ClientSize.Height-S(59);
        busy=true;
        primary.Enabled=secondary.Enabled=false;
        progress.Visible=true;
        UpdatePage(L("正在准备","Preparing"),L("正在解包，请稍候。","Unpacking files. Please wait."));
        Result=await Task.Run(()=>Setup.Run(classic,uninstall,this,machine,directory));
        finished=true;busy=false;progress.Visible=false;
        primary.Enabled=secondary.Enabled=true;
        bool ok=Result==0 || Result==3010;
        secondary.Visible=!ok && File.Exists(Log);
        secondary.Text=L("关闭","Close");
        primary.Text=secondary.Visible?L("查看日志","View log"):L("完成","Finish");
        UpdatePage(ok?(uninstall?L("卸载完成","Uninstalled"):L("安装完成","Installation complete")):
            L("操作未完成","Setup failed"),ok?(Result==3010?L("请重新启动 Windows 以完成更改。","Restart Windows to finish."):
            uninstall?L("你的个人设置和转换文件已保留。","Your settings and converted files have been kept."):
            L("可从开始菜单打开 File Converter，或右键单击文件开始转换。","Open File Converter from Start or right-click a file to convert it.")):
            Failure??L("Windows Installer 错误 ","Windows Installer error ")+Result);
    }
}
