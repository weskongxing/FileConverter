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
    public static string ChannelSuffix(string testHome)
    {
        if(testHome==null)return "";
        var key=Path.TrimEndingDirectorySeparator(Path.GetFullPath(testHome)).ToUpperInvariant();
        return ".test."+Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(key)));
    }
    public static string UserFile => Path.Combine(Home,"Settings.user.xml");
    public static readonly string Defaults = Path.Combine(AppContext.BaseDirectory,"Settings.default.xml");
    public Settings Read(string path)
    {
        var xml = XElement.Load(path);
        if(xml.Name=="Presets") xml.Name="Settings";
        int version=(int?)xml.Attribute("SerializationVersion") ?? 1;
        if(version<1 || version>Settings.Version)throw new UnsupportedSettingsVersion(version);
        xml.SetAttributeValue("SerializationVersion",version);
        using var reader=xml.CreateReader();
        var settings=(Settings)new XmlSerializer(typeof(Settings)).Deserialize(reader);
        MigrateSettingsToCurrentVersion(settings);
        settings.SerializationVersion=Settings.Version;
        settings.OnDeserializationComplete();
        return settings;
    }

    public sealed class UnsupportedSettingsVersion(int version) : IOException($"Unsupported settings version {version}. Settings are read-only.");

    public static Settings Snapshot(Settings settings)
    {
        using var buffer=new MemoryStream();
        var serializer=new XmlSerializer(typeof(Settings));
        serializer.Serialize(buffer,settings);
        buffer.Position=0;
        var copy=(Settings)serializer.Deserialize(buffer);
        copy.OnDeserializationComplete();
        return copy;
    }

    public static bool ValidName(string name)=>!string.IsNullOrWhiteSpace(name) &&
        name.IndexOfAny(['\t','\r','\n','"','\\'])<0;

    public static bool Chinese(string preference,string system)=>preference=="zh-Hans" ||
        (preference!="en" && system.ToLowerInvariant() is "zh-cn" or "zh-hans" or "zh-sg" or "zh-hans-cn" or "zh-hans-sg");

    public static readonly string SystemLanguage=System.Globalization.CultureInfo.CurrentUICulture.Name;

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

    // XML is authoritative. Stage every file first and commit XML last.
    static void Commit(Action<string> writeXml,Action<string> writeIndex,bool? hideIcons)
    {
        Directory.CreateDirectory(Home);
        var suffix="."+Guid.NewGuid().ToString("N")+".tmp";
        var index=Path.Combine(Home,"menu.tsv");
        var marker=Path.Combine(Home,"hide-icons");
        var backup=index+suffix+".bak";
        var oldMarker=File.Exists(marker);
        bool hadIndex=File.Exists(index);
        try{
            writeXml(UserFile+suffix);
            writeIndex(index+suffix);
            if(hadIndex)File.Replace(index+suffix,index,backup);
            else File.Move(index+suffix,index);
            try{
                if(hideIcons!=null && oldMarker!=hideIcons)SetMarker(hideIcons.Value);
                File.Move(UserFile+suffix,UserFile,true);
            }catch{
                try{
                    if(hadIndex)File.Move(backup,index,true);
                    else File.Delete(index);
                }finally{
                    if(hideIcons!=null && oldMarker!=File.Exists(marker))SetMarker(oldMarker);
                }
                throw;
            }
            Cleanup(backup);
        }finally{Cleanup(index+suffix);Cleanup(UserFile+suffix);}

        void SetMarker(bool hidden){
            if(hidden)File.WriteAllText(marker,"");
            else File.Delete(marker);
        }
        static void Cleanup(string path){
            try{File.Delete(path);}
            catch(IOException){}
            catch(UnauthorizedAccessException){}
        }
    }

    public static void Apply(Settings settings)
    {
        if(settings.ConversionPresets.Any(p=>!ValidName(p.FullName)))throw new InvalidDataException("Invalid preset name");
        var rows=settings.ConversionPresets.Select(p=>p.FullName+"\t"+string.Join(",",p.InputTypes));
        rows=rows.Prepend(CompactHeader(settings).TrimEnd());
        Commit(path=>Save(settings,path),path=>File.WriteAllLines(path,rows,Encoding.Unicode),!settings.DisplayPresetIcons);
        Helpers.Acceleration=settings.HardwareAccelerationMode;
    }

    public static void ApplyCompact(Settings settings)
    {
        // Avoid enumerating live preset models during a ToggleSwitch event.
        var index=Path.Combine(Home,"menu.tsv");
        if(!File.Exists(UserFile) || !File.Exists(index)){Apply(settings);return;}
        var xml=XElement.Load(UserFile,LoadOptions.PreserveWhitespace);
        xml.SetElementValue(nameof(Settings.CompactMenu),settings.CompactMenu);
        var old=File.ReadAllText(index,Encoding.Unicode);
        var rows=old.StartsWith("\tcompact-",StringComparison.Ordinal)||old.StartsWith("\tlang-",StringComparison.Ordinal)?old[(old.IndexOf('\n')+1)..]:old;
        Commit(path=>xml.Save(path,SaveOptions.DisableFormatting),
            path=>File.WriteAllText(path,CompactHeader(settings)+rows,Encoding.Unicode),null);
    }

    static string CompactHeader(Settings settings){
        return (settings.CompactMenu?"\tcompact-":"\tlang-")+
            (Chinese(settings.InterfaceLanguage,SystemLanguage)?"zh":"en")+Environment.NewLine;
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
