using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
namespace Ekkk.App;
static class NativeWindow
{
    static readonly HashSet<IntPtr> hooked=new();
    [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr hWnd,int id,uint modifiers,uint key);
    [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr hWnd,int id);
    [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr h,int n);
    [DllImport("user32.dll")]static extern int SetWindowLong(IntPtr h,int n,int value);
    [DllImport("user32.dll")]static extern bool SetWindowDisplayAffinity(IntPtr h,uint affinity);
    public static bool CaptureAllowed(Window w,bool allowed)=>SetWindowDisplayAffinity(new WindowInteropHelper(w).Handle,allowed?0u:0x11u);
    public static bool Protect(Window w)=>SetWindowDisplayAffinity(new WindowInteropHelper(w).Handle,0x11);
    public static void ClickThrough(Window w,bool enabled)
    {var h=new WindowInteropHelper(w).Handle;var flags=GetWindowLong(h,-20);SetWindowLong(h,-20,enabled?flags|0x20:flags&~0x20);}
    public static bool Hotkey(Window w,int key,Action restore)
    {
        var h=new WindowInteropHelper(w).Handle;UnregisterHotKey(h,1);
        if(hooked.Add(h))HwndSource.FromHwnd(h)?.AddHook((IntPtr _,int msg,IntPtr wp,IntPtr lp,ref bool handled)=>{if(msg==0x0312&&wp.ToInt32()==1){restore();handled=true;}return IntPtr.Zero;});
        return RegisterHotKey(h,1,0x4000|0x0002|0x0004,(uint)key);
    }
    public static void Clear(Window w){var h=new WindowInteropHelper(w).Handle;UnregisterHotKey(h,1);hooked.Remove(h);}
}
