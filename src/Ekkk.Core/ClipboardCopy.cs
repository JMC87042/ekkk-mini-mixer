using System.Runtime.InteropServices;

namespace Ekkk.Core;

public static class ClipboardCopy
{
    public const int BusyHResult=unchecked((int)0x800401D0);
    // Preserve the caller's synchronization context: Windows clipboard writes must stay on the UI STA.
    public static async Task<bool> TryAsync(Action write, CancellationToken cancellation=default,
        int attempts=8, int delayMilliseconds=120,
        Func<TimeSpan,CancellationToken,Task>? delay=null)
    {
        ArgumentNullException.ThrowIfNull(write);
        if(attempts<1||delayMilliseconds<0)throw new ArgumentOutOfRangeException(nameof(attempts));
        delay??=Task.Delay;
        for(int i=0;i<attempts;i++)
        {
            cancellation.ThrowIfCancellationRequested();
            try{write();return true;}
            catch(ExternalException e) when(e.ErrorCode==BusyHResult)
            {
                if(i==attempts-1)return false;
                await delay(TimeSpan.FromMilliseconds(delayMilliseconds),cancellation);
            }
        }
        return false;
    }
}
