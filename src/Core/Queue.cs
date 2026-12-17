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
    private volatile ConversionJob job;
    public ConversionJob Job => job;
    public volatile string Status="等待中";
    public volatile bool Finished;
    readonly CancellationTokenSource cancel=new();
    public Work(ConversionPreset preset,string input,bool defaultToSource=false)
    {
        Input=input;
        Preset=new ConversionPreset(preset.ShortName,preset){InputPostConversionAction=preset.InputPostConversionAction};
        if(defaultToSource)Preset.OutputDirectory??="";
    }

    public bool CancelPending => !Finished && cancel.IsCancellationRequested;
    public bool CanCancel => !Finished && !CancelPending && (Job?.CanCancel ?? true);

    public void Cancel()
    {
        // Set the flag immediately. Process termination and queue callbacks run off the UI thread.
        if(CanCancel) _ = cancel.CancelAsync();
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
                    job=ConversionJobFactory.Create(Preset,Input);
                    void Run()
                    {
                        ct.ThrowIfCancellationRequested();
                        Job.Cancellation = ct;
                        Job.PrepareConversion();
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
                            try { try { Run(); } finally { ((ConversionJob_Office)Job).CleanupOffice(); } finished.TrySetResult(); }
                            catch(Exception ex) { finished.TrySetException(ex); }
                        }) { IsBackground=true, Name="Office conversion" };
                        sta.SetApartmentState(ApartmentState.STA);
                        sta.Start();
                        await finished.Task.ConfigureAwait(false);
                    }
                    else
                    {
                        // Synchronous native codecs must not occupy the pool needed by cancellation.
                        await Task.Factory.StartNew(Run,ct,TaskCreationOptions.LongRunning,TaskScheduler.Default).ConfigureAwait(false);
                    }
                    Status=Job.State==ConversionState.Done?"完成":ct.IsCancellationRequested?"已取消":"失败 · "+Job.ErrorMessage;
                }
                finally { limit.Release(); }
            }
            finally { if(cd) optical.Release(); }
        }
        catch(OperationCanceledException){Status="已取消";}
        catch(Exception e){Status=ct.IsCancellationRequested?"已取消":"失败 · "+e.Message;Diagnostics.Debug.Log(e.ToString());}
        finally {Finished=true;}
    }
}

public sealed class TaskCenter
{
    readonly object gate=new();
    int capacity,running;
    readonly LinkedList<TaskCompletionSource> waiting=new();
    void Admit(){
        while(running<capacity && waiting.First is { } first){
            waiting.RemoveFirst();
            if(first.Value.TrySetResult())running++;
        }
    }
    internal async Task WaitAsync(CancellationToken ct){
        LinkedListNode<TaskCompletionSource> node;
        lock(gate){
            ct.ThrowIfCancellationRequested();
            if(running<capacity){running++;return;}
            node=waiting.AddLast(new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));
        }
        using var registration=ct.Register(()=>{
            lock(gate){
                if(node.List==null)return;
                waiting.Remove(node);
                node.Value.TrySetCanceled(ct);
            }
        });
        await node.Value.Task.ConfigureAwait(false);
    }
    internal void Release(){lock(gate){running--;Admit();}}
    public void Resize(int parallelism){
        lock(gate){capacity=parallelism>0?parallelism:Math.Max(1,Environment.ProcessorCount/2);Admit();}
    }
    readonly SemaphoreSlim optical=new(1);
    public TaskCenter(int parallelism)
    {
        Resize(parallelism);
    }
    public Task Submit(Work job)=>Task.Run(()=>job.Execute(this,optical));
}
