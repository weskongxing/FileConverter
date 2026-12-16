using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI;
using FileConverter;

namespace Fluent;
public sealed partial class App
{
    static FontIcon Glyph(string glyph,int size=22){
        var icon=new FontIcon{Glyph=glyph,FontSize=size};
        void Sync()=>icon.Foreground=new SolidColorBrush(icon.ActualTheme==ElementTheme.Dark?Colors.White:Colors.Black);
        icon.Loaded+=(_,_)=>Sync();
        icon.ActualThemeChanged+=(_,_)=>Sync();
        return icon;
    }
    static StackPanel Caption(string name,string note)
    {
        var p=Column(3);p.VerticalAlignment=VerticalAlignment.Center;
        p.Children.Add(Text(name,15));
        var sub=Text(note,12);sub.Opacity=.72;p.Children.Add(sub);return p;
    }
    static Grid WithIcon(string glyph,FrameworkElement body)
    {
        var grid=new Grid{ColumnSpacing=16};
        grid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});grid.ColumnDefinitions.Add(new());
        grid.Children.Add(Glyph(glyph));Grid.SetColumn(body,1);grid.Children.Add(body);
        return grid;
    }
    static string Label(string key)=>key switch{
        "EnableAudio"=>L("包含音频","Include audio"),"EnableVideo"=>L("包含视频","Include video"),"AudioBitrate"=>L("音频码率 (kbps)","Audio bitrate (kbps)"),
        "AudioEncodingMode"=>L("音频编码模式","Audio encoding"),"AudioChannelCount"=>L("声道数（0 为自动）","Channels (0 for automatic)"),
        "VideoQuality"=>L("视频质量","Video quality"),"VideoEncodingSpeed"=>L("编码速度","Encoding speed"),"VideoScale"=>L("视频缩放比例","Video scale"),
        "VideoFramesPerSecond"=>L("帧率","Frame rate"),"ImageQuality"=>L("图片质量","Image quality"),"ImageScale"=>L("图片缩放比例","Image scale"),
        "ImageMaximumSize"=>L("最大尺寸（像素）","Maximum size (pixels)"),"ImageClampSizePowerOf2"=>L("按 2 的幂限制尺寸","Clamp to a power of two"),
        "ImageRotation" or "VideoRotation"=>L("旋转角度","Rotation"),"FFMPEGCustomCommand"=>L("FFmpeg 自定义参数","Custom FFmpeg arguments"),
        "EnableFFMPEGCustomCommand"=>L("使用自定义 FFmpeg 参数","Use custom FFmpeg arguments"),_=>key
    };
    static Func<ConversionPreset> Editors(ConversionPreset p,StackPanel container)
    {
        var getters=new Dictionary<string,Func<string>>();
        foreach(var (key,value) in p.Settings)
        {
            string title=Label(key);
            if(bool.TryParse(value,out bool enabled))
            {
                var edit=Toggle(null,enabled);
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(edit,title);
                container.Children.Add(Row(Text(title),edit));
                getters[key]=()=>edit.IsOn.ToString();
            }
            else if(key=="VideoEncodingSpeed"||key.EndsWith("Rotation")||key=="AudioEncodingMode")
            {
                string[] choices=key switch{
                    "VideoEncodingSpeed"=>Enum.GetNames<FileConverter.ConversionJobs.VideoEncodingSpeed>(),
                    "AudioEncodingMode"=>Enum.GetNames<EncodingMode>(),_=>["0","90","180","270"]};
                var edit=Choose(title,choices.Append(value).Distinct(),value);
                container.Children.Add(edit);
                getters[key]=()=>(string)edit.SelectedItem;
            }
            else
            {
                var edit=Field(title,value);container.Children.Add(edit);
                getters[key]=()=>{
                    string next=edit.Text.Trim();
                    if(key!="FFMPEGCustomCommand" && next!=value &&
                       (!double.TryParse(next,NumberStyles.Float,CultureInfo.InvariantCulture,out var number)||!double.IsFinite(number)||number<0))
                        throw new ArgumentException(L("请检查","Check ")+title);
                    return next;
                };
            }
        }
        return ()=>{
            var result=new ConversionPreset(p.ShortName,p){InputPostConversionAction=p.InputPostConversionAction};
            foreach(var kv in getters)result.SetSettingsValue(kv.Key,kv.Value());
            return result;
        };
    }

    readonly Dictionary<string,ConversionPreset> sessionOptions=new();
    readonly Dictionary<string,string> preferred=new();
    async void Configure(ConversionPreset preset,bool group,Action<ConversionPreset> apply)
    {
        var panel=Column(12);
        var read=Editors(preset,panel);
        var folder=Field(null,preset.OutputDirectory);
        folder.PlaceholderText=L("留空保存到原文件目录","Leave blank for source folder");
        var browse=Button(L("浏览","Browse"),async ()=>{
            var picker=new Windows.Storage.Pickers.FolderPicker();
            WinRT.Interop.InitializeWithWindow.Initialize(picker,WinRT.Interop.WindowNative.GetWindowHandle(main));
            picker.FileTypeFilter.Add("*");
            var selected=await picker.PickSingleFolderAsync();
            if(selected!=null)folder.Text=selected.Path;
        });
        panel.Children.Insert(0,Row(folder,browse));
        panel.Children.Insert(0,Text(L("输出目录","Output folder")));
        var dialog=new ContentDialog{Title=preset.FullName,Content=Scroll(panel),XamlRoot=page.XamlRoot,
            PrimaryButtonText=group?L("应用到本组","Apply to group"):L("应用","Apply"),CloseButtonText=L("返回","Back"),DefaultButton=ContentDialogButton.Primary};
        dialog.PrimaryButtonClick+=(_,e)=>{
            try{
                var path=folder.Text.Trim().Trim('"');
                if(path.Length>0 && (!System.IO.Path.IsPathFullyQualified(path)||System.IO.File.Exists(path)))
                    throw new ArgumentException(L("请输入完整的目录路径","Enter an absolute folder path"));
                var edited=read();
                edited.OutputDirectory=path.Length==0?"":System.IO.Path.GetFullPath(path);
                apply(edited);
            }
            catch(Exception ex){e.Cancel=true;panel.Children.Insert(0,Text(ex.Message));}
        };
        try{await dialog.ShowAsync();}catch(Exception ex){ShowActionError(ex);}
    }

    void Shortcuts()
    {
        page.Children.Add(Text(L("常用转换","Quick conversions"),18));
        var grid=new Grid{ColumnSpacing=12,RowSpacing=12};
        grid.ColumnDefinitions.Add(new());grid.ColumnDefinitions.Add(new());
        grid.RowDefinitions.Add(new());grid.RowDefinitions.Add(new());
        int i=0;
        foreach(var (glyph,name,label,detail) in new[]{
            ("\uE8D6","To Mp3",L("音频转 MP3","Audio to MP3"),L("提取音轨或压缩音频","Extract or compress audio")),
            ("\uE714","To Mp4",L("视频转 MP4","Video to MP4"),L("转换视频格式","Convert video files")),
            ("\uEB9F","To Webp",L("图片转 WebP","Images to WebP"),L("减小图片文件大小","Reduce file size")),
            ("\uEA90","To Pdf",L("文档转 PDF","Documents to PDF"),L("转换兼容的文档与图片","Convert supported documents and images"))})
        {
            var choice=cfg.GetPresetFromName(name);
            if(choice==null)continue;
            var content=WithIcon(glyph,Caption(label,detail));
            var action=Button("",async ()=>{
                var files=await Pick();if(files.Length==0)return;
                inputs.AddRange(files);
                foreach(var group in FileConverter.Services.SettingsService.GroupFiles(cfg,inputs))
                    if(group.Choices.Contains(choice))foreach(var file in group.Files)preferred[file]=name;
                Render(0);
            });
            action.Content=Row(content,new FontIcon{Glyph="\uE76C",FontSize=13});
            action.HorizontalAlignment=HorizontalAlignment.Stretch;action.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            action.Padding=new Thickness(16);action.CornerRadius=new CornerRadius(8);
            Grid.SetColumn(action,i%2);Grid.SetRow(action,i/2);grid.Children.Add(action);i++;
        }
        page.Children.Add(grid);
    }
}
