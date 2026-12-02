using System.Windows;
using System.Windows.Threading;
namespace Ekkk.App;
public partial class App : Application
{
    Mutex? instance;
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        instance=new Mutex(true,"Local\\EkkkMiniMixerV1",out var created);
        if(!created){MessageBox.Show("Mini Mixer가 이미 실행 중입니다. 트레이 아이콘 또는 Ctrl+Shift+M으로 복원하세요.");Shutdown();return;}
        ShutdownMode=ShutdownMode.OnExplicitShutdown;
        DispatcherUnhandledException+=(_,a)=>{MessageBox.Show("작업을 완료하지 못했습니다.\n"+a.Exception.Message,"EKKK Mini Mixer");a.Handled=true;};
        var window=new MainWindow();MainWindow=window;window.Show();
    }
    protected override void OnExit(ExitEventArgs e){instance?.Dispose();base.OnExit(e);}
}
