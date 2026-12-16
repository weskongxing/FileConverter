using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using FileConverter;
using FileConverter.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using WinRT.Interop;
using static FileConverter.Services.SettingsService;
namespace Fluent;
public sealed partial class App
{
    static ComboBox Choose(string title,IEnumerable<string> options,string current)
        =>new(){Header=title,ItemsSource=options.ToArray(),SelectedItem=current,HorizontalAlignment=HorizontalAlignment.Stretch};
    static TextBox Field(string title,string value){
        var box=new TextBox{Header=title,VerticalContentAlignment=VerticalAlignment.Center,Text=value??""};
        box.Resources["TextControlBorderBrushFocused"]=Current.Resources["TextControlBorderBrushFocused"];
        return box;
    }
    static ToggleSwitch Toggle(string title,bool value)=>new(){Header=title,MinWidth=0,HorizontalAlignment=HorizontalAlignment.Right,OnContent=L("开","On"),OffContent=L("关","Off"),IsOn=value};
    void Try(Action action)
    {
        try{action();}
        catch(Exception ex){page.Children.Insert(Math.Min(1,page.Children.Count),new InfoBar{Severity=InfoBarSeverity.Error,Title=ex.Message,IsOpen=true});}
    }
    void Preferences()
    {
        var body=Column(16);
        var count=new NumberBox{Header=L("同时转换的文件数（0 为自动）","Concurrent conversions"),Minimum=0,Maximum=128,Value=cfg.MaximumNumberOfSimultaneousConversions,SpinButtonPlacementMode=NumberBoxSpinButtonPlacementMode.Hidden};
        var delay=new NumberBox{Header=L("完成后等待秒数","Delay in seconds"),Minimum=0,Maximum=10,Value=cfg.DurationBetweenEndOfConversionsAndApplicationExit,SpinButtonPlacementMode=NumberBoxSpinButtonPlacementMode.Hidden};
        var auto=Toggle(L("全部成功后自动关闭进度窗口","Close on success"),cfg.ExitApplicationWhenConversionsFinished);
        var copy=Toggle(L("完成后复制输出文件到剪贴板","Copy results"),cfg.CopyFilesInClipboardAfterConversion);
        var bg=Toggle(L("关闭进度窗口时直接转入后台","Continue in background"),cfg.CloseMode=="Background");
        var compact=Toggle(L("精简右键菜单","Compact context menu"),cfg.CompactMenu);
        var icons=Toggle(L("右键菜单显示预设图标","Preset icons"),cfg.DisplayPresetIcons);
        var hw=Choose(L("硬件加速","Hardware acceleration"),Enum.GetNames<Helpers.HardwareAccelerationMode>(),cfg.HardwareAccelerationMode.ToString());
        void Option(string glyph,string title,string hint,FrameworkElement control){
            if(control is ToggleSwitch t)t.Header=null;
            if(control is NumberBox n){n.Header=null;n.Width=132;n.VerticalAlignment=VerticalAlignment.Center;n.VerticalContentAlignment=VerticalAlignment.Center;
                n.Loaded+=(_,_)=>{
                    if(n.FindName("InputBox") is TextBox input)input.VerticalContentAlignment=VerticalAlignment.Center;
                };}
            if(control is ComboBox c){c.Header=null;c.Width=132;c.VerticalAlignment=VerticalAlignment.Center;}
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(control,title);
            body.Children.Add(Card(Row(WithIcon(glyph,Caption(title,hint)),control)));
        }
        body.Spacing=6;
        AppearanceOptions(body,Option);
        body.Children.Add(Text(L("转换","Conversion"),18));
        Option("\uE950",L("并发任务上限","Concurrent conversions"),L("设为 0 时自动分配，调整后正在运行的任务会继续完成","0 for automatic. Running tasks will finish."),count);
        Option("\uE7F4",L("硬件加速","Hardware acceleration"),L("H.264 编码使用的图形处理器","Graphics processor for H.264 encoding"),hw);
        Option("\uE8C8",L("复制转换结果","Copy results"),L("完成后将文件复制到剪贴板","Copy output files to the clipboard"),copy);
        body.Children.Add(Text(L("启动和行为","Startup and behavior"),18));
        Option("\uE81C",L("成功后自动关闭","Close on success"),L("仅在全部转换成功时关闭进度窗口","Close progress when all files succeed"),auto);
        Option("\uE823",L("延迟关闭","Close delay"),L("转换完成后延后关闭窗口的时间","Time to wait before closing the window after conversion"),delay);
        Option("\uE73F",L("后台运行","Background mode"),L("关闭进度窗口时直接转入后台","Continue in background"),bg);
        void CompactOption()=>Option("\uE712",L("精简右键菜单","Compact context menu"),
            L("最多显示 12 个预设，点击“更多”将所选文件导入转换页","Show up to 12 presets. Choose More to import the selection into Convert files."),compact);
        bool modern=OperatingSystem.IsWindowsVersionAtLeast(10,0,22000);
        if(!modern)CompactOption();
        Option("\uE700",L("预设图标","Preset icons"),L("在现代右键菜单中显示图标","Show icons in the modern context menu"),icons);
        if(modern)CompactOption();
        if(OperatingSystem.IsWindowsVersionAtLeast(10,0,22000))
            body.Children.Add(Card(Row(Caption(L("资源管理器右键菜单","File Explorer context menu"),L("部分 Windows 版本会将扩展收起到“应用扩展”中。","Windows may group commands under App extensions.")),Button(L("系统设置","System settings"),()=>Try(()=>Process.Start(new ProcessStartInfo("ms-settings:personalization-contextmenu"){UseShellExecute=true}))))));
        if(OperatingSystem.IsWindowsVersionAtLeast(10,0,22000)){
            var installed=Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\weskongxing\FileConverter","InstallPath",null) as string
                ?? Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\Software\weskongxing\FileConverter","InstallPath",null) as string;
            if(string.Equals(installed?.TrimEnd('\\'),AppContext.BaseDirectory.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase)){
                try{_ = Windows.ApplicationModel.Package.Current.Id.Name;}
                catch(Exception){
                    var note=new InfoBar{IsOpen=true,Severity=InfoBarSeverity.Warning,
                        Title=L("现代右键菜单未注册，经典菜单仍可使用。","Modern menu unavailable. Classic menu is still available."),
                        Message=L("开发测试包需要开发者模式。","Developer builds require Developer Mode.")};
                    note.ActionButton=Button(L("重试注册","Retry registration"),async ()=>{
                        try{await Identity.Register();note.Severity=InfoBarSeverity.Success;note.Title=L("已注册，请重启应用","Registered. Restart the app.");note.Message="";note.ActionButton=null;}
                        catch(Exception ex){note.Message=ex.Message;}
                    });
                    body.Children.Add(note);
                }
            }
        }
        void Changed()=>Try(()=>{
            if(!double.IsFinite(count.Value)||!double.IsFinite(delay.Value)||hw.SelectedItem==null)return;
            bool resize=cfg.MaximumNumberOfSimultaneousConversions!=(int)count.Value;
            cfg.MaximumNumberOfSimultaneousConversions=checked((int)count.Value);
            cfg.ExitApplicationWhenConversionsFinished=auto.IsOn;
            cfg.DurationBetweenEndOfConversionsAndApplicationExit=(float)delay.Value;
            cfg.CopyFilesInClipboardAfterConversion=copy.IsOn;
            cfg.CloseMode=bg.IsOn?"Background":"Ask";cfg.DisplayPresetIcons=icons.IsOn;
            cfg.HardwareAccelerationMode=Enum.Parse<Helpers.HardwareAccelerationMode>((string)hw.SelectedItem);
            if(resize)center.Resize(cfg.MaximumNumberOfSimultaneousConversions);
            Apply(cfg);
        });
        // Do not read unrelated editors or rebuild controls during a Thumb transition.
        compact.Toggled+=(_,_)=>{
            if(compact.IsOn==cfg.CompactMenu)return;
            bool previous=cfg.CompactMenu;
            cfg.CompactMenu=compact.IsOn;
            try{ApplyCompact(cfg);}
            catch(Exception ex){
                cfg.CompactMenu=previous;
                compact.IsOn=previous;
                ShowActionError(ex);
            }
        };
        foreach(var toggle in new[]{auto,copy,bg,icons})toggle.Toggled+=(_,_)=>Changed();
        count.ValueChanged+=(_,_)=>{
            if(double.IsFinite(count.Value)&&count.Value!=Math.Truncate(count.Value))count.Value=Math.Truncate(count.Value);
            Changed();
        };
        count.LostFocus+=(_,_)=>{if(!double.IsFinite(count.Value))count.Value=cfg.MaximumNumberOfSimultaneousConversions;};
        delay.LostFocus+=(_,_)=>{if(!double.IsFinite(delay.Value))delay.Value=cfg.DurationBetweenEndOfConversionsAndApplicationExit;};
        delay.ValueChanged+=(_,_)=>Changed();
        hw.SelectionChanged+=(_,_)=>Changed();
        page.Children.Add(body);
    }

    void Presets()
    {
        var list=new ListView{ItemsSource=cfg.ConversionPresets,DisplayMemberPath="FullName",MaxHeight=470,MinWidth=190,VerticalAlignment=VerticalAlignment.Top};
        var grid=new Grid{ColumnSpacing=16,RowSpacing=12};
        grid.ColumnDefinitions.Add(new());grid.ColumnDefinitions.Add(new());
        grid.RowDefinitions.Add(new(){Height=GridLength.Auto});grid.RowDefinitions.Add(new(){Height=GridLength.Auto});
        var card=Card(null);grid.Children.Add(list);grid.Children.Add(card);
        grid.SizeChanged+=(_,e)=>{
            bool wide=e.NewSize.Width>700;
            grid.ColumnDefinitions[0].Width=wide?new GridLength(226):new GridLength(1,GridUnitType.Star);
            grid.ColumnDefinitions[1].Width=wide?new GridLength(1,GridUnitType.Star):new GridLength(0);
            list.MaxHeight=wide?550:160;
            Grid.SetColumn(card,wide?1:0);Grid.SetRow(card,wide?0:1);
        };
        void Edit(ConversionPreset p,bool create)
        {
            var detail=Column(12);card.Child=detail;
            var name=Field(L("预设名称（用 / 分组）","Preset name (use / for groups)"),p.FullName);
            var types=Field(L("输入扩展名","Input extensions"),string.Join(", ",p.InputTypes));
            var template=Field(L("文件名模板","File name template"),p.OutputFileNameTemplate);
            var action=Choose(L("转换成功后处理原文件","After successful conversion"),Enum.GetNames<InputPostConversionAction>(),p.InputPostConversionAction.ToString());
            var format=Choose(L("输出格式","Output format"),Enum.GetNames<OutputType>().Skip(1),p.OutputType.ToString());
            var options=new Border();
            var fields=Column(12);options.Child=fields;
            var readOptions=Editors(p,fields);
            format.SelectionChanged+=(_,_)=>{
                if(format.SelectedItem is string selected && Enum.TryParse<OutputType>(selected,out var output))
                    Try(()=>{var next=Column(12);readOptions=Editors(new ConversionPreset("new",output,"png"),next);options.Child=next;});
            };
            foreach(var el in new UIElement[]{name,format,types,template,action,options})detail.Children.Add(el);
            var bar=new StackPanel{Orientation=Orientation.Horizontal,Spacing=6};
            var order=new StackPanel{Orientation=Orientation.Horizontal,Spacing=6};
            detail.Children.Insert(0,Row(bar,order));
            bar.Children.Add(Button(L("保存预设","Save preset"),()=>Try(()=>{
                string full=name.Text.Trim();
                if(string.IsNullOrWhiteSpace(full)||full.IndexOfAny(['\t','\n','\r','"'])>=0||cfg.ConversionPresets.Any(x=>x!=p&&x.FullName==full))throw new Exception(L("预设名无效或重复","Invalid or duplicate preset name"));
                var item=new ConversionPreset(full,Enum.Parse<OutputType>((string)format.SelectedItem),types.Text.ToLowerInvariant().Split([',',' '],StringSplitOptions.RemoveEmptyEntries))
                    {FullName=full,OutputFileNameTemplate=template.Text,InputPostConversionAction=Enum.Parse<InputPostConversionAction>((string)action.SelectedItem)};
                foreach(var pair in readOptions().Settings)item.SetSettingsValue(pair.Key,pair.Value);
                item.OnDeserializationComplete();
                if(item.InputTypes.Count==0)throw new Exception(L("需要兼容的输入类型","Add a compatible input type"));
                if(create)cfg.ConversionPresets.Add(item);else cfg.ConversionPresets[cfg.ConversionPresets.IndexOf(p)]=item;
                Apply(cfg);list.SelectedItem=item;
            }),true));
            if(create)return;
            void Move(int delta){
                var pos=cfg.ConversionPresets.IndexOf(p);
                if(pos+delta<0||pos+delta>=cfg.ConversionPresets.Count)return;
                cfg.ConversionPresets.Move(pos,pos+delta);Apply(cfg);list.SelectedItem=p;
            }
            bar.Children.Add(Button(L("复制","Copy"),()=>Edit(new ConversionPreset(p.ShortName+L(" 副本"," copy"),p),true)));
            order.Children.Add(Button(L("上移","Up"),()=>Try(()=>Move(-1))));
            order.Children.Add(Button(L("下移","Down"),()=>Try(()=>Move(1))));
            bar.Children.Add(Button(L("删除预设","Delete preset"),async ()=>{
                var dlg=new ContentDialog{XamlRoot=page.XamlRoot,Title=L("删除 ","Delete ")+p.FullName+"？",PrimaryButtonText=L("删除","Delete"),CloseButtonText=L("返回","Back")};
                if(await dlg.ShowAsync()==ContentDialogResult.Primary)Try(()=>{cfg.ConversionPresets.Remove(p);Apply(cfg);Render(2);});
            }));
        }
        list.SelectionChanged+=(_,_)=>{if(list.SelectedItem is ConversionPreset p)Try(()=>Edit(p,false));};
        page.Children.Add(Row(Button(L("新建预设","New preset"),()=>Edit(new ConversionPreset(L("新预设","New preset"),OutputType.Png,"jpg"){OutputFileNameTemplate="(p)(f)"},true),true),
            Button(L("导入 XML","Import XML"),async ()=>{var paths=await Pick(true);Try(()=>{foreach(var f in paths)cfg.Merge(service.Read(f));Apply(cfg);Render(2);});}),
            Button(L("导出设置","Export settings"),async ()=>{
                var p=new FileSavePicker{SuggestedFileName="FileConverter"};InitializeWithWindow.Initialize(p,WindowNative.GetWindowHandle(main));
                p.FileTypeChoices.Add("XML",new List<string>{".xml"});
                var file=await p.PickSaveFileAsync();if(file!=null)Try(()=>Save(cfg,file.Path));
            })));
        page.Children.Add(grid);if(list.Items.Count>0)list.SelectedIndex=0;
    }
    async void About()
    {
        if(page.XamlRoot==null||aboutOpen)return;
        aboutOpen=true;
        var body=Column(14);
        body.HorizontalAlignment=HorizontalAlignment.Center;
        body.Children.Add(new Image{Width=82,Height=82,Source=new Microsoft.UI.Xaml.Media.Imaging.SvgImageSource(new Uri(Path.Combine(AppContext.BaseDirectory,"Logo.svg")))});
        var name=Text("File Converter",24);
        name.HorizontalAlignment=HorizontalAlignment.Center;
        var version=Text(typeof(App).Assembly.GetName().Version.ToString(3)+"   ·   Windows x64");
        version.HorizontalAlignment=HorizontalAlignment.Center;
        const string url="https://github.com/weskongxing/FileConverter";
        body.Children.Add(name);body.Children.Add(version);
        body.Children.Add(new HyperlinkButton{Content=url,NavigateUri=new Uri(url),HorizontalAlignment=HorizontalAlignment.Center});
        try{await new ContentDialog{XamlRoot=page.XamlRoot,RequestedTheme=page.ActualTheme,Title=L("关于","About"),Content=body,CloseButtonText=L("关闭","Close")}.ShowAsync();}
        catch(Exception ex){ShowActionError(ex);}
        finally{aboutOpen=false;}
    }
}
