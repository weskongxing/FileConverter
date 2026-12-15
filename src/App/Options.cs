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
    static FontIcon Glyph(string glyph,int size=22)=>new(){Glyph=glyph,FontSize=size,
        Foreground=(Brush)Current.Resources["AccentTextFillColorPrimaryBrush"]};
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
        "EnableAudio"=>"包含音频","EnableVideo"=>"包含视频","AudioBitrate"=>"音频码率 (kbps)",
        "AudioEncodingMode"=>"音频编码模式","AudioChannelCount"=>"声道数（0 为自动）",
        "VideoQuality"=>"视频质量","VideoEncodingSpeed"=>"编码速度","VideoScale"=>"视频缩放比例",
        "VideoFramesPerSecond"=>"帧率","ImageQuality"=>"图片质量","ImageScale"=>"图片缩放比例",
        "ImageMaximumSize"=>"最大尺寸（像素）","ImageClampSizePowerOf2"=>"按 2 的幂限制尺寸",
        "ImageRotation" or "VideoRotation"=>"旋转角度","FFMPEGCustomCommand"=>"FFmpeg 自定义参数",
        "EnableFFMPEGCustomCommand"=>"使用自定义 FFmpeg 参数",_=>key
    };
    static Func<ConversionPreset> Editors(ConversionPreset p,StackPanel container)
    {
        container.Children.Clear();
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
                        throw new ArgumentException("请检查"+title);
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
        var dialog=new ContentDialog{Title=preset.FullName,Content=Scroll(panel),XamlRoot=page.XamlRoot,
            PrimaryButtonText=group?"应用到本组":"应用",CloseButtonText="返回",DefaultButton=ContentDialogButton.Primary};
        dialog.PrimaryButtonClick+=(_,e)=>{
            try{apply(read());}
            catch(Exception ex){e.Cancel=true;panel.Children.Insert(0,Text(ex.Message));}
        };
        await dialog.ShowAsync();
    }

    void Shortcuts()
    {
        page.Children.Add(Text("常用转换",18));
        var grid=new Grid{ColumnSpacing=12,RowSpacing=12};
        grid.ColumnDefinitions.Add(new());grid.ColumnDefinitions.Add(new());
        grid.RowDefinitions.Add(new());grid.RowDefinitions.Add(new());
        int i=0;
        foreach(var (glyph,name,label,detail) in new[]{
            ("\uE8D6","To Mp3","音频转 MP3","提取音轨或压缩音频"),
            ("\uE714","To Mp4","视频转 MP4","转换视频格式"),
            ("\uEB9F","To Webp","图片转 WebP","减小图片文件大小"),
            ("\uEA90","To Pdf","文档转 PDF","转换兼容的文档与图片")})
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
