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
    static string DisplayVersion=>System.Diagnostics.FileVersionInfo.GetVersionInfo(typeof(App).Assembly.Location).ProductVersion;
    readonly SettingsService service=new();
    Settings cfg, saved;
    bool readOnly;
    void Persist(bool compactOnly=false){
        try{
            if(readOnly)throw new IOException(L("配置受保护，无法保存。","Settings are protected and cannot be overwritten."));
            var snapshot=Snapshot(compactOnly?saved:cfg);
            if(compactOnly){
                snapshot.CompactMenu=cfg.CompactMenu;
                ApplyCompact(snapshot);
            }else Apply(cfg);
            saved=snapshot;
        }catch{
            cfg=Snapshot(saved);
            if(main!=null)main.DispatcherQueue.TryEnqueue(()=>Render(nav?.SelectedItem is NavigationViewItem {Tag:int i}?i:3));
            throw;
        }
    }
    TaskCenter center;
    Mutex singleton;
    readonly string channel="Weskongxing.FileConverter."+System.Diagnostics.Process.GetCurrentProcess().SessionId+
        ChannelSuffix(Environment.GetEnvironmentVariable("FC_TEST_HOME"));
    readonly List<string> inputs=new();
    readonly List<Batch> batches=new();
    readonly HashSet<Guid> seen=new();
    readonly Queue<Guid> recent=new();
    readonly List<Action> refresh=new();
    StackPanel page=Column(18);
    readonly Border pageHost=new(), settingsHost=new(){Visibility=Visibility.Collapsed};
    readonly Grid pages=new(){Margin=new Thickness(28,20,28,32)};
    readonly StackPanel progress=Column(12);
    readonly TextBlock totals=Text("",20);
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(350)};
    Window main,monitor;
    NavigationView nav;
    Tray tray;
    bool background,asking,quitting,active;
    DateTime? doneAt;
    string error;
    record Request(Guid Id,string Preset,string[] Files,bool Settings,bool Version,bool Presets=false);
    record Batch(string Title,Work[] Items, Guid? RequestId=null);
    public App(){
        InitializeComponent();
        UnhandledException+=(_,e)=>LogFailure("XAML",e.Exception);
        AppDomain.CurrentDomain.UnhandledException+=(_,e)=>LogFailure("CLR",e.ExceptionObject as Exception);
    }
    static void LogFailure(string source,Exception ex){
        try{
            Directory.CreateDirectory(Home);
            File.AppendAllText(Path.Combine(Home,"UI-errors.log"),
                $"{DateTimeOffset.Now:O} {typeof(App).Assembly.GetName().Version} {source} {ex}{Environment.NewLine}");
        }catch(Exception){ /* Error reporting must not raise a second exception. */ }
    }
    bool Running=>batches.Any(b=>b.Items.Any(w=>!w.Finished));

    static void TryRemoveRequest(string path){
        try{File.Delete(path);}catch(Exception ex){LogFailure("Request cleanup",ex);}
    }
    static void ExpireRequests(){
        try{
            var folder=new DirectoryInfo(Path.Combine(Home,"Requests"));
            if(!folder.Exists || folder.Attributes.HasFlag(System.IO.FileAttributes.ReparsePoint))return;
            foreach(var file in folder.EnumerateFiles("*.txt"))
                if(file.LastWriteTimeUtc<DateTime.UtcNow.AddDays(-1) && file.Extension==".txt" &&
                   Guid.TryParseExact(Path.GetFileNameWithoutExtension(file.Name),"B",out _) &&
                   !file.Attributes.HasFlag(System.IO.FileAttributes.ReparsePoint))TryRemoveRequest(file.FullName);
        }catch(Exception ex){LogFailure("Request cleanup",ex);}
    }

    static Request ReadRequest()
    {
        var args=Environment.GetCommandLineArgs();
        var files=new List<string>();
        string name=null;bool settings=false,version=false,presets=false;
        for(int i=1;i<args.Length;i++)
            switch(args[i]){
                case "--presets":presets=true;break;
                case "--settings":settings=true;break;
                case "--version":version=true;break;
                case "--verbose":break;
                case "--conversion-preset":name=args[++i];break;
                case "--input-files":
                    var list=Path.GetFullPath(args[++i]);
                    files.AddRange(File.ReadAllLines(list));
                    if (Path.GetDirectoryName(list)==Path.Combine(Home,"Requests") &&
                        Guid.TryParseExact(Path.GetFileNameWithoutExtension(list),"B",out _) && Path.GetExtension(list)==".txt")
                        TryRemoveRequest(list);
                    break;
                default:if(!args[i].StartsWith("--"))files.Add(args[i]);break;
            }
        return new(Guid.NewGuid(),name,files.Select(Path.GetFullPath).ToArray(),settings,version,presets);
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        // Release the Lite launcher as soon as the managed application is running.
        if(Guid.TryParseExact(Environment.GetEnvironmentVariable("FC_LAUNCH_ID"),"N",out var launchId)){
            Environment.SetEnvironmentVariable("FC_LAUNCH_ID",null);
            Environment.SetEnvironmentVariable("DOTNET_DISABLE_GUI_ERRORS",null);
            if(EventWaitHandle.TryOpenExisting(@"Local\FileConverter-"+launchId.ToString("N"),out var ready))
                using(ready)ready.Set();
        }
        var argv=Environment.GetCommandLineArgs();
        if(argv.Length==2 && argv[1]=="--version"){
            Console.WriteLine(DisplayVersion);Exit();return;
        }
        if(argv.Length==2 && argv[1] is "--register-shell-extension" or "--unregister-shell-extension")
        {
            try{
                if(argv[1]=="--unregister-shell-extension")
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                        Path.Combine(Environment.SystemDirectory,"WindowsPowerShell","v1.0","powershell.exe"),
                        ShellIdentity.RemoveCommand())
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
                using var pipe=new NamedPipeClientStream(".",channel,PipeDirection.InOut,PipeOptions.CurrentUserOnly|PipeOptions.Asynchronous);
                using var timeout=new CancellationTokenSource(20000);
                await pipe.ConnectAsync(12000,timeout.Token);
                var bytes=JsonSerializer.SerializeToUtf8Bytes(req);
                await pipe.WriteAsync(bytes,timeout.Token);await pipe.WriteAsync(new byte[]{10},timeout.Token);
                var reply=new byte[1];
                if(await pipe.ReadAsync(reply,timeout.Token)!=1 || reply[0]!=1)throw new IOException(L("主实例未确认接收。","The main instance did not confirm receipt."));
                Exit();return;
            }
            catch(OperationCanceledException){error=L("请求状态未知，请先检查任务列表。","Request status unknown. Check the queue before retrying.");ShowError();return;}
            catch(Exception e){error=e.Message;ShowError();return;}
        }
        try{
            try{cfg=service.Read(UserFile);}
            catch(FileNotFoundException){cfg=service.Read(Defaults);}
            catch(DirectoryNotFoundException){cfg=service.Read(Defaults);}
            FileConverter.Helpers.Acceleration=cfg.HardwareAccelerationMode;
            Apply(cfg);
        }catch(Exception e){
            LogFailure("Settings",e);
            error=e.Message;
            if(cfg==null){
                readOnly=true;
                if(e is System.Xml.XmlException or InvalidOperationException or FormatException && File.Exists(UserFile)){
                    try{
                        File.Copy(UserFile,UserFile+"."+Guid.NewGuid().ToString("N")+".bak");
                        readOnly=false;
                    }catch(Exception backup){LogFailure("Settings backup",backup);}
                }
                cfg=service.Read(Defaults);
                if(!readOnly)try{Apply(cfg);}catch(Exception retry){LogFailure("Settings recovery",retry);}
            }
        }
        saved=Snapshot(cfg);
        _=Task.Run(ExpireRequests);
        LoadHistory();
        SetLanguage();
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
                if(!ui.TryEnqueue(()=>{try{if(!deadline.IsCancellationRequested)Handle(r);ack.TrySetResult(true);}catch(Exception ex){ack.TrySetException(ex);}}))return;
                await ack.Task.WaitAsync(deadline.Token);
                await pipe.WriteAsync(new byte[]{1},deadline.Token);
            }
            catch(Exception ex){FileConverter.Diagnostics.Debug.Log(ex.Message);await Task.Delay(150).ConfigureAwait(false);}
        }
    }

    void Handle(Request r)
    {
        if(!seen.Add(r.Id))return;
        if(batches.Any(b=>b.RequestId==r.Id && b.Items.Any(w=>!w.Finished))){seen.Remove(r.Id);return;}
        recent.Enqueue(r.Id);
        if(recent.Count>4096)seen.Remove(recent.Dequeue());
        if(r.Preset==null && r.Files.Length==0 && !r.Presets && !r.Settings && !r.Version && main!=null){
            main.AppWindow.Show();main.Activate();return;
        }
        if(r.Preset!=null)
        {
            var p=cfg.GetPresetFromName(r.Preset);
            if(p!=null && r.Files.Length>0 && r.Files.All(f=>File.Exists(f)&&p.InputTypes.Contains(Extension(f))))
            { Submit(p,r.Files,r.Id);return; }
            error=L("预设与文件不匹配，或文件不存在。","The preset is incompatible or the file is missing.");
        }
        inputs.AddRange(r.Files.Where(File.Exists));
        OpenMain(r.Presets?2:r.Settings?3:r.Version?4:0);
    }

    static StackPanel Column(double spacing=8)=>new(){Spacing=spacing,HorizontalAlignment=HorizontalAlignment.Stretch};
    static TextBlock Text(string s,double size=14)=>new(){Text=s,FontSize=size,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
    Button Button(string label,Func<Task> click,bool primary=false)
    {
        async void Invoke(){
            try{await click();}
            catch(Exception ex){ShowActionError(ex);}
        }
        return Button(label,Invoke,primary);
    }
    void ShowActionError(Exception ex){
        if(page?.XamlRoot!=null)page.Children.Insert(0,new InfoBar{Severity=InfoBarSeverity.Error,Title=ex.Message,IsOpen=true});
        else error=ex.Message;
    }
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
    static ScrollViewer Scroll(FrameworkElement body)
    {
        var viewer=new ScrollViewer{Content=body,HorizontalContentAlignment=HorizontalAlignment.Stretch};
        viewer.Loaded+=(_,_)=>HideIdleBars(viewer);
        return viewer;
    }
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<DependencyObject,object> tracked=new();
    static void HideIdleBars(DependencyObject root)
    {
        if(root==null)return;
        if(root is Microsoft.UI.Xaml.Controls.Primitives.ScrollBar bar && !tracked.TryGetValue(bar,out _)){
            tracked.Add(bar,new object());
            bar.Opacity=0;
            var idle=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(850)};
            void Reveal(){bar.Opacity=1;idle.Stop();idle.Start();}
            idle.Tick+=(_,_)=>{idle.Stop();bar.Opacity=0;};
            bar.PointerEntered+=(_,_)=>Reveal();
            bar.PointerMoved+=(_,_)=>Reveal();
            bar.ValueChanged+=(_,_)=>Reveal();
            bar.Unloaded+=(_,_)=>{idle.Stop();bar.Opacity=0;};
        }
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)HideIdleBars(VisualTreeHelper.GetChild(root,i));
    }
    Window Frame(string title,int width,int height,UIElement body)
    {
        var w=new Window{Title=title,ExtendsContentIntoTitleBar=true};
        var layout=new Grid{IsTabStop=true,Background=new SolidColorBrush(Microsoft.UI.Colors.Transparent)};
        layout.RowDefinitions.Add(new(){Height=GridLength.Auto});layout.RowDefinitions.Add(new());

        var logo=new Image{Width=20,Height=20,Source=new Microsoft.UI.Xaml.Media.Imaging.SvgImageSource(new Uri(Path.Combine(AppContext.BaseDirectory,"Logo.svg")))};
        var header=Row(new StackPanel{Orientation=Orientation.Horizontal,Spacing=10,Children={logo,Text(title,13)}});
        w.AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory,"App.ico"));header.Height=42;header.Margin=new Thickness(16,0,128,0);
        var titleRow=new Grid();
        titleRow.Children.Add(header);
        if(body is NavigationView pane){
            pane.IsPaneToggleButtonVisible=false;
            var toggle=Button(L("切换侧栏","Toggle navigation"),()=>pane.IsPaneOpen=!pane.IsPaneOpen);
            toggle.Style=(Style)Current.Resources["SubtleButtonStyle"];
            toggle.Content=new FontIcon{Glyph="\uE700",FontSize=16};
            toggle.HorizontalAlignment=HorizontalAlignment.Left;
            toggle.Margin=new Thickness(6,0,0,0);
            toggle.Width=40;
            header.Margin=new Thickness(56,0,128,0);
            titleRow.Children.Add(toggle);
        }
        layout.Children.Add(titleRow);w.SetTitleBar(header);
        Grid.SetRow((FrameworkElement)body,1);layout.Children.Add(body);w.Content=layout;
        var titleBar=w.AppWindow.TitleBar;
        titleBar.ButtonBackgroundColor=Microsoft.UI.Colors.Transparent;
        titleBar.ButtonInactiveBackgroundColor=Microsoft.UI.Colors.Transparent;
        void Theme()=>titleBar.ButtonForegroundColor=layout.ActualTheme==ElementTheme.Dark?Microsoft.UI.Colors.White:Microsoft.UI.Colors.Black;
        layout.ActualThemeChanged+=(_,_)=>{Theme();if(layout.Tag is Surface surface)layout.DispatcherQueue.TryEnqueue(()=>Recolor(layout,surface.Solid));};Theme();
        w.AppWindow.Resize(new SizeInt32(width,height));
        if(cfg!=null)PaintWindow(w);
        layout.AddHandler(UIElement.PointerPressedEvent,new Microsoft.UI.Xaml.Input.PointerEventHandler((_,e)=>{
            if(Microsoft.UI.Xaml.Input.FocusManager.GetFocusedElement(layout.XamlRoot) is not TextBox editor)return;
            for(var node=e.OriginalSource as DependencyObject;node!=null;node=VisualTreeHelper.GetParent(node))
                if(node==editor)return;
            editor.Select(0,0);
            layout.Focus(FocusState.Programmatic);
        }),true);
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
            var viewport=Scroll(pages);
            viewport.Background=new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            viewport.AllowDrop=true;
            nav=new NavigationView{IsBackButtonVisible=NavigationViewBackButtonVisible.Collapsed,IsSettingsVisible=false,PaneDisplayMode=NavigationViewPaneDisplayMode.Auto,OpenPaneLength=182,ExpandedModeThresholdWidth=820,Content=viewport};
            pages.Children.Add(pageHost);pages.Children.Add(settingsHost);
            string[] labels=[L("文件转换","Convert files"),L("历史任务","History"),L("转换预设","Presets"),L("设置","Settings"),L("关于","About")];
            Symbol[] icons=[Symbol.Home,Symbol.List,Symbol.Library,Symbol.Setting,Symbol.Help];
            for(int i=0;i<3;i++)nav.MenuItems.Add(new NavigationViewItem{Content=labels[i],Icon=new SymbolIcon(icons[i]),Tag=i});
            var about=new NavigationViewItem{Content=labels[4],Icon=new SymbolIcon(icons[4]),Tag=4};
            nav.FooterMenuItems.Add(about);
            nav.FooterMenuItems.Add(new NavigationViewItem{Content=labels[3],Icon=new SymbolIcon(icons[3]),Tag=3});
            NavigationViewItem last=null;
            viewport.AddHandler(UIElement.DragOverEvent,new DragEventHandler((_,e)=>{
                if(nav.SelectedItem is NavigationViewItem{Tag:0}&&e.DataView.Contains(StandardDataFormats.StorageItems)){
                    e.AcceptedOperation=DataPackageOperation.Copy;e.Handled=true;
                }
            }),true);
            viewport.AddHandler(UIElement.DropEvent,new DragEventHandler(async (_,e)=>{
                if(nav.SelectedItem is not NavigationViewItem{Tag:0})return;
                if(!e.DataView.Contains(StandardDataFormats.StorageItems))return;
                e.Handled=true;
                var pending=e.GetDeferral();
                try{
                    foreach(var file in await e.DataView.GetStorageItemsAsync())
                        if(file is StorageFile f && !string.IsNullOrWhiteSpace(f.Path))inputs.Add(f.Path);
                    if(nav.SelectedItem is NavigationViewItem{Tag:0})OpenMain(0);
                }catch(Exception ex){ShowActionError(ex);}
                finally{pending.Complete();}
            }),true);
            nav.SelectionChanged+=(_,e)=>{
                if(e.SelectedItem is not NavigationViewItem item)return;
                if(item==about){nav.SelectedItem=last;About();return;}
                if(item==last)return;
                last=item;
                nav.DispatcherQueue.TryEnqueue(()=>{
                    if(!quitting && nav.SelectedItem==item)Try(()=>Render((int)item.Tag));
                });
            };
            main=Frame("File Converter",1080,760,nav);
            main.AppWindow.Closing+=(_,e)=>{if(quitting)return;e.Cancel=true;main.AppWindow.Hide();FinishIfIdle();};
        }
        if(index==4){OpenMain(0);page.DispatcherQueue.TryEnqueue(About);return;}
        var target=index==3?nav.FooterMenuItems[1]:nav.MenuItems[index];
        if(nav.SelectedItem==target)Try(()=>Render(index));else nav.SelectedItem=target;
        EnsureTray(main);
        main.AppWindow.Show();main.Activate();
    }
    void Render(int index)
    {
        // Never clear live WinUI collections from a navigation or input callback.
        // Keep settings controls attached while Explorer activations replace the work page.
        var settings=index==3;
        pageHost.Visibility=settings?Visibility.Collapsed:Visibility.Visible;
        settingsHost.Visibility=settings?Visibility.Visible:Visibility.Collapsed;
        page=Column(18);
        (settings?settingsHost:pageHost).Child=page;
        page.Children.Add(Text(((NavigationViewItem)nav.SelectedItem).Content.ToString(),28));
        if(error!=null){page.Children.Add(new InfoBar{Title=error,Severity=InfoBarSeverity.Error,IsOpen=true});error=null;}
        page.DispatcherQueue.TryEnqueue(()=>HideIdleBars(nav));
        switch(index){
            case 0:HomePage();break;
            case 1:JobsPage();break;
            case 2:Presets();break;
            case 3:Preferences();break;

        }
    }
    async Task<string[]> Pick(bool xml=false)
    {
        var picker=new FileOpenPicker();InitializeWithWindow.Initialize(picker,WindowNative.GetWindowHandle(main));
        picker.FileTypeFilter.Add(xml?".xml":"*");
        return (await picker.PickMultipleFilesAsync()).Select(f=>f.Path).ToArray();
    }
    bool aboutOpen;
    readonly HashSet<string> custom=new(),collapsed=new();
    void RemoveInputs(IEnumerable<string> files)
    {
        foreach(var file in files.ToArray()){
            inputs.RemoveAll(x=>StringComparer.OrdinalIgnoreCase.Equals(x,file));
            sessionOptions.Remove(file);preferred.Remove(file);custom.Remove(file);collapsed.Remove(file);
        }
    }
    void HomePage()
    {
        var groups=GroupFiles(cfg,inputs);
        var add=Button(L("＋  选择文件","＋  Add files"),async ()=>{inputs.AddRange(await Pick());OpenMain(0);},true);
        if(groups.Count==0)
        {
            var drop=Column(12);
            drop.HorizontalAlignment=HorizontalAlignment.Center;
            drop.Children.Add(Glyph("\uE8E5",38));
            var prompt=Text(L("将文件拖放到这里","Drop files here"),21);prompt.HorizontalAlignment=HorizontalAlignment.Center;drop.Children.Add(prompt);
            var hint=Text(L("图片、音视频和文档将按可用预设自动分组","Images, media and documents are grouped by compatible presets."),13);hint.Opacity=.7;drop.Children.Add(hint);
            add.HorizontalAlignment=HorizontalAlignment.Center;drop.Children.Add(add);
            var area=Card(drop);area.Padding=new Thickness(18,28,18,28);
            page.Children.Add(area);Shortcuts();return;
        }
        page.Children[0]=Row(Text(L("文件转换","Convert files"),28),add);
        var jobs=new List<Func<Batch>>();
        foreach(var g in groups)
        {
            var title=g.Choices.Count==0?L("无兼容预设","No compatible preset"):g.Category switch{"Audio"=>L("音频","Audio"),"Video"=>L("视频","Video"),"Image"=>L("图片","Images"),"Animated Image"=>L("动图","Animation"),"Document"=>L("文档","Documents"),_=>L("其他","Other")};
            var items=Column(10);
            var names=g.Choices.Select(p=>p.FullName).ToArray();
            var common=new ComboBox{ItemsSource=names.Prepend(L("自定义","Custom")).ToArray(),Width=145,IsEnabled=names.Length>0};
            AutomationProperties.SetName(common,L("本组目标格式","Group output format"));
            var editors=new List<ComboBox>();
            var values=new Dictionary<string,ConversionPreset>();
            bool syncing=false;
            var edit=Button(L("参数","Options"),()=>{
                var distinct=values.Values.DistinctBy(p=>p.FullName).ToArray();
                void Change(ConversionPreset p)=>Configure(p,true,v=>{
                    foreach(var f in g.Files.Where(f=>values[f].FullName==p.FullName))sessionOptions[f]=values[f]=v;
                });
                if(distinct.Length==1)Change(distinct[0]);
                else{
                    var menu=new MenuFlyout();
                    foreach(var preset in distinct){
                        var option=new MenuFlyoutItem{Text=preset.FullName};
                        option.Click+=(_,_)=>Change(preset);menu.Items.Add(option);
                    }
                    menu.ShowAt(common);
                }
            });
            edit.IsEnabled=names.Length>0;
            var header=Row(Text(title+"  ·  "+g.Files.Count,17),common,edit,Button(L("移除全部","Remove all"),()=>{RemoveInputs(g.Files);Render(0);}));
            foreach(var file in g.Files)
            {
                var label=Text(Path.GetFileName(file));ToolTipService.SetToolTip(label,file);
                var remove=Button(L("移除","Remove"),()=>{RemoveInputs([file]);Render(0);});
                remove.Width=80;remove.Margin=new Thickness(0,0,44,0);
                if(names.Length==0){items.Children.Add(Row(label,remove));continue;}
                var choices=cfg.ConversionPresets.Where(p=>p.InputTypes.Contains(Extension(file))).ToArray();
                var preset=choices.FirstOrDefault(p=>p.FullName==preferred.GetValueOrDefault(file))??g.Choices[0];
                preferred[file]=preset.FullName;
                values[file]=sessionOptions.TryGetValue(file,out var saved)&&saved.FullName==preset.FullName?saved:preset;
                var select=new ComboBox{ItemsSource=choices.Select(p=>p.FullName).ToArray(),SelectedItem=preset.FullName,Width=145};
                AutomationProperties.SetName(select,label.Text+L(" 目标格式"," output format"));
                editors.Add(select);
                select.SelectionChanged+=(_,_)=>{
                    if(syncing||select.SelectedItem is not string name||name==preferred.GetValueOrDefault(file)||!inputs.Contains(file))return;
                    preferred[file]=name;values[file]=choices.First(p=>p.FullName==name);sessionOptions.Remove(file);
                    custom.UnionWith(g.Files);common.SelectedIndex=0;
                };
                var options=Button(L("参数","Options"),()=>Configure(values[file],false,v=>sessionOptions[file]=values[file]=v));
                items.Children.Add(Row(label,select,options,remove));
            }
            if(names.Length>0){
                var first=preferred[g.Files[0]];
                common.SelectedIndex=g.Files.Any(f=>custom.Contains(f)||preferred[f]!=first)?0:Array.IndexOf(names,first)+1;
                common.SelectionChanged+=(_,_)=>{
                    if(common.SelectedIndex<=0){custom.UnionWith(g.Files);return;}
                    if(common.SelectedIndex>g.Choices.Count)return;
                    var p=g.Choices[common.SelectedIndex-1];
                    syncing=true;
                    try{
                        custom.ExceptWith(g.Files);
                        foreach(var f in g.Files){values[f]=p;preferred[f]=p.FullName;sessionOptions.Remove(f);}
                        foreach(var box in editors)box.SelectedItem=p.FullName;
                    }finally{syncing=false;}
                };
                jobs.Add(()=>new Batch(common.SelectedIndex==0?title+L(" · 自定义"," · Custom"):(string)common.SelectedItem,g.Files.Select(f=>new Work(values[f],f,true)).ToArray()));
            }
            var section=new Expander{Header=header,Content=items,CornerRadius=new CornerRadius(10),IsExpanded=!g.Files.Any(collapsed.Contains),HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Stretch};
            section.Collapsed+=(_,_)=>collapsed.UnionWith(g.Files.Where(inputs.Contains));
            section.Expanding+=(_,_)=>collapsed.ExceptWith(g.Files);
            page.Children.Add(section);
        }
        var start=Button(L("开始转换","Convert"),()=>{
            foreach(var make in jobs){var b=make();Submit(b);RemoveInputs(b.Items.Select(w=>w.Input));}
            Render(0);
        },true);
        start.IsEnabled=jobs.Count>0;
        page.Children.Add(Row(Text(L("已选择 ","Selected ")+groups.Sum(g=>g.Files.Count)+L(" 个文件"," files")),Button(L("清空","Clear"),()=>{RemoveInputs(inputs);Render(0);}),start));
    }
}
