using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Ekkk.Core;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Ekkk.App;
public sealed record YouTubeInfo(string Title,double Position,double Duration);
public sealed class YouTubeWindow : Window
{
    readonly WebView2 web=new();
    readonly TextBox address=new(){MinWidth=180,VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,6,0),ToolTip="YouTube 영상 주소"};
    readonly TextBlock notice=new(){Text="위에 YouTube 주소를 붙여 넣고 추가·재생을 누르세요.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(5),Foreground=Brushes.DimGray,FontSize=11};
    readonly Button play=new(){Content="▶ 재생"};
    bool ready,initialized,disposed,playing;
    bool playRequested;
    const string PlayerHost="ekkk-mini-mixer.local";
    int lastVolume=-1;
    double duration;
    public string? CurrentVideoId { get; private set; }
    public bool HasVideo => CurrentVideoId is not null;
    public event Action? Ended;
    public event Action<bool>? PlaybackState;
    public event Action<string>? Error;
    public event Action<YouTubeInfo>? Info;
    public event Action<string>? VideoRequested;
    public event Action? PreviousRequested;
    public event Action? NextRequested;
    public YouTubeWindow()
    {
        Title="YouTube · EKKK · "+AppBuild.Label;Icon=AppIcons.Window;Width=740;Height=540;MinWidth=500;MinHeight=400;
        Background=new SolidColorBrush(Color.FromRgb(241,244,246));
        var layout=new DockPanel();var toolbar=new StackPanel{Margin=new Thickness(10)};
        var input=new DockPanel();var add=new Button{Content="추가·재생"};DockPanel.SetDock(add,Dock.Right);input.Children.Add(add);input.Children.Add(address);toolbar.Children.Add(input);
        void Submit()
        {
            var id=VideoId(address.Text.Trim());
            if(id is null){notice.Text="유효한 YouTube 영상 주소를 입력하세요. (watch / youtu.be / shorts)";return;}
            VideoRequested?.Invoke("https://www.youtube.com/watch?v="+id);
        }
        add.Click+=(_,_)=>Submit();address.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){Submit();e.Handled=true;}};
        var controls=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,5,0,0)};
        var previous=new Button{Content="⏮ 이전"};previous.Click+=(_,_)=>PreviousRequested?.Invoke();controls.Children.Add(previous);
        play.Click+=(_,_)=>{if(!HasVideo){Submit();return;}Command(playing?"pauseVideo":"playVideo");};controls.Children.Add(play);
        var next=new Button{Content="다음 ⏭"};next.Click+=(_,_)=>NextRequested?.Invoke();controls.Children.Add(next);
        var retry=new Button{Content="새로고침"};retry.Click+=(_,_)=>{if(initialized&&!disposed){ready=false;notice.Text="플레이어를 다시 여는 중…";web.CoreWebView2.Navigate(PlayerUrl);}};controls.Children.Add(retry);
        var browser=new Button{Content="브라우저로 열기"};browser.Click+=(_,_)=>
        {
            var video=CurrentVideoId??VideoId(address.Text.Trim());
            if(video is null){notice.Text="먼저 YouTube 영상 주소를 입력하세요.";return;}
            try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://www.youtube.com/watch?v="+video){UseShellExecute=true});}
            catch(Exception e){notice.Text=e.Message;}
        };controls.Children.Add(browser);
        var output=new Button{Content="Windows 출력 설정"};output.Click+=(_,_)=>
        {
            try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:apps-volume"){UseShellExecute=true});}
            catch(Exception){notice.Text="Windows 설정 → 시스템 → 소리 → 볼륨 믹서에서 EKKK Mini Mixer의 출력을 선택하세요.";}
        };controls.Children.Add(output);
        toolbar.Children.Add(new TextBlock{Text="YouTube 출력: Windows 기본 / 앱별 출력 · Music Custom은 로컬 파일용",FontSize=11,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(5),Foreground=Brushes.DimGray});
        toolbar.Children.Add(controls);toolbar.Children.Add(notice);DockPanel.SetDock(toolbar,Dock.Top);layout.Children.Add(toolbar);layout.Children.Add(web);Content=layout;
        Loaded+=async(_,_)=>
        {
            try
            {
                // A native button is outside the browser's DOM user-activation chain.
                // Playback still starts only after the user's Add/Play request.
                var environment=await CoreWebView2Environment.CreateAsync(null,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"EKKK Mini Mixer","webview"),new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required"));
                if(disposed)return;
                await web.EnsureCoreWebView2Async(environment);
                if(disposed)return;
                initialized=true;web.CoreWebView2.Settings.IsWebMessageEnabled=true;web.CoreWebView2.Settings.AreDevToolsEnabled=false;
                web.CoreWebView2.SetVirtualHostNameToFolderMapping(PlayerHost,AppContext.BaseDirectory,CoreWebView2HostResourceAccessKind.DenyCors);
                // Identify this desktop embed with its own virtual parent origin,
                // as required by YouTube's desktop WebView client-identity guidance.
                web.CoreWebView2.AddWebResourceRequestedFilter("https://www.youtube.com/embed/*",CoreWebView2WebResourceContext.Document);
                web.CoreWebView2.WebResourceRequested+=(_,e)=>e.Request.Headers.SetHeader("Referer","https://"+PlayerHost+"/");
                web.CoreWebView2.NavigationCompleted+=(_,e)=>{if(!e.IsSuccess){ready=false;notice.Text="플레이어 페이지 로드 실패: "+e.WebErrorStatus+" · 새로고침하거나 브라우저로 열어 주세요.";Error?.Invoke(notice.Text);}};
                web.CoreWebView2.PermissionRequested+=(_,e)=>e.State=CoreWebView2PermissionState.Deny;
                web.CoreWebView2.NewWindowRequested+=(_,e)=>e.Handled=true;
                web.CoreWebView2.WebMessageReceived+=(_,e)=>
                {
                    if(e.Source!=PlayerUrl)return;
                    try
                    {
                        using var j=JsonDocument.Parse(e.WebMessageAsJson);var r=j.RootElement;
                        switch(r.GetProperty("kind").GetString())
                        {
                            case "ready":ready=true;lastVolume=-1;notice.Text="공식 플레이어 준비됨 · 재생 버튼으로 시작하세요.";if(playRequested)Command("playVideo");break;
                            case "ended":Ended?.Invoke();break;
                            case "state":playing=r.GetProperty("state").GetInt32()==1;play.Content=playing?"Ⅱ 일시정지":"▶ 재생";PlaybackState?.Invoke(playing);break;
                            case "error":notice.Text="YouTube 재생 오류 "+r.GetProperty("code").GetRawText()+" · 재생이 제한된 영상은 브라우저로 열어 주세요.";Error?.Invoke(notice.Text);break;
                            case "diagnostic":notice.Text=r.GetProperty("message").GetString()??"플레이어 상태를 확인하세요.";Error?.Invoke(notice.Text);break;
                            case "info":duration=r.GetProperty("duration").GetDouble();Info?.Invoke(new(r.GetProperty("title").GetString()??"YouTube",r.GetProperty("position").GetDouble(),duration));break;
                        }
                    }
                    catch(Exception ex) when(ex is JsonException or InvalidOperationException or KeyNotFoundException){ }
                };
                web.Source=new Uri(PlayerUrl);
            }
            catch(Exception e){if(disposed)return;notice.Text="무료 Microsoft Edge WebView2 런타임을 확인하세요. "+e.Message;Error?.Invoke(notice.Text);}
        };
        // Minimizing this normal video window must not pause the official player.
        Closed+=(_,_)=>{disposed=true;ready=false;web.Dispose();};
    }
    string PlayerUrl => "https://"+PlayerHost+"/youtube.html"+(CurrentVideoId is null?"":"?v="+CurrentVideoId);
    public void LoadVideo(string videoId)
    {
        if(VideoId("https://youtu.be/"+videoId)!=videoId)throw new ArgumentException("Invalid YouTube video ID",nameof(videoId));
        CurrentVideoId=videoId;address.Text="https://www.youtube.com/watch?v="+videoId;ready=false;playing=false;playRequested=true;play.Content="▶ 재생";duration=0;lastVolume=-1;
        notice.Text="공식 YouTube 플레이어를 여는 중입니다…";
        if(initialized&&!disposed)web.CoreWebView2.Navigate(PlayerUrl);
    }
    public static string? VideoId(string url)=>YouTubeAddress.VideoId(url);
    public async void Command(string method,double? value=null)
    {
        if(disposed||method is not ("playVideo" or "pauseVideo" or "setVolume" or "seekTo"))return;
        if(method is "playVideo" or "pauseVideo")playRequested=method=="playVideo";
        if(!ready){if(method=="playVideo")notice.Text="플레이어 준비 후 재생합니다. 영상 안의 재생 버튼도 사용할 수 있습니다.";return;}
        try{await web.ExecuteScriptAsync($"window.ekkkCommand('{method}',{(value??0).ToString(CultureInfo.InvariantCulture)})");}catch(Exception e) when(e is InvalidOperationException or ObjectDisposedException){ }
    }
    public void SetGain(float gain){var volume=(int)Math.Clamp(gain*100,0,100);if(!ready||volume==lastVolume)return;lastVolume=volume;Command("setVolume",volume);}
    public void SeekPercent(double percent)=>Command("seekTo",duration*Math.Clamp(percent,0,100)/100);
}
