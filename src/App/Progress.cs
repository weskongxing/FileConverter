using System;
using System.IO;
using System.Text.Json;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using FileConverter;
using FileConverter.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
namespace Fluent;
public sealed partial class App
{
    void Submit(ConversionPreset preset,IEnumerable<string> files)
    {
        Submit(new Batch(preset.FullName,files.Select(f=>new Work(preset,f)).ToArray()));
    }
    void Submit(Batch batch)
    {
        batches.Add(batch);active=true;doneAt=null;
        foreach(var job in batch.Items)_=center.Submit(job);
        ShowProgress();
        if(nav?.SelectedItem is NavigationViewItem {Tag:1})Render(1);
        timer.Start();
    }
    sealed record HistoryEntry(Guid Id,string Input,string Output,DateTimeOffset Completed);
    readonly HashSet<Guid> recorded=new();
    List<HistoryEntry> history=new();
    static string HistoryFile=>Path.Combine(SettingsService.Home,"History.json");
    void LoadHistory(){
        try{
            if(File.Exists(HistoryFile))history=JsonSerializer.Deserialize<List<HistoryEntry>>(File.ReadAllText(HistoryFile))??new();
        }catch(Exception ex){error=ex.Message;}
    }
    void SaveHistory(){
        var temp=HistoryFile+".tmp";
        File.WriteAllText(temp,JsonSerializer.Serialize(history));
        File.Move(temp,HistoryFile,true);
    }
    void RecordFinished(){
        bool changed=false;
        foreach(var w in batches.SelectMany(b=>b.Items)){
            if(!w.Finished||w.Status!="完成"||!recorded.Add(w.Id))continue;
            history.Add(new(w.Id,w.Input,w.Job.OutputFilePath,DateTimeOffset.Now));
            changed=true;
        }
        if(!changed)return;
        try{SaveHistory();}catch(Exception e){error=e.Message;}
        if(nav?.SelectedItem is NavigationViewItem {Tag:1})Render(1);
    }
    void RemoveHistory(HashSet<Guid> ids){
        var old=history;
        history=old.Where(h=>!ids.Contains(h.Id)).ToList();
        try{SaveHistory();}catch(Exception e){history=old;error=e.Message;}
        if(nav.SelectedItem is NavigationViewItem {Tag:1})Render(1);
    }
    void JobsPage()
    {
        var view=Button(L("查看任务进度","Show task progress"),ShowProgress,true);
        view.IsEnabled=batches.Count>0;
        var clear=Button(L("全部删除","Delete all"),async ()=>{
            var ids=history.Select(h=>h.Id).ToHashSet();
            var dlg=new ContentDialog{XamlRoot=page.XamlRoot,RequestedTheme=page.ActualTheme,
                Title=L("删除全部历史记录？","Clear all history?"),
                Content=L("保留原文件和转换结果。","Source and output files will be kept."),
                PrimaryButtonText=L("删除","Delete"),CloseButtonText=L("取消","Cancel")};
            if(await dlg.ShowAsync()==ContentDialogResult.Primary)RemoveHistory(ids);
        });
        clear.IsEnabled=history.Count>0;
        page.Children.Add(Row(view,clear));
        if(history.Count==0)page.Children.Add(Card(Text(L("还没有已完成的任务","No completed tasks yet"))));
        foreach(var h in history.AsEnumerable().Reverse()){
            var caption=Caption(Path.GetFileName(h.Input)+"  →  "+Path.GetFileName(h.Output),
                h.Completed.ToLocalTime().ToString("g")+"   ·   "+h.Output);
            page.Children.Add(Card(Row(caption,Button(L("删除","Delete"),()=>RemoveHistory(new(){h.Id})))));
        }
    }
    void ShowProgress()
    {
        if(monitor==null)
        {
            var root=new Grid{Margin=new Thickness(22),RowSpacing=16};
            root.RowDefinitions.Add(new(){Height=GridLength.Auto});root.RowDefinitions.Add(new());root.RowDefinitions.Add(new(){Height=GridLength.Auto});
            root.Children.Add(totals);var scroll=Scroll(progress);Grid.SetRow(scroll,1);root.Children.Add(scroll);
            var actions=Row(Button(L("历史任务","History"),()=>OpenMain(1)),Button(L("后台运行","Run in background"),HideProgress),Button(L("取消全部","Cancel all"),ConfirmExit));
            Grid.SetRow(actions,2);root.Children.Add(actions);
            monitor=Frame(L("File Converter · 转换进度","File Converter · Progress"),730,610,root);
            monitor.AppWindow.Closing+=(_,e)=>{if(!quitting){e.Cancel=true;AskClose();}};
        }
        while(progress.Children.Count<batches.Count)
        {
            var b=batches[progress.Children.Count];
            var items=Column(14);
            var title=Text("",16);
            var cancel=Button(L("取消组","Cancel group"),()=>{foreach(var w in b.Items)w.Cancel();});
            var expander=new Expander{CornerRadius=new CornerRadius(10),Header=Row(title,cancel),Content=items,IsExpanded=true,HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Stretch};
            progress.Children.Add(expander);
            int lastCount=-1;
            refresh.Add(()=>{
                if(lastCount==b.Items.Length)return;
                var count=b.Items.Count(x=>x.Finished);
                if(count!=lastCount)title.Text=$"{b.Title}   {count} / {b.Items.Length}";
                lastCount=count;
                cancel.IsEnabled=b.Items.Any(x=>x.CanCancel);
            });
            foreach(var w in b.Items)
            {
                var info=Column(5);var status=Text("",13);
                var bar=new ProgressBar{Maximum=1};
                var stop=Button(L("取消","Cancel"),w.Cancel);
                info.Children.Add(Text(Path.GetFileName(w.Input)+"   →   "+w.Preset.OutputType));
                info.Children.Add(bar);info.Children.Add(status);
                items.Children.Add(Row(info,stop));
                (string,float,bool,bool,bool,bool)? previous=null;
                refresh.Add(()=>{
                    var finished=w.Finished;
                    var value=Math.Clamp(w.Job?.Progress??0,0,1);
                    var state=w.Status;
                    var current=(state,value,finished,w.CancelPending,w.CanCancel,English);
                    if(previous==current)return;
                    previous=current;
                    status.Text=current.CancelPending?L("正在取消…","Canceling…"):state=="完成"?w.Job.OutputFilePath:LocalStatus(state)+(value>0 && !finished?$"  {value:P0}":"");
                    bar.IsIndeterminate=!finished && value==0 && w.Job!=null;
                    bar.Value=value;
                    stop.IsEnabled=current.CanCancel;
                });
            }
        }
        if(active)tray??=new Tray(monitor,ShowProgress,()=>OpenMain(1),ConfirmExit);
        background=false;
        monitor.AppWindow.Show();monitor.Activate();
        if(!Running)UpdateRows();
    }
    void UpdateRows()
    {
        foreach(var show in refresh)show();
        RecordFinished();
        int running=0,queued=0,finished=0;
        foreach(var batch in batches)
            foreach(var job in batch.Items)
                if(job.Finished)finished++;
                else if(job.Job==null)queued++;
                else running++;
        int total=running+queued+finished;
        totals.Text=English?$"Total {total}    ·    Running {running}    ·    Queued {queued}    ·    Finished {finished}":$"共 {total} 项    ·    运行 {running}    ·    等待 {queued}    ·    已结束 {finished}";
    }
    async void Tick()
    {
        UpdateRows();
        if(Running)return;
        if(active)
        {
            active=false;
            doneAt=DateTime.UtcNow;
            if(nav?.SelectedItem is NavigationViewItem {Tag:1})Render(1);
            var good=batches.SelectMany(b=>b.Items).Where(w=>w.Status=="完成").ToArray();
            var all=good.Length==batches.Sum(b=>b.Items.Length);
            tray?.Notify(all?L("转换完成","Conversion complete"):L("转换已结束，存在失败或取消的任务","Some tasks failed or were canceled"));
            if(!all){doneAt=null;if(background)ShowProgress();}
            if(cfg.CopyFilesInClipboardAfterConversion && good.Length>0)
            {
                try{
                    var files=new List<StorageFile>();
                    foreach(var w in good)foreach(var file in w.Job.Outputs)files.Add(await StorageFile.GetFileFromPathAsync(file));
                    var data=new DataPackage();data.SetStorageItems(files);Clipboard.SetContent(data);Clipboard.Flush();
                }catch(Exception e){FileConverter.Diagnostics.Debug.Log(e.Message);}
            }
        }
        if(Running||asking)return;
        if(doneAt!=null && (background || cfg.ExitApplicationWhenConversionsFinished))
        {
            if((DateTime.UtcNow-doneAt.Value).TotalSeconds<Math.Max(background?2:0,cfg.DurationBetweenEndOfConversionsAndApplicationExit))return;
            monitor.AppWindow.Hide();
        }
        timer.Stop();tray?.Dispose();tray=null;background=false;FinishIfIdle();
    }
    void FinishIfIdle()
    {
        if(Running || main?.AppWindow.IsVisible==true || monitor?.AppWindow.IsVisible==true)return;
        RecordFinished();
        quitting=true;tray?.Dispose();Exit();
    }
    void HideProgress()
    {
        if(Running)
        {
            tray??=new Tray(monitor,ShowProgress,()=>OpenMain(1),ConfirmExit);
            if(!tray.Ready){
                tray.Dispose();tray=null;
                totals.Text=L("托盘图标无法创建，转换将在此窗口继续。","Tray unavailable. Conversion continues here.");
                return;
            }
            background=true;
        }
        monitor.AppWindow.Hide();FinishIfIdle();
    }
    async void AskClose()
    {
        if(asking)return;
        if(!Running||cfg.CloseMode=="Background"){HideProgress();return;}
        asking=true;
        try{
            var groups=batches.Where(b=>b.Items.Any(w=>!w.Finished)).ToArray();
            var remember=new CheckBox{Content=L("以后关闭时转入后台","Always continue in background")};
            var dialog=new ContentDialog{XamlRoot=progress.XamlRoot,Title=L("转换尚未完成","Conversion in progress"),Content=remember,PrimaryButtonText=L("后台继续","Continue in background"),CloseButtonText=L("返回","Back"),DefaultButton=ContentDialogButton.Primary};
            if(groups.Length==1)dialog.SecondaryButtonText=L("取消本批次","Cancel batch");
            var result=await dialog.ShowAsync();
            if(result==ContentDialogResult.Primary){
                if(remember.IsChecked==true){cfg.CloseMode="Background";SettingsService.Apply(cfg);}
                HideProgress();
            }
            if(result==ContentDialogResult.Secondary)foreach(var w in groups[0].Items)w.Cancel();
        }finally{asking=false;}
    }
    async void ConfirmExit()
    {
        if(asking)return;
        if(!Running){HideProgress();return;}
        ShowProgress();
        asking=true;
        try{
            var pending=batches.SelectMany(b=>b.Items).Where(w=>!w.Finished).ToArray();
            var dialog=new ContentDialog{XamlRoot=progress.XamlRoot,Title=L("取消全部转换？","Cancel all conversions?"),Content=L("将取消 ","Cancel ")+pending.Length+L(" 项任务。不可中断的任务将等待收尾。"," tasks. Non-interruptible tasks will finish."),PrimaryButtonText=L("取消任务","Cancel tasks"),CloseButtonText=L("返回","Back"),DefaultButton=ContentDialogButton.Close};
            if(await dialog.ShowAsync()==ContentDialogResult.Primary)foreach(var w in pending)w.Cancel();
        }finally{asking=false;}
    }
}
