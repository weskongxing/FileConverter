using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using FileConverter.ConversionJobs;
namespace FileConverter;

public sealed class Work
{
    public Guid Id {get;}=Guid.NewGuid();
    public string Input {get;}
    public ConversionPreset Preset {get;}
    public ConversionJob Job {get;private set;}
    public volatile string Status="等待中";
    public volatile bool Finished;
    readonly CancellationTokenSource cancel=new();
    public Work(ConversionPreset preset,string input,bool defaultToSource=false)
    {
        Input=input;
        Preset=new ConversionPreset(preset.ShortName,preset){InputPostConversionAction=preset.InputPostConversionAction};
        if(defaultToSource)Preset.OutputDirectory??="";
    }

    public void Cancel()
    {
        if(Finished || (Job is ConversionJob_Office && !Job.CanCancel))return;
        cancel.Cancel();
        if(Job?.CanCancel==true) Job.Cancel();
    }

    internal async Task Execute(TaskCenter limit,SemaphoreSlim optical)
    {
        var ct=cancel.Token;
        try
        {
            bool cd=Path.GetExtension(Input).Equals(".cda",StringComparison.OrdinalIgnoreCase);
            if(cd) await optical.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                await limit.WaitAsync(ct).ConfigureAwait(false);
                try
                {
                    ct.ThrowIfCancellationRequested();
                    Status="准备中";
                    Job=ConversionJobFactory.Create(Preset,Input);
                    Job.PropertyChanged+=(_,e)=>{
                        if(e.PropertyName==nameof(Job.State) && ct.IsCancellationRequested && Job.CanCancel) Job.Cancel();
                    };
                    void Run()
                    {
                    Job.PrepareConversion();
                    if (Job is not ConversionJob_Office) ct.ThrowIfCancellationRequested();
                    if(Job.State==ConversionState.Ready)
                    {
                        Status="转换中";
                        Job.StartConversion();
                    }
                    }
                    if (Job is ConversionJob_Office)
                    {
                        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                        var sta=new Thread(() => {
                            try { Run(); finished.TrySetResult(); }
                            catch(Exception ex) { finished.TrySetException(ex); }
                        }) { IsBackground=true, Name="Office conversion" };
                        sta.SetApartmentState(ApartmentState.STA);
                        sta.Start();
                        await finished.Task.ConfigureAwait(false);
                    }
                    else Run();
                    Status=Job.State==ConversionState.Done?"完成":ct.IsCancellationRequested?"已取消":"失败 · "+Job.ErrorMessage;
                }
                finally { limit.Release(); }
            }
            finally { if(cd) optical.Release(); }
        }
        catch(OperationCanceledException){Status="已取消";}
        catch(Exception e){Status="失败 · "+e.Message;Diagnostics.Debug.Log(e.ToString());}
        finally {Finished=true;}
    }
}

public sealed class TaskCenter
{
    readonly object gate=new();
    int capacity,running;
    TaskCompletionSource signal=new(TaskCreationOptions.RunContinuationsAsynchronously);
    void Wake(){
        var old=signal;
        signal=new(TaskCreationOptions.RunContinuationsAsynchronously);
        old.TrySetResult();
    }
    internal async Task WaitAsync(CancellationToken ct){
        while(true){
            Task changed;
            lock(gate){
                ct.ThrowIfCancellationRequested();
                if(running<capacity){running++;return;}
                changed=signal.Task;
            }
            await changed.WaitAsync(ct).ConfigureAwait(false);
        }
    }
    internal void Release(){lock(gate){running--;Wake();}}
    public void Resize(int parallelism){
        lock(gate){capacity=parallelism>0?parallelism:Math.Max(1,Environment.ProcessorCount/2);Wake();}
    }
    readonly SemaphoreSlim optical=new(1);
    public TaskCenter(int parallelism)
    {
        Resize(parallelism);
    }
    public Task Submit(Work job)=>Task.Run(()=>job.Execute(this,optical));
}
