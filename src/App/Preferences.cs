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
    static TextBox Field(string title,string value)=>new(){Header=title,Text=value??""};
    static ToggleSwitch Toggle(string title,bool value)=>new(){Header=title,MinWidth=0,HorizontalAlignment=HorizontalAlignment.Right,IsOn=value};
    void Try(Action action)
    {
        try{action();}
        catch(Exception ex){page.Children.Insert(1,new InfoBar{Severity=InfoBarSeverity.Error,Title=ex.Message,IsOpen=true});}
    }
    void Preferences()
    {
        var body=Column(16);
        var count=new NumberBox{Header="同时转换的文件数（0 为自动）",Minimum=0,Maximum=128,Value=cfg.MaximumNumberOfSimultaneousConversions,SpinButtonPlacementMode=NumberBoxSpinButtonPlacementMode.Inline};
        var delay=new NumberBox{Header="完成后等待秒数",Minimum=0,Maximum=10,Value=cfg.DurationBetweenEndOfConversionsAndApplicationExit,SpinButtonPlacementMode=NumberBoxSpinButtonPlacementMode.Inline};
        var auto=Toggle("全部成功后自动关闭进度窗口",cfg.ExitApplicationWhenConversionsFinished);
        var copy=Toggle("完成后复制输出文件到剪贴板",cfg.CopyFilesInClipboardAfterConversion);
        var bg=Toggle("关闭进度窗口时直接转入后台",cfg.CloseMode=="Background");
        var icons=Toggle("右键菜单显示预设图标",cfg.DisplayPresetIcons);
        var hw=Choose("硬件加速",Enum.GetNames<Helpers.HardwareAccelerationMode>(),cfg.HardwareAccelerationMode.ToString());
        void Option(string glyph,string title,string hint,FrameworkElement control){
            if(control is ToggleSwitch t)t.Header=null;
            if(control is NumberBox n){n.Header=null;n.Width=132;}
            if(control is ComboBox c){c.Header=null;c.Width=132;}
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(control,title);
            body.Children.Add(Card(Row(WithIcon(glyph,Caption(title,hint)),control)));
        }
        body.Spacing=6;
        body.Children.Add(Text("转换",18));
        Option("\uE950","并发任务上限","设为 0 时自动分配，调整后正在运行的任务会继续完成",count);
        Option("\uE7F4","硬件加速","H.264 编码使用的图形处理器",hw);
        Option("\uE8C8","复制转换结果","完成后将文件复制到剪贴板",copy);
        body.Children.Add(Text("窗口与系统",18));
        Option("\uE81C","成功后自动关闭","仅在全部转换成功时关闭进度窗口",auto);
        Option("\uE823","延迟关闭","转换完成后等待的秒数",delay);
        Option("\uE73F","后台运行","关闭进度窗口时直接转入后台",bg);
        Option("\uE700","预设图标","在现代右键菜单中显示图标",icons);
        if(OperatingSystem.IsWindowsVersionAtLeast(10,0,22000))
            body.Children.Add(Card(Row(Caption("资源管理器右键菜单","部分 Windows 版本会将扩展收起到“应用扩展”中。"),Button("系统设置",()=>Try(()=>Process.Start(new ProcessStartInfo("ms-settings:personalization-contextmenu"){UseShellExecute=true}))))));
        void Changed()=>Try(()=>{
            if(!double.IsFinite(count.Value)||!double.IsFinite(delay.Value)||hw.SelectedItem==null)return;
            cfg.MaximumNumberOfSimultaneousConversions=checked((int)count.Value);
            cfg.ExitApplicationWhenConversionsFinished=auto.IsOn;
            cfg.DurationBetweenEndOfConversionsAndApplicationExit=(float)delay.Value;
            cfg.CopyFilesInClipboardAfterConversion=copy.IsOn;
            cfg.CloseMode=bg.IsOn?"Background":"Ask";cfg.DisplayPresetIcons=icons.IsOn;
            cfg.HardwareAccelerationMode=Enum.Parse<Helpers.HardwareAccelerationMode>((string)hw.SelectedItem);
            center.Resize(cfg.MaximumNumberOfSimultaneousConversions);
            Apply(cfg);
        });
        foreach(var toggle in new[]{auto,copy,bg,icons})toggle.Toggled+=(_,_)=>Changed();
        count.ValueChanged+=(_,_)=>Changed();
        delay.ValueChanged+=(_,_)=>Changed();
        hw.SelectionChanged+=(_,_)=>Changed();
        page.Children.Add(body);
    }

    void Presets()
    {
        var list=new ListView{ItemsSource=cfg.ConversionPresets,DisplayMemberPath="FullName",MaxHeight=470,MinWidth=190,VerticalAlignment=VerticalAlignment.Top};
        var detail=Column(12);
        var grid=new Grid{ColumnSpacing=16,RowSpacing=12};
        grid.ColumnDefinitions.Add(new());grid.ColumnDefinitions.Add(new());
        grid.RowDefinitions.Add(new(){Height=GridLength.Auto});grid.RowDefinitions.Add(new(){Height=GridLength.Auto});
        var card=Card(detail);grid.Children.Add(list);grid.Children.Add(card);
        grid.SizeChanged+=(_,e)=>{
            bool wide=e.NewSize.Width>700;
            grid.ColumnDefinitions[0].Width=wide?new GridLength(226):new GridLength(1,GridUnitType.Star);
            grid.ColumnDefinitions[1].Width=wide?new GridLength(1,GridUnitType.Star):new GridLength(0);
            list.MaxHeight=wide?550:160;
            Grid.SetColumn(card,wide?1:0);Grid.SetRow(card,wide?0:1);
        };
        void Edit(ConversionPreset p,bool create)
        {
            detail.Children.Clear();
            var name=Field("预设名称（用 / 分组）",p.FullName);
            var types=Field("输入扩展名",string.Join(", ",p.InputTypes));
            var template=Field("文件名模板",p.OutputFileNameTemplate);
            var action=Choose("转换成功后处理原文件",Enum.GetNames<InputPostConversionAction>(),p.InputPostConversionAction.ToString());
            var format=Choose("输出格式",Enum.GetNames<OutputType>().Skip(1),p.OutputType.ToString());
            var options=Column(12);
            var readOptions=Editors(p,options);
            format.SelectionChanged+=(_,_)=>readOptions=Editors(new ConversionPreset("new",Enum.Parse<OutputType>((string)format.SelectedItem),"png"),options);
            foreach(var el in new UIElement[]{name,format,types,template,action,options})detail.Children.Add(el);
            var bar=new StackPanel{Orientation=Orientation.Horizontal,Spacing=6};
            detail.Children.Insert(0,bar);
            bar.Children.Add(Button("保存预设",()=>Try(()=>{
                string full=name.Text.Trim();
                if(string.IsNullOrWhiteSpace(full)||full.IndexOfAny(['\t','\n','\r','"'])>=0||cfg.ConversionPresets.Any(x=>x!=p&&x.FullName==full))throw new Exception("预设名无效或重复");
                var item=new ConversionPreset(full,Enum.Parse<OutputType>((string)format.SelectedItem),types.Text.ToLowerInvariant().Split([',',' '],StringSplitOptions.RemoveEmptyEntries))
                    {FullName=full,OutputFileNameTemplate=template.Text,InputPostConversionAction=Enum.Parse<InputPostConversionAction>((string)action.SelectedItem)};
                foreach(var pair in readOptions().Settings)item.SetSettingsValue(pair.Key,pair.Value);
                item.OnDeserializationComplete();
                if(item.InputTypes.Count==0)throw new Exception("需要兼容的输入类型");
                if(create)cfg.ConversionPresets.Add(item);else cfg.ConversionPresets[cfg.ConversionPresets.IndexOf(p)]=item;
                Apply(cfg);list.SelectedItem=item;
            }),true));
            if(create)return;
            void Move(int delta){
                var pos=cfg.ConversionPresets.IndexOf(p);
                if(pos+delta<0||pos+delta>=cfg.ConversionPresets.Count)return;
                cfg.ConversionPresets.Move(pos,pos+delta);Apply(cfg);list.SelectedItem=p;
            }
            bar.Children.Add(Button("复制",()=>Edit(new ConversionPreset(p.ShortName+" 副本",p),true)));
            bar.Children.Add(Button("上移",()=>Move(-1)));
            bar.Children.Add(Button("下移",()=>Move(1)));
            bar.Children.Add(Button("删除预设",async ()=>{
                var dlg=new ContentDialog{XamlRoot=page.XamlRoot,Title="删除 "+p.FullName+"？",PrimaryButtonText="删除",CloseButtonText="返回"};
                if(await dlg.ShowAsync()==ContentDialogResult.Primary)Try(()=>{cfg.ConversionPresets.Remove(p);Apply(cfg);Render(2);});
            }));
        }
        list.SelectionChanged+=(_,_)=>{if(list.SelectedItem is ConversionPreset p)Edit(p,false);};
        page.Children.Add(Row(Button("新建预设",()=>Edit(new ConversionPreset("新预设",OutputType.Png,"jpg"){OutputFileNameTemplate="(p)(f)"},true),true),
            Button("导入 XML",async ()=>{var paths=await Pick(true);Try(()=>{foreach(var f in paths)cfg.Merge(service.Read(f));Apply(cfg);Render(2);});}),
            Button("导出设置",async ()=>{
                var p=new FileSavePicker{SuggestedFileName="FileConverter"};InitializeWithWindow.Initialize(p,WindowNative.GetWindowHandle(main));
                p.FileTypeChoices.Add("XML",new List<string>{".xml"});
                var file=await p.PickSaveFileAsync();if(file!=null)Try(()=>Save(cfg,file.Path));
            })));
        page.Children.Add(grid);list.SelectedIndex=0;
    }
    async void About()
    {
        if(page.XamlRoot==null||aboutOpen)return;
        aboutOpen=true;
        var body=Column(12);
        body.Children.Add(Text("File Converter",24));
        body.Children.Add(Text("选择或拖入文件后，按分组选择预设。右键转换会直接加入统一进度窗口。"));
        body.Children.Add(Text("基于 Tichau / FileConverter · GPL v3"));
        void Link(string title,string url)=>body.Children.Add(Button(title,()=>Try(()=>Process.Start(new ProcessStartInfo(url){UseShellExecute=true}))));
        Link("使用帮助","https://github.com/Tichau/FileConverter/wiki");
        Link("查看版本更新","https://github.com/weskongxing/FileConverter/releases");
        Link("打开配置目录",Home);
        string messages;lock(log)messages=string.Join(Environment.NewLine,log.TakeLast(100));
        body.Children.Add(new TextBox{Header="转换诊断",Text=messages,IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MaxHeight=180});
        try{await new ContentDialog{XamlRoot=page.XamlRoot,Title="关于与帮助",Content=Scroll(body),CloseButtonText="关闭"}.ShowAsync();}
        finally{aboutOpen=false;}
    }
}
