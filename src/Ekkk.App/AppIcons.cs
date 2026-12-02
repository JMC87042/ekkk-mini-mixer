using System.Windows;
using System.Windows.Media.Imaging;
namespace Ekkk.App;
static class AppIcons
{
    static BitmapFrame? windowIcon;
    public static BitmapFrame Window => windowIcon??=BitmapFrame.Create(new Uri("pack://application:,,,/Assets/Ekkk-180.png",UriKind.Absolute));
    public static System.Drawing.Icon CreateTrayIcon()
    {
        using var stream=Application.GetResourceStream(new Uri("/Assets/Ekkk.ico",UriKind.Relative))!.Stream;
        using var icon=new System.Drawing.Icon(stream,new System.Drawing.Size(32,32));
        return (System.Drawing.Icon)icon.Clone();
    }
}
