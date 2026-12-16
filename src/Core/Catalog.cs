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
        PublishMenu(settings);
        try{Save(settings,UserFile);}
        catch{
            settings.CompactMenu=!settings.CompactMenu;
            PublishMenu(settings);
            throw;
        }
    }

    static void PublishMenu(Settings settings)
    {
        string index=Path.Combine(Home,"menu.tsv");
        var rows=settings.ConversionPresets.Select(p=>p.FullName+"\t"+string.Join(",",p.InputTypes));
        if(settings.CompactMenu){
            bool english=settings.InterfaceLanguage=="en" || (settings.InterfaceLanguage!="zh-Hans" &&
                System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName!="zh");
            rows=rows.Prepend(english?"\tcompact-en":"\tcompact-zh");
        }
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
