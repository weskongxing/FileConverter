using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json;
using FileConverter;
using FileConverter.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Dispatching;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.Graphics;
using WinRT.Interop;
using static FileConverter.Services.SettingsService;

namespace Fluent;
public sealed partial class App : Application
{
    readonly SettingsService service=new();
    Settings cfg;
    TaskCenter center;
    Mutex singleton;
    readonly string channel="Weskongxing.FileConverter."+System.Diagnostics.Process.GetCurrentProcess().SessionId+
        (Environment.GetEnvironmentVariable("FC_TEST_HOME")==null?"":".test");
    readonly List<string> log=new();
    readonly List<string> inputs=new();
    readonly List<Batch> batches=new();
    readonly HashSet<Guid> seen=new();
    readonly List<Action> refresh=new();
    readonly StackPanel page=Column(18);
    readonly StackPanel progress=Column(12);
    readonly TextBlock totals=Text("",20);
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(350)};
    Window main,monitor;
    NavigationView nav;
    Tray tray;
    bool background,asking,quitting,active;
    DateTime? doneAt;
    string error;
    record Request(Guid Id,string Preset,string[] Files,bool Settings,bool Version);
    record Batch(string Title,Work[] Items);
    public App(){InitializeComponent();}
    bool Running=>batches.Any(b=>b.Items.Any(w=>!w.Finished));

    static Request ReadRequest()
    {
        var args=Environment.GetCommandLineArgs();
        var files=new List<string>();
        string name=null;bool settings=false,version=false;
        for(int i=1;i<args.Length;i++)
            switch(args[i]){
                case "--settings":settings=true;break;
                case "--version":version=true;break;
                case "--verbose":break;
                case "--conversion-preset":name=args[++i];break;
                case "--input-files":
                    var list=Path.GetFullPath(args[++i]);
                    files.AddRange(File.ReadAllLines(list));
                    if (Path.GetDirectoryName(list)==Path.Combine(Home,"Requests") &&
                        Guid.TryParseExact(Path.GetFileNameWithoutExtension(list),"B",out _) && Path.GetExtension(list)==".txt")
                        File.Delete(list);
                    break;
                default:if(!args[i].StartsWith("--"))files.Add(args[i]);break;
            }
        return new(Guid.NewGuid(),name,files.Select(Path.GetFullPath).ToArray(),settings,version);
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        var argv=Environment.GetCommandLineArgs();
        if(argv.Length==2 && argv[1]=="--version"){
            Console.WriteLine(typeof(App).Assembly.GetName().Version);Exit();return;
        }
        if(argv.Length==2 && argv[1] is "--register-shell-extension" or "--unregister-shell-extension")
        {
            try{
                if(argv[1]=="--unregister-shell-extension")
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                        Path.Combine(Environment.SystemDirectory,"WindowsPowerShell","v1.0","powershell.exe"),
                        "-NoProfile -NonInteractive -Command \"Get-AppxPackage -Name weskongxing.FileConverter | Where-Object { $_.Publisher -eq 'CN=weskongxing.FileConverter' } | Remove-AppxPackage\"")
                        {UseShellExecute=false,CreateNoWindow=true});
                }
                else await Identity.Register();
            }
            catch(Exception ex){
                Directory.CreateDirectory(Home);
                File.WriteAllText(Path.Combine(Home,"Registration.log"),ex.ToString());
                Environment.ExitCode=1;
            }
            Exit();return;
        }
        Request req;
        try{req=ReadRequest();}catch(Exception e){error=e.Message;req=new(Guid.NewGuid(),null,[],false,false);}
        singleton=new Mutex(true,@"Local\"+channel,out var first);
        if(!first)
        {
            try
            {
                using var pipe=new NamedPipeClientStream(".",channel,PipeDirection.InOut,PipeOptions.CurrentUserOnly);
                await pipe.ConnectAsync(12000);
                var bytes=JsonSerializer.SerializeToUtf8Bytes(req);
                await pipe.WriteAsync(bytes);await pipe.WriteAsync(new byte[]{10});
                if(pipe.ReadByte()!=1)throw new IOException("主实例未确认接收。");
                Exit();return;
            }
            catch(Exception e){error=e.Message;ShowError();return;}
        }
        Directory.CreateDirectory(Home);
        FileConverter.Diagnostics.Debug.Message+=msg=>{lock(log){if(log.Count>1000)log.RemoveAt(0);log.Add(msg);}};
        try{cfg=service.Read(File.Exists(UserFile)?UserFile:Defaults);Apply(cfg);}
        catch(Exception e){error=e.Message;cfg=service.Read(Defaults);}
        center=new(cfg.MaximumNumberOfSimultaneousConversions);
        timer.Tick+=(_,_)=>Tick();
        _=Listen(DispatcherQueue.GetForCurrentThread());
        Handle(req);
    }

    async Task Listen(DispatcherQueue ui)
    {
        while(!quitting)
        {
            try
            {
                using var pipe=new NamedPipeServerStream(channel,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync().ConfigureAwait(false);
                using var deadline=new CancellationTokenSource(15000);
                using var reader=new StreamReader(pipe);
                var r=JsonSerializer.Deserialize<Request>(await reader.ReadLineAsync(deadline.Token));
                var ack=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                if(!ui.TryEnqueue(()=>{try{Handle(r);ack.TrySetResult(true);}catch(Exception ex){ack.TrySetException(ex);}}))return;
                await ack.Task;
                pipe.WriteByte(1);
            }
            catch(Exception ex){FileConverter.Diagnostics.Debug.Log(ex.Message);await Task.Delay(150).ConfigureAwait(false);}
        }
    }

    void Handle(Request r)
    {
        if(!seen.Add(r.Id))return;
        if(r.Preset==null && r.Files.Length==0 && !r.Settings && !r.Version && main!=null){
            main.AppWindow.Show();main.Activate();return;
        }
        if(r.Preset!=null)
        {
            var p=cfg.GetPresetFromName(r.Preset);
            if(p!=null && r.Files.Length>0 && r.Files.All(f=>File.Exists(f)&&p.InputTypes.Contains(Extension(f))))
            { Submit(p,r.Files);return; }
            error="预设与文件不匹配，或文件不存在。";
        }
        inputs.AddRange(r.Files.Where(File.Exists));
        OpenMain(r.Settings?3:r.Version?4:0);
    }

    static StackPanel Column(double spacing=8)=>new(){Spacing=spacing,HorizontalAlignment=HorizontalAlignment.Stretch};
    static TextBlock Text(string s,double size=14)=>new(){Text=s,FontSize=size,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
    static Button Button(string label,Action click,bool primary=false)
    {
        var b=new Button{Content=label,VerticalAlignment=VerticalAlignment.Center};
        AutomationProperties.SetName(b,label);
        if(primary)b.Style=(Style)Current.Resources["AccentButtonStyle"];
        b.Click+=(_,_)=>click();return b;
    }
    static Grid Row(UIElement left,params UIElement[] rest)
    {
        var g=new Grid{ColumnSpacing=10};
        g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        g.Children.Add(left);
        foreach(var el in rest){g.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});Grid.SetColumn((FrameworkElement)el,g.Children.Count);g.Children.Add(el);}
        return g;
    }
    static Border Card(UIElement body)=>new(){
        Padding=new Thickness(16),CornerRadius=new CornerRadius(8),Child=body,
        Background=(Brush)Current.Resources["CardBackgroundFillColorDefaultBrush"],
        BorderBrush=(Brush)Current.Resources["CardStrokeColorDefaultBrush"],BorderThickness=new Thickness(1)};
    static ScrollViewer Scroll(FrameworkElement body)=>new(){Content=body,HorizontalContentAlignment=HorizontalAlignment.Stretch};
    static Window Frame(string title,int width,int height,UIElement body)
    {
        var w=new Window{Title=title,ExtendsContentIntoTitleBar=true};
        var layout=new Grid();
        layout.RowDefinitions.Add(new(){Height=GridLength.Auto});layout.RowDefinitions.Add(new());
        var header=WithIcon("\uE8EE",Text(title,13));header.Height=42;header.Margin=new Thickness(16,0,128,0);
        layout.Children.Add(header);w.SetTitleBar(header);
        Grid.SetRow((FrameworkElement)body,1);layout.Children.Add(body);w.Content=layout;
        var titleBar=w.AppWindow.TitleBar;
        titleBar.ButtonBackgroundColor=Microsoft.UI.Colors.Transparent;
        titleBar.ButtonInactiveBackgroundColor=Microsoft.UI.Colors.Transparent;
        void Theme()=>titleBar.ButtonForegroundColor=layout.ActualTheme==ElementTheme.Dark?Microsoft.UI.Colors.White:Microsoft.UI.Colors.Black;
        layout.ActualThemeChanged+=(_,_)=>Theme();Theme();
        w.AppWindow.Resize(new SizeInt32(width,height));
        if(Microsoft.UI.Composition.SystemBackdrops.MicaController.IsSupported())w.SystemBackdrop=new MicaBackdrop();
        return w;
    }
    void ShowError()
    {
        var w=Frame("File Converter",540,200,Text(error));
        w.Closed+=(_,_)=>Exit();w.Activate();
    }
    void OpenMain(int index)
    {
        if(main==null)
        {
            nav=new NavigationView{IsBackButtonVisible=NavigationViewBackButtonVisible.Collapsed,IsSettingsVisible=false,PaneDisplayMode=NavigationViewPaneDisplayMode.Auto,OpenPaneLength=182,ExpandedModeThresholdWidth=820,Content=Scroll(page)};
            page.Margin=new Thickness(28,20,28,32);
            string[] labels=["文件转换","任务中心","转换预设","设置","关于与帮助"];
            Symbol[] icons=[Symbol.Home,Symbol.List,Symbol.Library,Symbol.Setting,Symbol.Help];
            for(int i=0;i<labels.Length;i++)nav.MenuItems.Add(new NavigationViewItem{Content=labels[i],Icon=new SymbolIcon(icons[i]),Tag=i});
            nav.SelectionChanged+=(_,e)=>{if(e.SelectedItem is NavigationViewItem item)Render((int)item.Tag);};
            main=Frame("File Converter",1080,760,nav);
            main.AppWindow.Closing+=(_,e)=>{if(quitting)return;e.Cancel=true;main.AppWindow.Hide();FinishIfIdle();};
        }
        var target=nav.MenuItems[index];
        if(nav.SelectedItem==target)Render(index);else nav.SelectedItem=target;
        main.AppWindow.Show();main.Activate();
    }
    void Render(int index)
    {
        pageRefresh.Clear();page.Children.Clear();
        page.Children.Add(Text(((NavigationViewItem)nav.MenuItems[index]).Content.ToString(),28));
        if(error!=null){page.Children.Add(new InfoBar{Title=error,Severity=InfoBarSeverity.Error,IsOpen=true});error=null;}
        switch(index){
            case 0:HomePage();break;
            case 1:JobsPage();break;
            case 2:Presets();break;
            case 3:Preferences();break;
            case 4:About();break;
        }
    }
    async Task<string[]> Pick(bool xml=false)
    {
        var picker=new FileOpenPicker();InitializeWithWindow.Initialize(picker,WindowNative.GetWindowHandle(main));
        picker.FileTypeFilter.Add(xml?".xml":"*");
        return (await picker.PickMultipleFilesAsync()).Select(f=>f.Path).ToArray();
    }
    void HomePage()
    {
        var groups=GroupFiles(cfg,inputs);
        var selected=new List<(Group,ComboBox)>();
        var drop=Column(12);
        drop.HorizontalAlignment=HorizontalAlignment.Center;
        drop.Children.Add(Glyph("\uE8E5",38));
        var prompt=Text("将文件拖放到这里",21);prompt.HorizontalAlignment=HorizontalAlignment.Center;drop.Children.Add(prompt);
        var hint=Text("图片、音视频和文档将按可用预设自动分组",13);hint.Opacity=.7;drop.Children.Add(hint);
        var add=Button("＋  选择文件",async ()=>{inputs.AddRange(await Pick());Render(0);},true);
        add.HorizontalAlignment=HorizontalAlignment.Center;drop.Children.Add(add);
        var area=Card(drop);area.Padding=new Thickness(18,28,18,28);
        area.AllowDrop=true;
        area.DragOver+=(_,e)=>{if(e.DataView.Contains(StandardDataFormats.StorageItems))e.AcceptedOperation=DataPackageOperation.Copy;};
        area.Drop+=async (_,e)=>{foreach(var file in await e.DataView.GetStorageItemsAsync())if(file is StorageFile f)inputs.Add(f.Path);Render(0);};
        page.Children.Add(area);
        if(groups.Count==0)Shortcuts();
        foreach(var g in groups)
        {
            var box=Column();
            var select=new ComboBox{ItemsSource=g.Choices,DisplayMemberPath="FullName",SelectedIndex=g.Choices.Count>0?0:-1,MaxWidth=320};
            string id=g.Files[0];
            if(preferred.TryGetValue(id,out var choice)&&g.Choices.FirstOrDefault(p=>p.FullName==choice) is {} prior)select.SelectedItem=prior;
            select.SelectionChanged+=(_,_)=>{if(select.SelectedItem is ConversionPreset p){preferred[id]=p.FullName;sessionOptions.Remove(id);}};
            var title=g.Choices.Count==0?"无兼容预设":g.Category switch{"Audio"=>"音频","Video"=>"视频","Image"=>"图片","Animated Image"=>"动图","Document"=>"文档",_=>"其他"};
            var edit=Button("参数",()=>{if(select.SelectedItem is ConversionPreset p)ConfigureGroup(id,sessionOptions.GetValueOrDefault(id,p));});
            edit.IsEnabled=g.Choices.Count>0;
            box.Children.Add(Row(Text(title+"  ·  "+g.Files.Count,18),select,edit));
            if(g.Choices.Count>0)selected.Add((g,select));
            foreach(var f in g.Files)box.Children.Add(Row(Text(Path.GetFileName(f)),Button("移除",()=>{inputs.RemoveAll(x=>x==f);Render(0);})));
            page.Children.Add(Card(box));
        }
        if(groups.Count>0)
        {
            var start=Button("开始转换",()=>{
                foreach(var (group,box) in selected)
                {
                    var preset=(ConversionPreset)box.SelectedItem;
                    if(sessionOptions.Remove(group.Files[0],out var custom)&&custom.FullName==preset.FullName)preset=custom;
                    Submit(preset,group.Files);
                    inputs.RemoveAll(f=>group.Files.Contains(f));
                }
                Render(0);
            },true);
            start.IsEnabled=selected.Count>0;
            page.Children.Add(Row(Text("已选择 "+inputs.Distinct().Count()+" 个文件"),Button("清空",()=>{inputs.Clear();sessionOptions.Clear();preferred.Clear();Render(0);}),start));
        }
    }
}
