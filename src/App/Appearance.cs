using WinRT;
using System;
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Composition.SystemBackdrops;
using Windows.UI;
using Windows.UI.ViewManagement;
using FileConverter.Services;

namespace Fluent;
public sealed partial class App
{
    static bool English;
    internal static string L(string zh,string en)=>English?en:zh;
    static string LocalStatus(string value)=>!English?value:value switch{
        "等待中"=>"Queued","准备中"=>"Preparing","转换中"=>"Converting","完成"=>"Done","已取消"=>"Canceled",
        _=>value.Replace("失败 · ","Failed · ")};
    void SetLanguage(){
        English=cfg.InterfaceLanguage=="en" || (cfg.InterfaceLanguage!="zh-Hans" && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName!="zh");
    }

    static Color AccentColor(string hex){
        if(hex?.Length==7 && hex[0]=='#' && int.TryParse(hex.AsSpan(1),NumberStyles.HexNumber,CultureInfo.InvariantCulture,out var c))
            return Color.FromArgb(255,(byte)(c>>16),(byte)(c>>8),(byte)c);
        return new UISettings().GetColorValue(UIColorType.Accent);
    }
    void PaintWindow(Window w){
        if(w?.Content is not Grid root)return;
        root.Language=English?"en-US":"zh-CN";
        root.RequestedTheme=cfg.Theme switch{"Light"=>ElementTheme.Light,"Dark"=>ElementTheme.Dark,_=>ElementTheme.Default};
        var surface=root.Tag as Surface;
        if(surface==null){
            surface=new Surface(w,root);
            root.Tag=surface;
        }
        surface.Change(cfg.Material);
        Recolor(root,surface.Solid);
    }
    void Recolor(Grid root,bool solid){
        bool dark=root.ActualTheme==ElementTheme.Dark;
        root.Background=new SolidColorBrush(!solid?Microsoft.UI.Colors.Transparent:dark?Color.FromArgb(255,32,32,32):Color.FromArgb(255,246,246,246));
        string[] keys=["AccentFillColorDefaultBrush","AccentFillColorSecondaryBrush","AccentFillColorTertiaryBrush","AccentTextFillColorPrimaryBrush","AccentControlElevationBorderBrush","AccentFillColorSelectedTextBackgroundBrush","SystemControlHighlightAccentBrush"];
        foreach(var key in keys){
            if(string.IsNullOrEmpty(cfg.Accent)){if(root.Resources.ContainsKey(key))root.Resources.Remove(key);continue;}
            var c=AccentColor(cfg.Accent);
            if(key.Contains("Secondary"))c.A=225;
            if(key.Contains("Tertiary"))c.A=200;
            root.Resources[key]=new SolidColorBrush(c);
        }
    }
    sealed class Surface
    {
        readonly Microsoft.UI.Composition.ICompositionSupportsSystemBackdrop target;
        readonly SystemBackdropConfiguration configuration=new(){IsInputActive=true};
        MicaController mica;
        DesktopAcrylicController acrylic;
        string material;
        public bool Solid=>mica==null && acrylic==null;
        public Surface(Window window,Grid root){
            target=window.As<Microsoft.UI.Composition.ICompositionSupportsSystemBackdrop>();
            void Sync()=>configuration.Theme=root.ActualTheme==ElementTheme.Dark?SystemBackdropTheme.Dark:SystemBackdropTheme.Light;
            Sync();
            root.ActualThemeChanged+=(_,_)=>Sync();
            window.Activated+=(_,e)=>configuration.IsInputActive=e.WindowActivationState!=WindowActivationState.Deactivated;
            window.Closed+=(_,_)=>Clear();
        }
        void Clear(){
            mica?.Dispose();mica=null;
            acrylic?.Dispose();acrylic=null;
        }
        public void Change(string next){
            if(material==next)return;
            Clear();
            material=next;
            try{
                if(next is "Mica" or "MicaAlt" && MicaController.IsSupported()){
                    mica=new MicaController{Kind=next=="Mica"?MicaKind.Base:MicaKind.BaseAlt};
                    mica.SetSystemBackdropConfiguration(configuration);
                    if(!mica.AddSystemBackdropTarget(target))Clear();
                }else if(next is "Acrylic" or "Thin" && DesktopAcrylicController.IsSupported()){
                    acrylic=new DesktopAcrylicController{Kind=next=="Thin"?DesktopAcrylicKind.Thin:DesktopAcrylicKind.Base};
                    acrylic.SetSystemBackdropConfiguration(configuration);
                    if(!acrylic.AddSystemBackdropTarget(target))Clear();
                }
            }catch(System.Runtime.InteropServices.COMException){Clear();}
        }
    }

    bool refreshSettings;
    void RefreshAppearance(){
        SettingsService.Apply(cfg);
        var previous=English;
        SetLanguage();
        PaintWindow(main);PaintWindow(monitor);
        if(previous==English){
            if(nav.SelectedItem is NavigationViewItem{Tag:3} && refreshSettings)Render(3);
            refreshSettings=false;
            return;
        }
        string[] names=[L("文件转换","Convert files"),L("任务中心","Tasks"),L("转换预设","Presets"),L("设置","Settings"),L("关于与帮助","About and help")];
        foreach(var entry in new[]{nav.MenuItems,nav.FooterMenuItems})
            foreach(NavigationViewItem item in entry)item.Content=names[(int)item.Tag];
        if(nav.SelectedItem is NavigationViewItem{Tag:3})Render(3);
    }
    static void LocalizeChannels(DependencyObject node){
        if(node is TextBlock t){
            var label=t.Text switch{
                "红色" or "Red"=>L("红色","Red"),"绿色" or "Green"=>L("绿色","Green"),"蓝色" or "Blue"=>L("蓝色","Blue"),
                "色相" or "Hue"=>L("色相","Hue"),"饱和度" or "Saturation"=>L("饱和度","Saturation"),_=>null};
            if(label!=null && label!=t.Text)t.Text=label;
        }
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)LocalizeChannels(VisualTreeHelper.GetChild(node,i));
    }
    void AppearanceOptions(StackPanel body,Action<string,string,string,FrameworkElement> option){
        body.Children.Add(Text(L("外观和布局","Appearance and layout"),18));
        var system=L("跟随系统","System");
        ComboBox Select(string current,string[] keys,string[] labels,Action<string> set){
            var box=new ComboBox{ItemsSource=labels,SelectedIndex=Math.Max(0,Array.IndexOf(keys,current))};
            box.SelectionChanged+=(_,_)=>{
                if(box.SelectedIndex<0||keys[box.SelectedIndex]==current)return;
                current=keys[box.SelectedIndex];
                set(current);

                if(box.IsDropDownOpen)box.IsDropDownOpen=false;
                box.DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low,()=>Try(RefreshAppearance));
            };
            return box;
        }
        option("\uE774",L("界面语言","Language"),L("切换界面显示语言","Choose the display language"),
            Select(cfg.InterfaceLanguage,["System","zh-Hans","en"],[system,"简体中文","English"],v=>cfg.InterfaceLanguage=v));
        option("\uE790",L("主题","Theme"),L("应用的显示模式","Choose the app theme"),
            Select(cfg.Theme,["Default","Light","Dark"],[system,L("浅色","Light"),L("深色","Dark")],v=>{cfg.Theme=v;refreshSettings=true;}));
        option("\uEA3B",L("窗口材质","Window material"),L("系统不支持时使用纯色","Uses a solid color when unavailable"),
            Select(cfg.Material,["Mica","MicaAlt","Acrylic","Thin","Solid"],["Mica","Mica Alt",L("亚克力","Acrylic"),L("细亚克力","Thin acrylic"),L("纯色","Solid")],v=>cfg.Material=v));
        var accent=L("强调色","Accent color");
        var swatch=Button(accent,async ()=>{
            var follow=Toggle(null,string.IsNullOrEmpty(cfg.Accent));
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(follow,system);
            var picker=new ColorPicker{Color=AccentColor(cfg.Accent),IsEnabled=!follow.IsOn,IsAlphaEnabled=false,IsHexInputVisible=true,IsColorChannelTextInputVisible=true};
            follow.Toggled+=(_,_)=>picker.IsEnabled=!follow.IsOn;
            picker.Loaded+=(_,_)=>LocalizeChannels(picker);
            var panel=new Grid{RowSpacing=10};
            panel.RowDefinitions.Add(new());panel.RowDefinitions.Add(new(){Height=GridLength.Auto});
            panel.Children.Add(Scroll(new Viewbox{Child=picker,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,MaxHeight=375}));
            var bottom=Row(Text(system),follow);Grid.SetRow(bottom,1);panel.Children.Add(bottom);
            var dialog=new ContentDialog{Title=accent,XamlRoot=page.XamlRoot,RequestedTheme=page.ActualTheme,Content=panel,PrimaryButtonText=L("应用","Apply"),CloseButtonText=L("取消","Cancel")};
            if(await dialog.ShowAsync()!=ContentDialogResult.Primary)return;
            var c=picker.Color;
            cfg.Accent=follow.IsOn?"":$"#{c.R:X2}{c.G:X2}{c.B:X2}";
            refreshSettings=true;
            Try(RefreshAppearance);
        });
        swatch.Content=new Border{Width=76,Height=18,CornerRadius=new CornerRadius(4),Background=new SolidColorBrush(AccentColor(cfg.Accent))};
        option("\uE771",accent,string.IsNullOrEmpty(cfg.Accent)?system:cfg.Accent,swatch);
    }
}
