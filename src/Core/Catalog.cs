using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Xml.Linq;
using System.Xml.Serialization;
using System.Text;
namespace FileConverter.Services;

public partial class SettingsService
{
    public static readonly string Home = Environment.GetEnvironmentVariable("FC_TEST_HOME") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"weskongxing","FileConverter");
    public static string UserFile => Path.Combine(Home,"Settings.user.xml");
    public static readonly string Defaults = Path.Combine(AppContext.BaseDirectory,"Settings.default.xml");
    public Settings Read(string path)
    {
        var xml = XElement.Load(path);
        if(xml.Name=="Presets") xml.Name="Settings";
        using var reader=xml.CreateReader();
        var settings=(Settings)new XmlSerializer(typeof(Settings)).Deserialize(reader);
        MigrateSettingsToCurrentVersion(settings);
        settings.SerializationVersion=Settings.Version;
        settings.OnDeserializationComplete();
        return settings;
    }

    public static void Save(Settings settings,string destination)
    {
        var tmp=destination+"."+Guid.NewGuid().ToString("N");
        try
        {
            using(var f=File.Create(tmp)) new XmlSerializer(typeof(Settings)).Serialize(f,settings);
            File.Move(tmp,destination,true);
        }
        finally { File.Delete(tmp); }
    }

    public static void Apply(Settings settings)
    {
        Directory.CreateDirectory(Home);
        Save(settings,UserFile);
        var marker=Path.Combine(Home,"hide-icons");
        if(settings.DisplayPresetIcons) File.Delete(marker);
        else File.WriteAllText(marker,"");
        Helpers.Acceleration=settings.HardwareAccelerationMode;
        PublishMenu(settings);
    }

    public static void ApplyCompact(Settings settings)
    {
        // Only the compact flag changes. Do not enumerate or serialize live preset models
        // from a ToggleSwitch event while the window is losing focus.
        if(!File.Exists(UserFile) || !File.Exists(Path.Combine(Home,"menu.tsv"))){Apply(settings);return;}
        var xml=XElement.Load(UserFile,LoadOptions.PreserveWhitespace);
        xml.SetElementValue(nameof(Settings.CompactMenu),settings.CompactMenu);
        var index=Path.Combine(Home,"menu.tsv");
        var old=File.ReadAllText(index,Encoding.Unicode);
        var rows=old.StartsWith("\tcompact-",StringComparison.Ordinal)?old[(old.IndexOf('\n')+1)..]:old;
        var suffix="."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            xml.Save(UserFile+suffix,SaveOptions.DisableFormatting);
            File.WriteAllText(index+suffix,CompactHeader(settings)+rows,Encoding.Unicode);
            File.Move(index+suffix,index,true);
            try{File.Move(UserFile+suffix,UserFile,true);}
            catch{
                File.WriteAllText(index+suffix,old,Encoding.Unicode);
                File.Move(index+suffix,index,true);
                throw;
            }
        }finally{File.Delete(index+suffix);File.Delete(UserFile+suffix);}
    }

    static string CompactHeader(Settings settings){
        if(!settings.CompactMenu)return "";
        bool english=settings.InterfaceLanguage=="en" || (settings.InterfaceLanguage!="zh-Hans" &&
            System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName!="zh");
        return (english?"\tcompact-en":"\tcompact-zh")+Environment.NewLine;
    }

    static void PublishMenu(Settings settings)
    {
        string index=Path.Combine(Home,"menu.tsv");
        var rows=settings.ConversionPresets.Select(p=>p.FullName+"\t"+string.Join(",",p.InputTypes));
        if(settings.CompactMenu)rows=rows.Prepend(CompactHeader(settings).TrimEnd());
        var temporary=index+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllLines(temporary,rows,Encoding.Unicode);
            File.Move(temporary,index,true);
        }finally{File.Delete(temporary);}
    }

    public static string Extension(string file)=>Path.GetExtension(file).TrimStart('.').ToLowerInvariant();
    public record Group(string Category,List<string> Files,List<ConversionPreset> Choices);
    public static List<Group> GroupFiles(Settings settings,IEnumerable<string> files)
    {
        var groups = new List<Group>();
        foreach(var file in files.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var ext=Extension(file);
            var category=Helpers.GetExtensionCategory(ext);
            var options=settings.ConversionPresets.Where(p=>p.InputTypes.Contains(ext)).ToList();
            var group=groups.FirstOrDefault(g=>g.Category==category && g.Choices.Intersect(options).Any());
            if(group==null) groups.Add(new Group(category,new(){file},options));
            else { group.Files.Add(file); group.Choices.RemoveAll(p=>!options.Contains(p)); }
        }
        return groups;
    }
}
