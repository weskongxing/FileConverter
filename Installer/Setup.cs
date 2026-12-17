// Single-file x64 bootstrapper using the Windows inbox .NET Framework.
using System;
using System.Globalization;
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
        return machine
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"FileConverter")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","FileConverter");
    }

    [DllImport("msi.dll",CharSet=CharSet.Unicode)]
    static extern int MsiEnumRelatedProducts(string upgrade,int reserved,int index,System.Text.StringBuilder code);
    [DllImport("msi.dll",CharSet=CharSet.Unicode)]
    static extern int MsiGetProductInfoEx(string code,string sid,int context,string property,System.Text.StringBuilder value,ref int length);

    internal static bool SameVersion(bool machine,string edition)
    {
        var code=new System.Text.StringBuilder(39);
        for(int i=0;MsiEnumRelatedProducts("{A04C7C13-7DA9-4F81-9FDE-E1F77281DFA4}",0,i,code)==0;i++){
            var value=new System.Text.StringBuilder(128);
            int length=value.Capacity;
            if(MsiGetProductInfoEx(code.ToString(),null,machine?4:2,"InstalledProductName",value,ref length)!=0 ||
                value.ToString()!="File Converter "+edition)continue;
            length=value.Capacity;
            if(MsiGetProductInfoEx(code.ToString(),null,machine?4:2,"VersionString",value,ref length)==0 &&
                new Version(value.ToString()).ToString(3)==Assembly.GetExecutingAssembly().GetName().Version.ToString(3))return true;
        }
        return false;
    }

    static bool InstallerBusy(){
        try{
            using(var mutex=System.Threading.Mutex.OpenExisting(@"Global\_MSIExecute",
                System.Security.AccessControl.MutexRights.Synchronize|System.Security.AccessControl.MutexRights.Modify)){
                try{if(!mutex.WaitOne(0))return true;}
                catch(System.Threading.AbandonedMutexException){}
                mutex.ReleaseMutex();
            }
        }catch(System.Threading.WaitHandleCannotBeOpenedException){}
        catch(UnauthorizedAccessException){} // Let MSI arbitrate if the mutex ACL denies probing.
        return false;
    }

    internal static int Retry(Func<bool> occupied,Func<int> execute,Func<int,bool> delay,Action waiting){
        var clock=Stopwatch.StartNew();
        bool notified=false;
        while(true){
            if(delay(0))return 1602;
            if(!occupied()){
                int result=execute();
                if(result!=1618)return result;
                notified=false;
            }
            if(clock.Elapsed.TotalMinutes>=5)return 1618;
            if(!notified){waiting();notified=true;}
            if(delay(2000))return 1602;
        }
    }

    // Windows Installer handles related products in the same context transactionally.
    static int RemoveOtherScope(bool machine,string log,bool probe=false)
    {
        const string upgrade="{A04C7C13-7DA9-4F81-9FDE-E1F77281DFA4}";
        var code=new System.Text.StringBuilder(39);
        for(int i=0;;i++){
            int status=MsiEnumRelatedProducts(upgrade,0,i,code);
            if(status!=0)return status==259?1605:status;
            int length=64;
            var version=new System.Text.StringBuilder(length);
            status=MsiGetProductInfoEx(code.ToString(),null,machine?2:4,"VersionString",version,ref length);
            if(status==1605)continue;
            if(status!=0)return status;
            if(new Version(version.ToString())>Assembly.GetExecutingAssembly().GetName().Version)return 1638;
            if(probe)return 0;
            return Execute("/x "+code+" UPGRADINGPRODUCTCODE=1 MSIRESTARTMANAGERCONTROL=Disable /qn /norestart /L*v! \""+log+"\"",!machine);
        }
    }

    delegate int InstallerMessage(IntPtr context,uint type,IntPtr message);
    [DllImport("msi.dll")]static extern uint MsiSetInternalUI(uint level,IntPtr owner);
    [DllImport("msi.dll",CharSet=CharSet.Unicode)]static extern IntPtr MsiSetExternalUI(InstallerMessage handler,uint filter,IntPtr context);
    [DllImport("msi.dll",CharSet=CharSet.Unicode)]static extern int MsiEnableLog(uint mode,string path,uint attributes);
    [DllImport("msi.dll",CharSet=CharSet.Unicode)]static extern int MsiInstallProduct(string package,string properties);

    static int InstallLocal(string package,string properties,Wizard window)
    {
        uint previous=MsiSetInternalUI(2,IntPtr.Zero);
        bool sent=false;
        InstallerMessage handler=delegate {
            if(!sent && window.Cancelled){sent=true;return 2;}
            return 1;
        };
        try{
            MsiEnableLog(0x1fff,window.Log,2);
            MsiSetExternalUI(handler,0x400,IntPtr.Zero);
            if(window.Cancelled)return 1602;
            return MsiInstallProduct(package,properties+" REBOOT=ReallySuppress");
        }finally{
            MsiSetExternalUI(null,0,IntPtr.Zero);
            MsiEnableLog(0,null,0);
            MsiSetInternalUI(previous,IntPtr.Zero);
            GC.KeepAlive(handler);
        }
    }

    static int Execute(string options,bool machine,Wizard window=null,bool remove=false)
    {
        using(var installer=Process.Start(new ProcessStartInfo(
            Path.Combine(Environment.SystemDirectory,"msiexec.exe"),options){
            UseShellExecute=machine,Verb=machine?"runas":"",CreateNoWindow=true}))
        {
            MonitorLog(installer.WaitForExit,window,remove);
            installer.WaitForExit();
            return installer.ExitCode;
        }
    }

    static void MonitorLog(Func<int,bool> wait, Wizard window,bool remove)
    {
            // Monitor executed operations in the flushed MSI log, including elevated installs.
            if(window!=null){
                int files=0;
                StreamReader reader=null;
                try{
                    while(!wait(100)){
                        try{
                            if(reader==null){
                                var stream=new FileStream(window.Log,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
                                reader=new StreamReader(stream,System.Text.Encoding.Default,true);
                            }
                            string line;
                            while((line=reader.ReadLine())!=null){
                                if(line.Contains(remove?"FileRemove(":"FileCopy("))
                                    window.Report(10+Math.Min(68,68*++files/Payload.Files));
                                else if(line.Contains("CustomActionSchedule(Action=CompactBinaries"))window.Report(80);
                                else if(line.Contains("CustomActionSchedule(Action=AddIdentity"))window.Report(93);
                                else if(line.Contains("End(Checksum="))window.Report(98);
                            }
                        }catch(IOException){}catch(UnauthorizedAccessException){}
                    }
                }finally{if(reader!=null)reader.Dispose();}
            }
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
        if(!uninstall && (MenuTrust.RequiresUninstall(Existing(false)) || MenuTrust.RequiresUninstall(Existing(true)))){
            if(!quiet){
                string language=CultureInfo.CurrentUICulture.Name;
                MessageBox.Show(language=="zh-CN" || language=="zh-SG" || language=="zh-Hans" ?
                    "已安装的测试版使用其他证书。请先卸载旧版以移除旧证书，再运行安装程序。用户设置将保留。" :
                    "Uninstall the previous test build first to remove its certificate, then run setup again. Your settings will be kept.",
                    "File Converter",MessageBoxButtons.OK,MessageBoxIcon.Information);
            }
            return 1638;
        }
        if (quiet) return Run(classic, uninstall, null, machine, Existing(machine) ?? DefaultPath(machine));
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
        bool created = false, addedTrust=false, committed=false;
        try
        {
            using (var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("FileConverter.msi"))
            using (var output = new FileStream(package, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                var buffer=new byte[262144];
                int bytes;
                while((bytes=resource.Read(buffer,0,buffer.Length))>0){
                    if(window!=null && window.Cancelled)return 1602;
                    output.Write(buffer,0,bytes);
                    if(window!=null)window.Report((int)(10*output.Position/resource.Length));
                }
            }
            var options = (uninstall ? "/x " : "/i ") + "\"" + package + "\" /norestart /L*v! \"" + log + "\"";
            options += " /qn";
            options += " ALLUSERS=2 MSIINSTALLPERUSER=" + (machine ? "\"\"" : "1");
            // Keep this after ALLUSERS: InstallLocal extracts the property list from there.
            options += " MSIRESTARTMANAGERCONTROL=Disable";
            if (!uninstall)
                options += " INSTALLFOLDER=\"" + Normalize(directory) + "\"";

            if (classic && !uninstall) options += " FC_CLASSIC_ONLY=1";
            bool switching=!uninstall && Existing(!machine)!=null;
            if(switching){
                if(string.Equals(Normalize(Existing(!machine)),Normalize(directory),StringComparison.OrdinalIgnoreCase))return 1638;
                int check=RemoveOtherScope(machine,null,true);
                if(check!=0)return check;
                options+=" FC_SWITCH=1";
            }
            if(!uninstall && window!=null){
                if(window.Cancelled)return 1602;
                options+=" FC_CANCEL="+window.CancelId;
            }
            if(window!=null && window.Repair)options+=" FC_REPAIR=1 REINSTALLMODE=amus";
            if(!uninstall && !classic && MenuTrust.Missing){
                if(window==null || !window.TrustConsent)options+=" FC_CLASSIC_ONLY=1";
                else addedTrust=MenuTrust.Change(true);
            }
            int result=Retry(InstallerBusy,delegate {
                if(window!=null){
                    window.Installing();
                    if(window.Cancelled)return 1602;
                }
                if(window!=null && !machine && !uninstall){
                    string properties=options.Substring(options.IndexOf("ALLUSERS=",StringComparison.Ordinal));
                    var transaction=Task.Run(()=>InstallLocal(package,properties,window));
                    MonitorLog(transaction.Wait,window,false);
                    return transaction.Result;
                }
                return Execute(options,machine,window,uninstall);
            },delegate(int ms){
                if(window!=null)return window.WaitCancel(ms);
                System.Threading.Thread.Sleep(ms);return false;
            },delegate {if(window!=null)window.Waiting();});
            if(result!=0 && result!=3010)return window!=null && window.Cancelled && result==1603?1602:result;
            committed=true;
            // Keep the previous scope intact until the replacement transaction commits.
            if(switching){
                string previous=stem+"-previous.log";
                int removed;
                try{removed=Retry(InstallerBusy,()=>RemoveOtherScope(machine,previous),
                    delegate(int ms){System.Threading.Thread.Sleep(ms);return false;},delegate {});
                }catch(Exception){removed=1603;}
                if(removed==3010)return 3010;
                if(removed!=0 && removed!=1605){
                    if(window!=null)window.CleanupIncomplete(removed,previous,result==3010);
                    return 1603;
                }
            }
            return result;
        }

        catch (Exception ex)
        {
            if(ex is System.ComponentModel.Win32Exception && ((System.ComponentModel.Win32Exception)ex).NativeErrorCode==1223)return 1602;
            if (window != null) window.Failure = ex.Message;
            return 1603;
        }
        finally
        {
            if(addedTrust && !committed){
                try{ MenuTrust.Change(false); }
                catch(Exception ex){ if(window!=null)window.Failure=ex.Message; }
            }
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
    internal readonly string CancelId=Guid.NewGuid().ToString("N");
    readonly System.Threading.EventWaitHandle cancellation;
    internal bool Cancelled {get {return cancellation.WaitOne(0);}}
    void CancelInstall(){
        if(!busy){Close();return;}
        if((uninstall && !waiting) || Cancelled || !secondary.Enabled)return;
        cancellation.Set();
        secondary.Enabled=false;
        UpdatePage(L("正在取消安装","Canceling setup"),L("正在等待当前步骤结束并回退更改，请稍候。","Waiting for the current operation and rolling back changes."));
    }
    internal bool TrustConsent;
    readonly bool classic, uninstall;
    readonly bool zh = (CultureInfo.CurrentUICulture.Name=="zh-CN" || CultureInfo.CurrentUICulture.Name=="zh-SG" || CultureInfo.CurrentUICulture.Name=="zh-Hans");
    readonly Button primary = new SetupButton(), secondary = new SetupButton();
    readonly RadioButton user = new Option(), global = new Option(), custom = new Option();
    readonly TextBox path = new TextBox();
    readonly Button browse = new SetupButton();
    readonly Panel choices = new Panel();
    readonly ProgressBar progress = new ProgressBar();
    Color accent = Color.FromArgb(0, 99, 177);
    Color ink = Color.FromArgb(24, 36, 56);
    Color muted = Color.FromArgb(74, 93, 116);
    readonly System.Xml.XmlDocument logo=new System.Xml.XmlDocument();
    readonly float scale;
    bool dark;
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);

    void ApplyTheme()
    {
        const string key=@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        dark=(int)Microsoft.Win32.Registry.GetValue(key,"AppsUseLightTheme",1)==0;
        int mode=dark?1:0;
        if(DwmSetWindowAttribute(Handle,20,ref mode,4)!=0)
            DwmSetWindowAttribute(Handle,19,ref mode,4);
        int rgb=(int)Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\DWM","AccentColor",0xd77800);
        accent=Color.FromArgb(rgb&255,(rgb>>8)&255,(rgb>>16)&255);
        BackColor=dark?Color.FromArgb(32,32,32):Color.White;
        ForeColor=ink=dark?Color.WhiteSmoke:Color.FromArgb(24,36,56);
        muted=dark?Color.LightGray:Color.FromArgb(74,93,116);
        foreach(Control c in choices.Controls) c.ForeColor=c is Label?muted:ink;
        path.BackColor=dark?Color.FromArgb(45,45,45):Color.White;
        browse.BackColor=dark?Color.FromArgb(56,56,56):Color.FromArgb(239,243,248);
        secondary.BackColor=dark?Color.FromArgb(56,56,56):Color.FromArgb(239,243,248);
        secondary.ForeColor=ink;
        primary.BackColor=accent;
        primary.ForeColor=accent.R*299+accent.G*587+accent.B*114>145000?Color.Black:Color.White;
        Invalidate(true);
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if((m.Msg==26 || m.Msg==0x320 || m.Msg==0x31A) && Visible && !IsDisposed)
            BeginInvoke((Action)ApplyTheme);
    }

    // WinForms paints a default-button outline even with FlatAppearance.BorderSize=0.
    // Preserve the native click, keyboard and accessibility behavior, but draw the surface.
    sealed class SetupButton : Button
    {
        bool over,pressed;
        public SetupButton(){DoubleBuffered=true;Cursor=Cursors.Hand;}
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);over=true;Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);over=false;Invalidate();}
        protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);pressed=e.Button==MouseButtons.Left;Invalidate();}
        protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);pressed=false;Invalidate();}
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            g.Clear(Parent.BackColor);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            int radius=Math.Max(3,(int)Math.Round(g.DpiX/16f));
            using(var path=Round(ClientRectangle,radius))
            using(var brush=new SolidBrush(BackColor)){
                g.FillPath(brush,path);
                if(over && Enabled){
                    brush.Color=Color.FromArgb(pressed?36:18,ForeColor);
                    g.FillPath(brush,path);
                }
            }
            TextRenderer.DrawText(g,Text,Font,ClientRectangle,Enabled?ForeColor:SystemColors.GrayText,
                TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
            if(Focused && ShowFocusCues && FindForm()==Form.ActiveForm){
                using(var pen=new Pen(((Wizard)FindForm()).accent,2))
                    g.DrawLine(pen,Width/3,Height-4,Width*2/3,Height-4);
            }
        }
    }

    sealed class Option : RadioButton
    {
        internal Option()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            // ButtonBase can reuse an opaque buffer with pixels from another option.
            // Repaint the entire row before drawing the current state.
            e.Graphics.Clear(Parent.BackColor);
            var form=(Wizard)FindForm();
            int x=form.S(4),d=form.S(16),y=(Height-d)/2;
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            using(var brush=new SolidBrush(form.accent))
            using(var pen=new Pen(form.muted)){
                if(Checked){
                    e.Graphics.FillEllipse(brush,x,y,d,d);
                    int inset=form.S(5);
                    brush.Color=form.primary.ForeColor;
                    e.Graphics.FillEllipse(brush,x+inset,y+inset,d-2*inset,d-2*inset);
                }else e.Graphics.DrawEllipse(pen,x,y,d,d);
                if(Focused && ShowFocusCues){
                    int gap=form.S(3);
                    pen.Color=ForeColor;
                    e.Graphics.DrawEllipse(pen,x-gap,y-gap,d+2*gap,d+2*gap);
                }
            }
            TextRenderer.DrawText(e.Graphics,Text,Font,new Rectangle(form.S(26),0,Width-form.S(26),Height),
                ForeColor,TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
        }
    }

    string heading, detail;
    bool busy, finished, waiting;
    internal bool Repair;
    internal void CleanupIncomplete(int code,string log,bool reboot){
        if(File.Exists(log))Log=log;
        Failure=L("新版已安装，旧版清理失败。请重试并选择刚才的安装范围。",
            "New version installed. Retry setup with the same scope to remove the previous installation.")+
            " ("+code+")"+(reboot?L(" 请重启 Windows。"," Restart Windows."):"");
    }
    internal bool WaitCancel(int milliseconds){return cancellation.WaitOne(milliseconds);}
    internal void Waiting(){
        BeginInvoke((Action)delegate {
            if(Cancelled || finished)return;
            waiting=true;
            secondary.Visible=true;
            UpdatePage(L("正在等待 Windows Installer","Waiting for Windows Installer"),
                L("其他程序正在安装，请稍候。完成后将自动继续。","Another installation is in progress. Setup will resume automatically."));
        });
    }
    internal string Explain(int code){
        string message;
        switch(code){
            case 1618: message=L("其他安装仍在进行，请在完成后重试。","Another installation is still running. Try again when it finishes.");break;
            case 5: case 1925: message=L("权限不足，请以管理员身份重试。","Insufficient permissions. Run setup as administrator.");break;
            case 112: message=L("磁盘空间不足，请清理空间后重试。","Free some disk space and try again.");break;
            case 1603: message=L("安装未完成，请关闭 File Converter 后重试，或查看日志。","Close File Converter and retry, or check the setup log.");break;
            case 1605: message=L("未找到已安装的产品。","The installed product was not found.");break;
            case 1619: case 1620: message=L("无法读取安装包，请重新下载。","Cannot read the installer. Download it again.");break;
            case 1625: message=L("系统策略阻止安装，请联系管理员。","System policy blocked setup. Contact your administrator.");break;
            case 1638: message=L("已安装其他版本，请检查版本号。","Another version is installed. Check the version number.");break;
            default:message=L("安装失败，请查看日志。","Setup failed. Check the log.");break;
        }
        return message+" ("+code+")";
    }
    string L(string cn, string en) { return zh ? cn : en; }
    int S(int n) { return (int)Math.Round(n * scale); }

    internal Wizard(bool classicOnly, bool remove)
    {
        classic=classicOnly; uninstall=remove;
        cancellation=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.ManualReset,@"Global\FileConverter.Cancel."+CancelId);
        FormClosed+=delegate { cancellation.Dispose(); };
        using(var g=CreateGraphics()) scale=g.DpiX/96f;
        using(var source=typeof(Wizard).Assembly.GetManifestResourceStream("Logo.svg"))logo.Load(source);
        using(var icons=typeof(Wizard).Assembly.GetManifestResourceStream("App.ico"))
            Icon=new Icon(icons,S(16),S(16));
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
            global.Text=L("为所有用户安装（需要管理员权限）","Install for all users (administrator required)");
            custom.Text=L("自定义安装","Custom installation");
            user.SetBounds(0,0,S(468),S(34));
            global.SetBounds(0,S(36),S(468),S(34));
            custom.SetBounds(0,S(72),S(468),S(34));
            var label=new Label{Text=L("安装位置","Install location"),ForeColor=muted};
            label.SetBounds(0,S(115),S(300),S(24));
            path.AccessibleName=label.Text;
            path.Text=Setup.DefaultPath(false);
            path.SetBounds(0,S(146),S(368),S(30));
            browse.Text=L("浏览…","Browse…");
            browse.SetBounds(S(378),S(143),S(90),S(32));
            browse.FlatStyle=FlatStyle.Flat;
            browse.FlatAppearance.BorderSize=0;
            browse.Click+=delegate {
                using(var pick=new FolderBrowserDialog{SelectedPath=path.Text,Description=label.Text})
                    if(pick.ShowDialog(this)==DialogResult.OK)path.Text=pick.SelectedPath;
            };
            label.Visible=path.Visible=browse.Visible=false;

            custom.CheckedChanged+=delegate {
                bool show=custom.Checked;
                SuspendLayout();
                choices.Height=S(show?182:108);
                label.Visible=path.Visible=browse.Visible=show;
                ClientSize=new Size(S(536),S(show?464:390));
                primary.Top=secondary.Top=ClientSize.Height-S(59);
                ResumeLayout();
                Invalidate();
            };
            choices.Controls.AddRange(new Control[]{user,global,custom,label,path,browse});
            Controls.Add(choices);
        }
        if(!remove && Setup.Existing(!machine)==null && Setup.Existing(machine)!=null && Setup.SameVersion(machine,Edition)){
            Repair=true;
            choices.Visible=false;
            primary.Text=L("修复安装","Repair");
            secondary.Text=L("启动应用","Launch app");
            secondary.Enabled=File.Exists(Path.Combine(Setup.Existing(machine),"FileConverter.exe"));
            UpdatePage(L("已安装相同版本","Already installed"),L("可以直接启动 File Converter，或修复当前安装并保留个人设置。","Launch File Converter or repair this installation and keep your settings."));
        }
        Activated+=delegate { Invalidate(true); };
        Deactivate+=delegate { Invalidate(true); };
        AcceptButton=primary; CancelButton=secondary;
        if(Repair)CancelButton=null;
        secondary.Click+=delegate {
            if(Repair && !busy && !finished){
                try{Process.Start(Path.Combine(Setup.Existing(machine),"FileConverter.exe"));Result=0;Close();}
                catch(Exception ex){MessageBox.Show(this,ex.Message);}
            }else CancelInstall();
        };
        primary.Click+=Start;
        FormClosing+=delegate(object sender,FormClosingEventArgs e){ if(busy && e.CloseReason==CloseReason.UserClosing){e.Cancel=true;CancelInstall();} };
        progress.SetBounds(S(34),S(260),S(468),S(6));
        progress.Style=ProgressBarStyle.Continuous;
        progress.Visible=false;
        Controls.Add(progress);
        ApplyTheme();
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
        using(var fill=new LinearGradientBrush(banner,dark?Color.FromArgb(42,42,42):Color.White,BackColor,18f))
            g.FillRectangle(fill,banner);
        using(var tint=new SolidBrush(Color.FromArgb(40,accent)))g.FillRectangle(tint,banner);
        using(var pen=new Pen(Color.FromArgb(dark?18:120,255,255,255),S(16)))
            for(int i=0;i<3;i++)g.DrawEllipse(pen,S(350+42*i),S(-66),S(210),S(210));
        LogoArt.Draw(g,logo,new Rectangle(S(34),S(24),S(64),S(64)));
        Draw(g,"File Converter",116,26,370,38,19,ink,true);
        Draw(g,Edition+"    ·    "+Application.ProductVersion+"    ·    Windows x64",117,66,370,28,10,muted,false);
        Draw(g,heading,34,137,468,38,16,ink,true);
        Draw(g,detail,34,183,468,68,11,muted,false);
        if(uninstall && !busy && !finished)Draw(g,global.Checked?L("所有用户","All users"):L("仅对当前用户生效","For the current user"),34,254,468,28,10,muted,false);
        g.DrawLine(dark?Pens.DimGray:Pens.Gainsboro,0,ClientSize.Height-S(82),ClientSize.Width,ClientSize.Height-S(82));
    }

    void UpdatePage(string title,string description)
    {
        heading=title;detail=description;
        AccessibleName=title+" "+description;
        Invalidate();
    }
    int reported;
    public void Report(int percent)
    {
        if(percent<=reported)return;
        reported=percent;
        BeginInvoke((Action)delegate {
            if(finished || Cancelled)return;
            progress.Value=percent;
            if(percent>=10 && !finished){
                heading=(uninstall?L("正在卸载","Uninstalling"):L("正在安装","Installing"))+"   "+percent+"%";
                if(!uninstall && percent>=80)
                    detail=percent>=93?L("正在注册右键菜单并完成安装。","Registering Explorer commands and finishing setup."):
                        L("正在压缩应用文件。","Compressing application files.");
                Invalidate();
            }
        });
    }

    public void Installing()
    {
        BeginInvoke((Action)delegate {
            if(Cancelled)return;
            waiting=false;secondary.Visible=!uninstall;
            UpdatePage(uninstall?L("正在卸载","Uninstalling"):L("正在安装","Installing"),
                uninstall?L("正在移除应用及资源管理器菜单。","Removing the app and Explorer commands."):
                L("正在复制并压缩程序文件，配置资源管理器右键菜单。","Copying and compressing files and configuring Explorer commands."));
        });
    }

    async void Start(object sender,EventArgs e)
    {
        if(finished)
        {
            if(Result!=0 && Result!=3010 && Result!=1602 && File.Exists(Log))
            {
                try { Process.Start(Path.Combine(Environment.SystemDirectory,"notepad.exe"),"\""+Log+"\""); }
                catch(Exception ex){MessageBox.Show(ex.Message);}
            }
            else Close();
            return;
        }
        if(busy)return;
        bool machine=global.Checked;
        var directory=Repair?Setup.Existing(machine):custom.Checked?path.Text:Setup.DefaultPath(machine);
        if(!uninstall)
        {
            try
            {
                directory=Setup.Normalize(directory);
                var existing=Setup.Existing(machine);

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
        bool classicInstall=classic;
        if(!uninstall && !classic && MenuTrust.Missing){
            var choice=MenuTrust.Ask(this,zh);
            if(choice==DialogResult.Cancel)return;
            TrustConsent=choice==DialogResult.Yes;
            classicInstall=!TrustConsent;
        }
        choices.Visible=false;
        ClientSize=new Size(S(536),S(374));
        primary.Top=secondary.Top=ClientSize.Height-S(59);
        busy=true;
        secondary.Text=L("取消","Cancel");
        secondary.Enabled=true;
        CancelButton=secondary;
        primary.Visible=false;
        secondary.Left=primary.Left;
        secondary.Visible=!uninstall;
        secondary.Focus();
        progress.Visible=true;
        UpdatePage(L("正在准备","Preparing"),L("正在解包，请稍候。","Unpacking files. Please wait."));
        Result=await Task.Run(()=>Setup.Run(classicInstall,uninstall,this,machine,directory));
        secondary.Enabled=false;
        if(Result==0 || Result==3010){progress.Value=100;}
        finished=true;busy=false;progress.Visible=false;
        primary.Visible=true;
        secondary.Left=S(234);
        primary.Enabled=secondary.Enabled=true;
        if(Result==1602){
            secondary.Visible=false;
            primary.Text=L("完成","Finish");
            UpdatePage(L("安装已取消","Installation canceled"),L("安装程序已停止。","Setup has stopped."));
            return;
        }
        bool ok=Result==0 || Result==3010;
        secondary.Visible=!ok && File.Exists(Log);
        secondary.Text=L("关闭","Close");
        primary.Text=secondary.Visible?L("查看日志","View log"):L("完成","Finish");
        UpdatePage(ok?(uninstall?L("卸载完成","Uninstalled"):L("安装完成","Installation complete")):
            L("操作未完成","Setup failed"),ok?(Result==3010?L("请重新启动 Windows 以完成更改。","Restart Windows to finish."):
            uninstall?L("你的个人设置和转换文件已保留。","Your settings and converted files have been kept."):
            L("可从开始菜单打开 File Converter，或右键单击文件开始转换。","Open File Converter from Start or right-click a file to convert it.")):
            Failure??Explain(Result));
    }
}
