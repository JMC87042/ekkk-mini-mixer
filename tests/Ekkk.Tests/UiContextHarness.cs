using System.Collections.Concurrent;
namespace Ekkk.Tests;
// A deterministic UI-like context, used to catch clipboard retries accidentally switching threads.
internal sealed class UiContextHarness : SynchronizationContext, IDisposable
{
    readonly ConcurrentQueue<(SendOrPostCallback callback,object? state)> work=new();
    readonly AutoResetEvent signal=new(false);
    public override void Post(SendOrPostCallback callback,object? state){work.Enqueue((callback,state));signal.Set();}
    public void Run(Func<Task> action)
    {
        var old=Current;SetSynchronizationContext(this);
        try
        {
            var task=action();var deadline=DateTime.UtcNow.AddSeconds(5);
            while(!task.IsCompleted)
            {
                if(DateTime.UtcNow>deadline)throw new TimeoutException("UI context did not finish");
                if(work.TryDequeue(out var item))item.callback(item.state);else signal.WaitOne(20);
            }
            task.GetAwaiter().GetResult();
        }
        finally{SetSynchronizationContext(old);}
    }
    public void Dispose()=>signal.Dispose();
}
