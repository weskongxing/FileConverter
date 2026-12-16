using System;
using System.IO;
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
    readonly List<Action> pageRefresh=new();
    void JobsPage()
    {
        if(batches.Count==0){
            page.Children.Add(Card(Row(WithIcon("\uE9F5",Caption(L("还没有转换任务","No tasks yet"),L("在主页选择文件，或通过资源管理器右键菜单开始。","Add files on the home page or start from File Explorer."))),Button(L("选择文件","Add files"),()=>OpenMain(0),true))));
            return;
        }
        page.Children.Add(Button(L("查看统一进度","Show progress"),ShowProgress,true));
        foreach(var b in batches.AsEnumerable().Reverse())
        {
            var panel=Column();panel.Children.Add(Text(b.Title,18));
            foreach(var w in b.Items){
                var row=Text("");
                void Sync()=>row.Text=$"{Path.GetFileName(w.Input)}  ·  {LocalStatus(w.Status)}  {(w.Finished?w.Job?.OutputFilePath:w.Job?.Progress.ToString("P0"))}";
                Sync();if(!w.Finished)pageRefresh.Add(Sync);panel.Children.Add(row);
            }
            page.Children.Add(Card(panel));
        }
    }
    void ShowProgress()
    {
        if(monitor==null)
        {
            var root=new Grid{Margin=new Thickness(22),RowSpacing=16};
            root.RowDefinitions.Add(new(){Height=GridLength.Auto});root.RowDefinitions.Add(new());root.RowDefinitions.Add(new(){Height=GridLength.Auto});
            root.Children.Add(totals);var scroll=Scroll(progress);Grid.SetRow(scroll,1);root.Children.Add(scroll);
            var actions=Row(Button(L("打开任务中心","Open tasks"),()=>OpenMain(1)),Button(L("后台运行","Run in background"),HideProgress),Button(L("取消全部","Cancel all"),ConfirmExit));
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
            refresh.Add(()=>{var n=b.Items.Count(x=>x.Finished);title.Text=$"{b.Title}   {n} / {b.Items.Length}";cancel.IsEnabled=n<b.Items.Length;});
            foreach(var w in b.Items)
            {
                var info=Column(5);var status=Text("",13);
                var bar=new ProgressBar{Maximum=1};
                var stop=Button(L("取消","Cancel"),w.Cancel);
                info.Children.Add(Text(Path.GetFileName(w.Input)+"   →   "+w.Preset.OutputType));
                info.Children.Add(bar);info.Children.Add(status);
                items.Children.Add(Row(info,stop));
                refresh.Add(()=>{
                    var value=Math.Clamp(w.Job?.Progress??0,0,1);
                    status.Text=w.Status=="完成"?w.Job.OutputFilePath:LocalStatus(w.Status)+(value>0 && !w.Finished?$"  {value:P0}":"");
                    bar.IsIndeterminate=!w.Finished && value==0 && w.Job!=null;
                    bar.Value=value;
                    stop.IsEnabled=!w.Finished && (w.Job==null||w.Job.CanCancel);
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
        foreach(var show in pageRefresh)show();
        var jobs=batches.SelectMany(b=>b.Items).ToArray();
        totals.Text=English?$"Total {jobs.Length}    ·    Running {jobs.Count(w=>!w.Finished&&w.Job!=null)}    ·    Queued {jobs.Count(w=>!w.Finished&&w.Job==null)}    ·    Finished {jobs.Count(w=>w.Finished)}":$"共 {jobs.Length} 项    ·    运行 {jobs.Count(w=>!w.Finished&&w.Job!=null)}    ·    等待 {jobs.Count(w=>!w.Finished&&w.Job==null)}    ·    已结束 {jobs.Count(w=>w.Finished)}";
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
