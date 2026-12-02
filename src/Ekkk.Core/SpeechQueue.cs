namespace Ekkk.Core;

// One worker owns generation and playback. Cancellation never starts another voice concurrently.
public sealed class SpeechQueue : IAsyncDisposable
{
    readonly object gate=new();
    readonly Queue<ChatEvent> pending=new();
    readonly SemaphoreSlim signal=new(0,1);
    readonly CancellationTokenSource life=new();
    CancellationTokenSource? current;
    string? currentUser;
    readonly Task worker;
    readonly Func<ChatEvent,CancellationToken,Task> play;
    readonly Func<int> limit;
    readonly Func<int> maxWait;
    public event Action<Exception>? Failed;
    public SpeechQueue(Func<ChatEvent,CancellationToken,Task> play,Func<int> limit,Func<int> maxWait)
    { this.play=play;this.limit=limit;this.maxWait=maxWait;worker=Task.Run(Run); }
    public void Enqueue(ChatEvent e)
    {
        lock(gate) { while(pending.Count>=limit())pending.Dequeue();pending.Enqueue(e);if(signal.CurrentCount==0)signal.Release(); }
    }
    public void Cancel(string? user=null)
    {
        lock(gate)
        {
            var keep=user is null?Array.Empty<ChatEvent>():pending.Where(e=>e.UserKey!=user).ToArray();pending.Clear();foreach(var e in keep)pending.Enqueue(e);
            if(user is null||currentUser==user)current?.Cancel();
        }
    }
    async Task Run()
    {
        try
        {
            while(!life.IsCancellationRequested)
            {
                await signal.WaitAsync(life.Token);
                while(true)
                {
                    ChatEvent e;CancellationTokenSource c;
                    lock(gate) { if(!pending.TryDequeue(out e!))break;current=c=CancellationTokenSource.CreateLinkedTokenSource(life.Token);currentUser=e.UserKey; }
                    try { if(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()-e.Timestamp<=maxWait()*1000)await play(e,c.Token); }
                    catch(OperationCanceledException) { }
                    catch(Exception ex) { Failed?.Invoke(ex); }
                    finally { lock(gate){if(current==c){current=null;currentUser=null;}} c.Dispose(); }
                }
            }
        }
        catch(OperationCanceledException) { }
    }
    public async ValueTask DisposeAsync() { life.Cancel();Cancel();await worker;life.Dispose();signal.Dispose(); }
}
