using FileConverter;
using FileConverter.Services;
using ImageMagick;
using System.Security.Cryptography;
string dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"FC-"+Guid.NewGuid())).FullName;
Environment.SetEnvironmentVariable("FC_TEST_HOME",dir);
Check(SettingsService.Home==dir,"test settings isolated");
Check(SettingsService.ChannelSuffix(null)=="" &&
    SettingsService.ChannelSuffix(dir)==SettingsService.ChannelSuffix(dir.ToUpperInvariant()+@"\.") &&
    SettingsService.ChannelSuffix(dir)!=SettingsService.ChannelSuffix(dir+"2"),"test pipe isolation");
void Check(bool ok,string message){if(!ok) throw new Exception(message); Console.WriteLine("OK "+message);}
var service=new SettingsService();
var settings=service.Read(SettingsService.Defaults);
var cfg=Path.Combine(dir,"settings.xml");
SettingsService.Save(settings,cfg);
var restored=service.Read(cfg);
Check(settings.ConversionPresets.Count>10 && settings.ConversionPresets.Select(x=>x.FullName).SequenceEqual(restored.ConversionPresets.Select(x=>x.FullName)),"XML "+settings.ConversionPresets.Count);
Check(SettingsService.Chinese("System","zh-CN") && !SettingsService.Chinese("System","zh-TW") &&
    !SettingsService.Chinese("System","fr-FR") && !SettingsService.Chinese("en","zh-CN"),"language fallback");
Check(!SettingsService.ValidName(@"x\y") && SettingsService.ValidName("Group/name"),"shell name agreement");
var future=Path.Combine(dir,"future.xml");
File.WriteAllText(future,"<Settings SerializationVersion=\"5\" />");
try{service.Read(future);throw new Exception("Future version accepted");}
catch(SettingsService.UnsupportedSettingsVersion){Check(File.ReadAllText(future).Contains("\"5\""),"future config protected");}
File.WriteAllText(future,"<Settings />");
Check(service.Read(future).SerializationVersion==Settings.Version,"unversioned migration");
var clone=SettingsService.Snapshot(settings);
clone.ConversionPresets.Clear();
Check(settings.ConversionPresets.Count>10,"independent snapshot");
settings.CompactMenu=false;
SettingsService.Apply(settings);
var index=Path.Combine(dir,"menu.tsv");
var marker=Path.Combine(dir,"hide-icons");
var icons=File.Exists(marker);
var originalMenu=File.ReadAllBytes(index);
settings.CompactMenu=true;
settings.DisplayPresetIcons=!settings.DisplayPresetIcons;
using(var locked=File.Open(SettingsService.UserFile,FileMode.Open,FileAccess.Read,FileShare.Read)){
    foreach(Action<Settings> save in new Action<Settings>[]{SettingsService.Apply,SettingsService.ApplyCompact}){
        try{save(settings);throw new Exception("Expected locked XML to fail");}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}
        Check(File.ReadAllBytes(index).SequenceEqual(originalMenu) && File.Exists(marker)==icons &&
            !service.Read(SettingsService.UserFile).CompactMenu,"locked XML rollback "+save.Method.Name);
    }
}
SettingsService.ApplyCompact(settings);
Check(service.Read(SettingsService.UserFile).CompactMenu && File.ReadAllText(index).StartsWith("\tcompact-"),"compact commit");
File.WriteAllText(index,"stale");
SettingsService.Apply(service.Read(SettingsService.UserFile));
Check(File.ReadAllText(index).StartsWith("\tcompact-") && !Directory.EnumerateFiles(dir,"*.tmp*").Any(),"repair stale menu");
var groups=SettingsService.GroupFiles(settings,["a.jpg","b.png","c.flac","d.wav","e.mkv","f.docx"]);
Check(groups.Count==4 && groups.All(g=>g.Choices.Count>0),"six files into four groups");
if(args.FirstOrDefault()=="--office")
{
    FileConverter.Diagnostics.Debug.Message+=text=>Console.WriteLine(text);
    var queue=new TaskCenter(1);
    foreach(var file in Directory.GetFiles(args[1],"input.*").Where(f=>f.EndsWith("x"))){
        var work=new Work(new ConversionPreset("PDF",OutputType.Pdf,SettingsService.Extension(file)),file);
        await queue.Submit(work).WaitAsync(TimeSpan.FromSeconds(40));
        Console.WriteLine("OFFICE "+file+" "+work.Status);
        if(work.Status!="完成") Environment.ExitCode=1;
        var images=new Work(new ConversionPreset("Pages",OutputType.Png,SettingsService.Extension(file)),file);
        await queue.Submit(images).WaitAsync(TimeSpan.FromSeconds(90));
        Check(images.Status=="完成" && images.Job.Outputs.Length==(file.EndsWith(".xlsx")?3:1),"Office pages "+images.Status);
    }
    var parallel=new TaskCenter(2);
    var pair=new[]{"input.xlsx","input.docx"}.Select(name=>{
        var source=Path.Combine(args[1],name);
        var folder=Directory.CreateDirectory(Path.Combine(dir,Path.GetExtension(name)[1..])).FullName;
        var duplicate=Path.Combine(folder,"shared"+Path.GetExtension(name));
        File.Copy(source,duplicate);
        return new Work(new ConversionPreset("Pages",OutputType.Png,SettingsService.Extension(duplicate)),duplicate);
    }).ToArray();
    await Task.WhenAll(pair.Select(parallel.Submit)).WaitAsync(TimeSpan.FromSeconds(120));
    Check(pair.All(w=>w.Status=="完成" && w.Job.Outputs.All(File.Exists)) &&
        pair[0].Job.Outputs.Length==3 && pair[1].Job.Outputs.Length==1,"concurrent same-name Office exports");
    return;
}
var bmp=Path.Combine(dir,"中文 sample.bmp");
if(args.Length>0) File.Copy(args[0],bmp);
else {using var img=new MagickImage(MagickColors.Red,32,24);img.Write(bmp);}
var png=Path.ChangeExtension(bmp,"png");
var preset=new ConversionPreset("To Png",OutputType.Png,"bmp"){OutputFileNameTemplate="(p)(f)"};
var center=new TaskCenter(3);
var job=new Work(preset,bmp);
await center.Submit(job);
Check(job.Status=="完成" && File.Exists(png),"PNG "+job.Status);
using(var img=new MagickImage(png))
{
    Check(img.Width==32 && img.Height==24,"size");
    if(args.Length>1){using var baseline=new MagickImage(args[1]);Check(img.Compare(baseline,ErrorMetric.Absolute)==0,"original pixel comparison");}
}
var customFolder=Path.Combine(dir,"自定义输出");
var redirected=new Work(new ConversionPreset("Redirect",preset){OutputDirectory=customFolder},bmp);
await center.Submit(redirected);
Check(redirected.Status=="完成" && File.Exists(Path.Combine(customFolder,Path.GetFileName(png))),"custom output directory");
var original=new Work(new ConversionPreset("Default",preset){OutputDirectory=""},bmp);
await center.Submit(original);
Check(original.Status=="完成" && Path.GetDirectoryName(original.Job.OutputFilePath)==dir,"blank directory defaults to source");
var hash=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(bmp)));
var jobs=Enumerable.Range(0,18).Select(i=>new Work(preset,bmp)).ToArray();
await Task.WhenAll(jobs.Select(center.Submit));
Check(jobs.All(w=>w.Status=="完成") && jobs.Select(w=>w.Job.OutputFilePath).Distinct().Count()==18,"18 unique outputs");
Check(hash==Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(bmp))),"source hash");
var cancelled=new Work(preset,bmp);cancelled.Cancel();await center.Submit(cancelled);
Check(cancelled.Status=="已取消" && cancelled.Job==null,"cancel before queue");
Check(!Directory.EnumerateFiles(dir,".fc-*").Any(),"clean staging");
static void FF(params string[] args)
{
    var si=new System.Diagnostics.ProcessStartInfo(Path.Combine(AppContext.BaseDirectory,"ffmpeg.exe")){UseShellExecute=false,CreateNoWindow=true};
    si.ArgumentList.Add("-v");si.ArgumentList.Add("error");
    foreach(var a in args)si.ArgumentList.Add(a);
    using var p=System.Diagnostics.Process.Start(si);
    if(!p.WaitForExit(20000)||p.ExitCode!=0)throw new Exception("FFmpeg "+string.Join(" ",args));
}
var video=Path.Combine(dir,"sample.mp4");var audio=Path.Combine(dir,"sample.wav");
FF("-f","lavfi","-i","testsrc2=size=80x64:rate=10","-f","lavfi","-i","sine=frequency=660","-t","1","-c:v","libx264",video);
FF("-i",video,"-vn",audio);
// Exercise a silent encoder. No stderr line should be required to stop it.
var quiet=new ConversionPreset("Quiet",OutputType.Mp4,"mp4"){InputPostConversionAction=InputPostConversionAction.Delete};
quiet.SetSettingsValue(ConversionPreset.ConversionSettingKeys.EnableFFMPEGCustomCommand,"True");
quiet.SetSettingsValue(ConversionPreset.ConversionSettingKeys.FFMPEGCustomCommand,
    "-loglevel error -nostats -vf tpad=stop_mode=clone:stop_duration=180,scale=1280:720 -c:v libx264 -threads 2");
var single=new TaskCenter(1);
var sourceHash=FileHash(video);
for(int i=0;i<3;i++){
    var active=new Work(quiet,video);
    var running=single.Submit(active);
    var clock=System.Diagnostics.Stopwatch.StartNew();
    while(!running.IsCompleted && !File.Exists(active.Job?.OutputFilePath) && clock.ElapsedMilliseconds<5000)await Task.Delay(20);
    Check(!running.IsCompleted && File.Exists(active.Job?.OutputFilePath),"encoder writing staging output");
    var pending=new Work(preset,bmp);
    var queued=single.Submit(pending);
    await Task.Delay(120);
    pending.Cancel();
    await queued.WaitAsync(TimeSpan.FromSeconds(2));
    Check(pending.Status=="已取消" && pending.Job==null && !running.IsCompleted,"queued cancel while slot occupied");
    clock.Restart();
    active.Cancel();
    active.Cancel();
    var requestMs=clock.ElapsedMilliseconds;
    await running.WaitAsync(TimeSpan.FromSeconds(3));
    Check(active.Status=="已取消" && FileHash(video)==sourceHash && !Directory.EnumerateFiles(dir,".fc-*").Any(),
          $"silent cancel request {requestMs}ms, stopped and cleaned {clock.ElapsedMilliseconds}ms");
}
var next=new Work(preset,bmp);
await single.Submit(next).WaitAsync(TimeSpan.FromSeconds(3));
Check(next.Status=="完成","slot reused after cancel");

var document=Path.Combine(dir,"pages.pdf");
using(var pages=new MagickImageCollection()){
    for(int i=0;i<6;i++)pages.Add(new MagickImage(i%2==0?MagickColors.Black:MagickColors.White,144,144));
    pages.Write(document);
}
var pdfJob=new Work(new ConversionPreset("Pages",OutputType.Png,"pdf"),document);
await single.Submit(pdfJob).WaitAsync(TimeSpan.FromSeconds(30));
Check(pdfJob.Status=="完成" && pdfJob.Job.Outputs.Length==6,"PDF six pages "+pdfJob.Status);
for(int i=0;i<6;i++){
    using var page=new MagickImage(pdfJob.Job.Outputs[i]);
    Check((page.GetPixels().GetPixel(30,30).GetChannel(0)>32000)==(i%2==1),"PDF order "+i);
}
var fails=new List<string>();
var reference=args.Length>2?Path.GetFullPath(args[2]):null;
string FileHash(string file)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));
string StreamHash(string file)
{
    var si=new System.Diagnostics.ProcessStartInfo(Path.Combine(AppContext.BaseDirectory,"ffmpeg.exe")){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true};
    foreach(var arg in new[]{"-v","error","-xerror","-i",file,"-map","0","-f","streamhash","-hash","sha256","-"})si.ArgumentList.Add(arg);
    using var p=System.Diagnostics.Process.Start(si);
    var result=p.StandardOutput.ReadToEnd();
    p.WaitForExit();
    return p.ExitCode==0?result.Trim():"";
}

foreach(var type in Enum.GetValues<OutputType>().Skip(1))
{
    try{
        var source=type switch {
            OutputType.Avi or OutputType.Webm or OutputType.Ogv or OutputType.Mkv or OutputType.Mp4 or OutputType.Gif=>video,
            OutputType.Mp3 or OutputType.Flac or OutputType.Ogg or OutputType.Aac=>audio,
            OutputType.Wav=>video,
            OutputType.Png=>bmp,
            _=>png
        };
        var option=settings.ConversionPresets.FirstOrDefault(p=>p.OutputType==type && p.InputTypes.Contains(SettingsService.Extension(source)));
        option??=new ConversionPreset("sample",type,SettingsService.Extension(source));
        var w=new Work(option,source);await center.Submit(w).WaitAsync(TimeSpan.FromSeconds(40));
        if(w.Status!="完成")throw new Exception(w.Status);
        if(reference!=null)
        {
            var output=Path.Combine(dir,"baseline."+type.ToString().ToLowerInvariant());
            var info=new System.Diagnostics.ProcessStartInfo(reference){WorkingDirectory=Path.GetDirectoryName(reference),UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
            foreach(var a in new[]{type.ToString(),source,output})info.ArgumentList.Add(a);
            using var refProcess=System.Diagnostics.Process.Start(info);
            var stdout=refProcess.StandardOutput.ReadToEndAsync();
            var stderr=refProcess.StandardError.ReadToEndAsync();
            if(!refProcess.WaitForExit(25000)){refProcess.Kill(true);throw new Exception("reference timeout");}
            await File.WriteAllTextAsync(output+".log",await stdout+await stderr);
            if(refProcess.ExitCode!=0||!File.Exists(output))throw new Exception("reference failed "+refProcess.ExitCode);
            var actual=w.Job.OutputFilePath;
            var diff=FileHash(output)==FileHash(actual)?"same bytes":"different";
            if(diff=="different"){
                if(type==OutputType.Png || type==OutputType.Avif || type==OutputType.Ico){
                    byte[] Pixels(string path){
                        var rgba=path+".rgba";
                        FF("-i",path,"-pix_fmt","rgba","-f","rawvideo",rgba);
                        return File.ReadAllBytes(rgba);
                    }
                    var left=Pixels(output);var right=Pixels(actual);
                    Check(left.Length>0 && left.Length==right.Length,"pixel count "+type);
                    var delta=left.Zip(right,(a,b)=>Math.Abs(a-b)).ToArray();
                    diff=delta.Max()==0?"identical RGBA":$"RGBA mean {delta.Average():F3} max {delta.Max()}";
                }
                else if(type==OutputType.Pdf){
                    MagickNET.SetGhostscriptDirectory(AppContext.BaseDirectory);
                    using var a=new MagickImage(output);using var b=new MagickImage(actual);
                    if(a.Compare(b,ErrorMetric.Absolute)==0)diff="same rendered page";
                }
                else{
                    var before=StreamHash(output);var after=StreamHash(actual);
                    diff=before.Length==0?"reference decode failed":before==after?"same stream":"different stream";
                }
            }
            Console.WriteLine("COMPARE "+type+" "+diff);
        }
        if(type==OutputType.Pdf)Check(File.ReadAllBytes(w.Job.OutputFilePath).Take(4).SequenceEqual("%PDF"u8.ToArray()),"PDF header");
        else if(type is OutputType.Avif or OutputType.Ico or OutputType.Png or OutputType.Webp or OutputType.Jpg){
            using var im=new MagickImage(w.Job.OutputFilePath);
            Check(im.Width>0&&im.Height>0,"decode "+type);
        }else{ FF("-xerror","-i",w.Job.OutputFilePath,"-f","null","-");Console.WriteLine("OK decode "+type); }
    }catch(Exception e){Console.WriteLine("FAIL "+type+" "+e.Message);fails.Add(type.ToString());}
}
var broken=Path.Combine(dir,"broken.bmp");File.WriteAllText(broken,"invalid");
var unsafePreset=new ConversionPreset("test",OutputType.Png,"bmp"){InputPostConversionAction=InputPostConversionAction.Delete};
var bad=new Work(unsafePreset,broken);await center.Submit(bad);
Check(bad.Status.StartsWith("失败")&&File.ReadAllText(broken)=="invalid","invalid file preserved");
Check(fails.Count==0,"17 formats");

var split=new ConversionPreset("rollback",OutputType.Png,"pdf"){OutputFileNameTemplate="(p)(f)-(n:i)",InputPostConversionAction=InputPostConversionAction.Delete};
var rollbackInput=Path.Combine(dir,"rollback.pdf");File.Copy(document,rollbackInput);
var collision=new FailedPublish(split,rollbackInput);
collision.PrepareConversion();
var blocked=split.GenerateOutputFilePath(rollbackInput,2,2);
var firstOutput=split.GenerateOutputFilePath(rollbackInput,1,2);
Check(blocked!=firstOutput,"distinct rollback targets");
Directory.CreateDirectory(blocked);
collision.StartConversion();
Check(collision.State==FileConverter.ConversionJobs.ConversionState.Failed && File.Exists(rollbackInput) &&
    !File.Exists(firstOutput) && !Directory.EnumerateFiles(dir,".fc-*").Any(),"partial publish rolled back");

sealed class FailedPublish(ConversionPreset preset,string input) : FileConverter.ConversionJobs.ConversionJob(preset,input)
{
    protected override int GetOutputFilesCount()=>2;
    protected override void Convert(){foreach(var path in Outputs)File.WriteAllText(path,"test");}
}
