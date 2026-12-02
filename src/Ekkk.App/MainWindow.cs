using System.Diagnostics;
using System.Speech.Synthesis;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Ekkk.Core;
using Ekkk.Tts;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using Forms=System.Windows.Forms;

namespace Ekkk.App;

public sealed class MainWindow : Window
{
    readonly StateStore store=new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"EKKK Mini Mixer"));
    readonly Settings state;
    readonly AudioRouter audio;
    readonly NeuralEngine neural;
    YouTubeWindow? youtube;
    bool youtubePaused;
    bool youtubeActive;
    readonly Slider transparencySlider;
    Window? connectionKeyWindow;
    TextBox? connectionKeyBox;
    readonly SpeechQueue queue;
    readonly LocalBridge bridge;
    readonly Forms.NotifyIcon tray;
    readonly System.Drawing.Icon trayIcon;
    readonly CancellationTokenSource lifetime=new();
    readonly DispatcherTimer saveTimer=new(){Interval=TimeSpan.FromMilliseconds(350)};
    readonly DispatcherTimer meterTimer=new(){Interval=TimeSpan.FromMilliseconds(100)};
    readonly DispatcherTimer refreshTimer=new(){Interval=TimeSpan.FromSeconds(2)};
    readonly StackPanel chat=new();
    readonly TextBlock status=new(){FontSize=10,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(2,5,2,0),Foreground=Brush("#737C86")};
    readonly TextBlock title=new(){Text="로컬 음악을 추가하세요",FontSize=10,TextTrimming=TextTrimming.CharacterEllipsis,Foreground=Brush("#7A838D")};
    readonly TextBlock time=new(){FontSize=10,Text="00:00 / 00:00",HorizontalAlignment=HorizontalAlignment.Center,Foreground=Brush("#89919A")};
    readonly Dictionary<string,ProgressBar> meters=new();
    readonly Dictionary<string,TextBlock> peaks=new();
    readonly List<(ChatEvent Event,DateTimeOffset Arrived)> messages=new();
    readonly Button playButton=Button("▶",null);
    readonly ScrollViewer chatScroll;
    bool closing,clickThrough,collapsed;
    int trackIndex=-1;
    long trackEpoch;
    string? currentUser,currentMessage;
    double currentUserVolume=80;
    bool currentUserMuted;
    AudioFileReader? musicReader;
    Window? share;
    StackPanel? shareChat;
    Window? settingsWindow;
    public MainWindow()
    {
        state=store.Load();audio=new AudioRouter(state);neural=new NeuralEngine(Path.Combine(store.DirectoryPath,"models"));
        Title="EKKK Mini Mixer "+AppBuild.Label;Icon=AppIcons.Window;Width=248;SizeToContent=SizeToContent.Height;MinWidth=230;MaxWidth=260;
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;Topmost=state.Topmost;ShowInTaskbar=true;
        FontFamily=new FontFamily("Segoe UI");FontSize=12;Foreground=Brush("#373C43");
        Left=state.Left;Top=state.Top;Opacity=ChatRules.Opacity(state.Transparency);
        Resources.Add(typeof(Button),MakeButtonStyle());
        Resources.Add(typeof(Slider),MakeSliderStyle());
        var body=new StackPanel();
        var header=new DockPanel { Margin=new Thickness(0,0,0,9) };
        var minimize=Button("−",()=>WindowState=WindowState.Minimized);minimize.Padding=new Thickness(4);DockPanel.SetDock(minimize,Dock.Right);header.Children.Add(minimize);
        var gear=Button("⚙",OpenSettings);gear.Padding=new Thickness(4);gear.ToolTip="설정 · "+AppBuild.Label;DockPanel.SetDock(gear,Dock.Right);header.Children.Add(gear);
        transparencySlider=new Slider{Minimum=0,Maximum=100,Value=state.Transparency,Width=52,Margin=new Thickness(4,0,4,0),VerticalAlignment=VerticalAlignment.Center,ToolTip=$"추가 투명도 {state.Transparency:0}% · 100%는 화면만 투명"};
        System.Windows.Automation.AutomationProperties.SetName(transparencySlider,"추가 투명도");
        transparencySlider.ValueChanged+=(_,_)=>SetTransparency(transparencySlider.Value);
        DockPanel.SetDock(transparencySlider,Dock.Right);header.Children.Add(transparencySlider);
        var brand=new TextBlock { Text="EKKK",FontSize=14,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center };
        var subtitle=new TextBlock{Text="mini mixer",FontSize=10,Margin=new Thickness(6,3,0,0),Foreground=Brush("#7C858F"),VerticalAlignment=VerticalAlignment.Center};
        var branding=new StackPanel{Orientation=Orientation.Horizontal,Background=Brushes.Transparent};branding.Children.Add(brand);branding.Children.Add(subtitle);branding.MouseLeftButtonDown+=(_,e)=>{if(e.ButtonState==MouseButtonState.Pressed)DragMove();};header.Children.Add(branding);body.Children.Add(header);
        AddVolume(body,"Master",()=>state.Master,v=>state.Master=v,()=>state.MasterMuted,v=>state.MasterMuted=v);
        AddVolume(body,"Music",()=>state.Music,v=>state.Music=v,()=>state.MusicMuted,v=>state.MusicMuted=v);
        AddVolume(body,"Voice",()=>state.Voice,v=>state.Voice=v,()=>state.VoiceMuted,v=>{state.VoiceMuted=v;if(v){queue?.Cancel();audio.Voice.Stop();}});
        body.Children.Add(new Border{Height=1,Background=Brush("#D9DDE2"),Margin=new Thickness(0,9,0,8)});
        body.Children.Add(title);
        var controls=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,5,0,2)};
        controls.Children.Add(Button("⏮",()=>Advance(-1)));playButton.Click+=(_,_)=>TogglePlay();playButton.FontSize=16;playButton.MinWidth=55;controls.Children.Add(playButton);controls.Children.Add(Button("⏭",()=>Advance(1)));controls.Children.Add(Button("＋",AddMusic));var ytButton=Button("YouTube",OpenYouTube);ytButton.FontSize=9;ytButton.Padding=new Thickness(5,4,5,4);ytButton.ToolTip="YouTube URL 입력 및 별도 플레이어 열기";controls.Children.Add(ytButton);body.Children.Add(controls);body.Children.Add(time);
        var chatHeader=new DockPanel{Margin=new Thickness(0,8,0,4)};
        var collapse=Button("⌃",()=>{collapsed=!collapsed;chatScroll!.Visibility=collapsed?Visibility.Collapsed:Visibility.Visible;});DockPanel.SetDock(collapse,Dock.Right);chatHeader.Children.Add(collapse);
        var stop=Button("■",()=>{queue?.Cancel();audio.Voice.Stop();});stop.ToolTip="TTS 전체 중지";DockPanel.SetDock(stop,Dock.Right);chatHeader.Children.Add(stop);
        chatHeader.Children.Add(new TextBlock{Text="실시간 채팅 · AI 음성",FontSize=11,VerticalAlignment=VerticalAlignment.Center});body.Children.Add(chatHeader);
        chatScroll=new ScrollViewer{Content=chat,MaxHeight=260,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};body.Children.Add(chatScroll);body.Children.Add(status);
        body.Children.Add(new TextBlock{Text=AppBuild.Label+" · Windows",FontSize=9,Foreground=Brush("#89919A"),Margin=new Thickness(2,5,2,0)});
        Content=new Border{Background=new LinearGradientBrush(Color.FromArgb(237,250,251,252),Color.FromArgb(231,223,228,233),90),BorderBrush=Brush("#CDD2D8"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(19),Padding=new Thickness(13),Child=body};
        queue=new SpeechQueue(Speak,()=>state.QueueLimit,()=>state.MaxWaitSeconds);
        queue.Failed+=e=>Dispatcher.BeginInvoke(()=>Notice(e.Message));
        audio.Warning+=s=>Dispatcher.BeginInvoke(()=>Notice(s));
        bridge=new LocalBridge(state,e=>Dispatcher.InvokeAsync(()=>Receive(e)).Task);
        trayIcon=AppIcons.CreateTrayIcon();
        tray=new Forms.NotifyIcon { Icon=trayIcon,Text="EKKK Mini Mixer · Ctrl+Shift+M",Visible=true };
        var menu=new Forms.ContextMenuStrip();menu.Items.Add("믹서 복원",null,(_,_)=>Dispatcher.Invoke(Restore));menu.Items.Add("설정",null,(_,_)=>Dispatcher.Invoke(OpenSettings));menu.Items.Add("종료",null,(_,_)=>Dispatcher.Invoke(CloseApp));tray.ContextMenuStrip=menu;tray.DoubleClick+=(_,_)=>Dispatcher.Invoke(Restore);
        saveTimer.Tick+=(_,_)=>{saveTimer.Stop();try{store.Save(state);}catch(Exception e){Notice("설정 저장 실패: "+e.Message);}};
        meterTimer.Tick+=(_,_)=>Tick();meterTimer.Start();
        refreshTimer.Tick+=(_,_)=>{audio.Refresh();PruneChat();_ = Task.Run(()=>neural.UnloadIfIdle(TimeSpan.FromMinutes(2)));};refreshTimer.Start();
        MouseEnter+=(_,_)=>Fade(true);MouseLeave+=(_,_)=>Fade(false);
        LocationChanged+=(_,_)=>{state.Left=Left;state.Top=Top;Save();};
        SourceInitialized+=(_,_)=>
        {
            if(!NativeWindow.Hotkey(this,state.HotkeyKey,Restore))Notice("복원 단축키가 사용 중입니다. 트레이에서 복원하거나 설정에서 변경하세요.");
            if(!NativeWindow.CaptureAllowed(this,state.AllowMixerCapture))Notice("믹서 창 공유 표시 설정을 적용하지 못했습니다. Windows 공유 목록에서 확인해 주세요.");
            EnsureVisible();Fade(false);
        };
        Loaded+=async(_,_)=>
        {
            try{await bridge.Start();Notice(store.Warning??(neural.Installed?"로컬 청취 · 확장 연결 대기":"설정에서 무료 음성 모델을 설치하세요"));}
            catch(Exception e){Notice("로컬 연결 시작 실패: "+e.Message);}
        };
        Closing+=(_,e)=>{if(!closing){e.Cancel=true;Hide();}};
        RenderChat();
    }
    static SolidColorBrush Brush(string hex){try{return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));}catch{return Brushes.DimGray;}}
    static Style MakeButtonStyle()
    {
        var style=new Style(typeof(Button));style.Setters.Add(new Setter(Control.BackgroundProperty,Brush("#E3E7EB")));style.Setters.Add(new Setter(Control.ForegroundProperty,Brush("#59616A")));style.Setters.Add(new Setter(Control.BorderThicknessProperty,new Thickness(0)));style.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(7,4,7,4)));style.Setters.Add(new Setter(FrameworkElement.MarginProperty,new Thickness(2)));style.Setters.Add(new Setter(Control.CursorProperty,Cursors.Hand));
        var template=new ControlTemplate(typeof(Button));var border=new FrameworkElementFactory(typeof(Border));border.SetValue(Border.CornerRadiusProperty,new CornerRadius(10));border.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));border.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Control.PaddingProperty));var presenter=new FrameworkElementFactory(typeof(ContentPresenter));presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);presenter.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);border.AppendChild(presenter);template.VisualTree=border;style.Setters.Add(new Setter(Control.TemplateProperty,template));
        style.Triggers.Add(new Trigger{Property=IsMouseOverProperty,Value=true,Setters={new Setter(Control.BackgroundProperty,Brush("#D8DFE6"))}});
        style.Triggers.Add(new Trigger{Property=ButtonBase.IsPressedProperty,Value=true,Setters={new Setter(OpacityProperty,.72)}});
        style.Triggers.Add(new Trigger{Property=IsEnabledProperty,Value=false,Setters={new Setter(OpacityProperty,.45)}});
        return style;
    }
    static Style MakeSliderStyle() => (Style)Application.Current.FindResource(typeof(Slider));
    static Button Button(string text,Action? action){var b=new Button{Content=text};if(action is not null)b.Click+=(_,_)=>action();return b;}
    void AddVolume(Panel parent,string label,Func<double> get,Action<double> set,Func<bool> muted,Action<bool> mute)
    {
        var row=new Grid{Margin=new Thickness(0,2,0,0)};row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(43)});row.ColumnDefinitions.Add(new ColumnDefinition());row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(31)});
        row.Children.Add(new TextBlock{Text=label,FontSize=11,VerticalAlignment=VerticalAlignment.Center});
        var slider=new Slider{Minimum=0,Maximum=100,Value=get(),VerticalAlignment=VerticalAlignment.Center,ToolTip=$"{get():0}%",Margin=new Thickness(0,0,3,0)};Grid.SetColumn(slider,1);row.Children.Add(slider);
        var button=Button(muted()?"×":"♪",()=>{mute(!muted());Save();});button.ToolTip="음소거";button.Click+=(_,_)=>button.Content=muted()?"×":"♪";Grid.SetColumn(button,2);row.Children.Add(button);
        slider.ValueChanged+=(_,_)=>{set(slider.Value);slider.ToolTip=$"{slider.Value:0}%";Save();};parent.Children.Add(row);
        var meterRow=new DockPanel{Margin=new Thickness(44,0,5,2)};var peak=new TextBlock{FontSize=8,Width=31,Text="−∞",Foreground=Brush("#89929C")};DockPanel.SetDock(peak,Dock.Right);meterRow.Children.Add(peak);peaks[label]=peak;
        var meter=new ProgressBar{Height=2,Minimum=0,Maximum=1,Foreground=Brush("#949DA8"),Background=Brush("#D8DCE1"),VerticalAlignment=VerticalAlignment.Center};meterRow.Children.Add(meter);meters[label]=meter;parent.Children.Add(meterRow);
    }
    void Save(){saveTimer.Stop();saveTimer.Start();}
    void Notice(string message){status.Text=message;status.ToolTip=message;}
    void Restore(){clickThrough=false;NativeWindow.ClickThrough(this,false);state.Transparency=0;transparencySlider.Value=0;BeginAnimation(OpacityProperty,null);Opacity=.92;Show();WindowState=WindowState.Normal;EnsureVisible();Activate();Save();}
    void SetTransparency(double value)
    {
        state.Transparency=Math.Clamp(value,0,100);
        if(Math.Abs(transparencySlider.Value-state.Transparency)>.01)transparencySlider.Value=state.Transparency;
        transparencySlider.ToolTip=$"추가 투명도 {state.Transparency:0}% · 100%는 화면만 투명";
        Save();Fade(false);
    }
    async Task CopyConnectionKey()
    {
        try
        {
            if(await ClipboardCopy.TryAsync(()=>Clipboard.SetText(state.Token),lifetime.Token))
            {Notice("연결 키를 복사했습니다. 확장 팝업에 붙여 넣으세요.");return;}
            Notice("클립보드가 사용 중입니다. 연결 키 보기 창에서 확인하거나 다시 복사하세요.");
            ShowConnectionKey();
        }
        catch(OperationCanceledException) when(closing){ }
        catch(Exception){Notice("클립보드에 접근하지 못했습니다. 연결 키를 직접 표시합니다.");ShowConnectionKey();}
    }
    void ShowConnectionKey()
    {
        if(closing)return;
        if(connectionKeyWindow is not null){connectionKeyBox!.Text=state.Token;connectionKeyWindow.Activate();connectionKeyBox.Focus();connectionKeyBox.SelectAll();return;}
        var panel=new StackPanel{Margin=new Thickness(18)};
        panel.Children.Add(new TextBlock{Text="브라우저 확장 프로그램 연결 키",FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,8)});
        panel.Children.Add(new TextBlock{Text="아래 키를 확장 프로그램의 로컬 연결 키 칸에 붙여 넣으세요.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,10)});
        connectionKeyBox=new TextBox{Text=state.Token,IsReadOnly=true,FontFamily=new FontFamily("Consolas"),FontSize=13,Padding=new Thickness(8),HorizontalScrollBarVisibility=ScrollBarVisibility.Auto};panel.Children.Add(connectionKeyBox);
        var copy=Button("키 다시 복사",null);copy.Click+=async(_,_)=>{copy.IsEnabled=false;try{await CopyConnectionKey();}finally{copy.IsEnabled=true;}};panel.Children.Add(copy);
        panel.Children.Add(new TextBlock{Text="복사가 안 되면 잠시 후 다시 누르세요. 키를 재발급할 필요는 없습니다.",FontSize=11,TextWrapping=TextWrapping.Wrap,Foreground=Brush("#77818C"),Margin=new Thickness(0,6,0,0)});
        connectionKeyWindow=new Window{Title="EKKK · 연결 키 보기",Icon=AppIcons.Window,Width=520,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,Owner=settingsWindow??this,Background=Brush("#F4F5F7"),Content=panel,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        connectionKeyWindow.Resources.Add(typeof(Button),MakeButtonStyle());
        connectionKeyBox.CommandBindings.Add(new CommandBinding(ApplicationCommands.Copy,async(_,e)=>{e.Handled=true;await CopyConnectionKey();}));
        connectionKeyWindow.SourceInitialized+=(_,_)=>NativeWindow.Protect(connectionKeyWindow);
        connectionKeyWindow.Loaded+=(_,_)=>{connectionKeyBox?.Focus();connectionKeyBox?.SelectAll();};
        connectionKeyWindow.Closed+=(_,_)=>{connectionKeyWindow=null;connectionKeyBox=null;};connectionKeyWindow.Show();
    }
    void EnsureVisible()
    {
        // Coordinates are WPF device-independent pixels; verify against each monitor's DPI.
        var dpi=VisualTreeHelper.GetDpi(this);
        bool visible=Forms.Screen.AllScreens.Any(s=>new Rect(s.WorkingArea.Left/dpi.DpiScaleX,s.WorkingArea.Top/dpi.DpiScaleY,s.WorkingArea.Width/dpi.DpiScaleX,s.WorkingArea.Height/dpi.DpiScaleY).IntersectsWith(new Rect(Left,Top,Width,Math.Max(60,ActualHeight))));
        if(!visible){Left=SystemParameters.WorkArea.Left+30;Top=SystemParameters.WorkArea.Top+30;}
    }
    void Fade(bool hover)
    {
        // A fully transparent mixer remains the same visible top-level HWND so an
        // existing capture target is not destroyed. It must not intercept mouse input.
        if(state.Transparency>=100)hover=false;
        NativeWindow.ClickThrough(this,clickThrough||state.Transparency>=100);
        BeginAnimation(OpacityProperty,new DoubleAnimation(ChatRules.Opacity(state.Transparency,hover),TimeSpan.FromMilliseconds(140)));
    }
    bool Receive(ChatEvent e)
    {
        if(!ChatRules.Accept(state,e,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()))return false;
        var u=ChatRules.User(state,e.UserKey,NeuralEngine.VoiceIds);Save();
        messages.Add((e,DateTimeOffset.UtcNow));PruneChat();RenderChat();Notice("채팅 연결됨 · PC 내부 처리");
        if(!u.Muted&&!state.VoiceMuted&&(!e.IsOwn||state.ReadOwn)&&!string.IsNullOrEmpty(ChatRules.SpeechText(e.Text,state)))queue.Enqueue(e);
        return true;
    }
    void PruneChat()
    {
        var cutoff=DateTimeOffset.UtcNow.AddSeconds(-state.RetentionSeconds);var n=messages.RemoveAll(x=>x.Arrived<cutoff);
        while(messages.Count>state.Lines){messages.RemoveAt(0);n++;}if(n>0)RenderChat();
    }
    void RenderChat()
    {
        chat.Children.Clear();shareChat?.Children.Clear();chat.Visibility=state.ShowChat?Visibility.Visible:Visibility.Collapsed;
        foreach(var (e,_) in messages)
        {
            var u=ChatRules.User(state,e.UserKey,NeuralEngine.VoiceIds);if(u.Hidden)continue;
            var row=new StackPanel{Margin=new Thickness(0,2,0,3)};
            var name=Button((state.ShowIcons?(e.Digest==currentMessage?"▶ ":u.Muted?"× ":"♩ "):"")+e.Nickname,()=>OpenUser(e));name.FontSize=state.FontSize;name.Foreground=Brush(state.NameColor);name.HorizontalAlignment=HorizontalAlignment.Left;name.Padding=new Thickness(5,2,5,2);row.Children.Add(name);
            row.Children.Add(new TextBlock{Text=e.Text,TextWrapping=TextWrapping.Wrap,FontSize=state.FontSize,Foreground=Brush(state.TextColor),Margin=new Thickness(5,1,2,1)});
            chat.Children.Add(new Border{CornerRadius=new CornerRadius(8),Background=new SolidColorBrush(Color.FromArgb((byte)(255*state.ChatOpacity),e.Digest==currentMessage?(byte)223:(byte)246,e.Digest==currentMessage?(byte)229:(byte)248,e.Digest==currentMessage?(byte)236:(byte)250)),Child=row});
            if(shareChat is not null && (state.ShareNames||state.ShareText))shareChat.Children.Add(new TextBlock{Text=(state.ShareNames?e.Nickname+" · ":"")+(state.ShareText?e.Text:""),TextWrapping=TextWrapping.Wrap,FontSize=state.FontSize,Foreground=Brush(state.TextColor),Margin=new Thickness(6)});
        }
        chatScroll?.ScrollToEnd();
    }
    async Task Speak(ChatEvent e,CancellationToken ct)
    {
        UserSettings? user=null;string text="",lang="ko";
        await Dispatcher.InvokeAsync(()=>
        {
            var u=ChatRules.User(state,e.UserKey,NeuralEngine.VoiceIds);
            user=new UserSettings{Voice=u.Voice,Volume=u.Volume,Muted=u.Muted,Speed=u.Speed,Pitch=u.Pitch};
            text=ChatRules.SpeechText(e.Text,state);lang=state.Language;
            currentUser=e.UserKey;currentMessage=e.Digest;currentUserVolume=u.Volume;currentUserMuted=u.Muted;RenderChat();
        });
        try
        {
            ct.ThrowIfCancellationRequested();if(user!.Muted||string.IsNullOrWhiteSpace(text))return;
            ISampleProvider samples;IDisposable? owner=null;
            if(user.Voice=="system")
            {
                var data=await Task.Run(()=>SystemSpeech(text,user.Speed,lang,ct),ct);
                var reader=new WaveFileReader(new MemoryStream(data));owner=reader;samples=reader.ToSampleProvider();
            }
            else
            {
                var generated=await Task.Run(()=>neural.Synthesize(text,user.Voice,lang,(float)user.Speed,ct),ct);
                samples=new ArraySamples(generated.Audio,generated.SampleRate);
            }
            if(Math.Abs(user.Pitch)>.01)samples=new SmbPitchShiftingSampleProvider(samples){PitchFactor=(float)Math.Pow(2,user.Pitch/12)};
            Task? playback=null;
            try
            {
                await Dispatcher.InvokeAsync(()=>{ct.ThrowIfCancellationRequested();audio.Route(audio.Voice,state.VoiceOutput);audio.UpdateGain(currentUserVolume,currentUserMuted);playback=audio.Voice.Set(samples,owner);owner=null;});
                using var reg=ct.Register(()=>audio.Voice.Stop());await playback!;
            }
            finally {owner?.Dispose();}
        }
        finally {await Dispatcher.InvokeAsync(()=>{currentUser=null;currentMessage=null;audio.UpdateGain();RenderChat();});}
    }
    static byte[] SystemSpeech(string text,double speed,string lang,CancellationToken ct)
    {
        using var synth=new SpeechSynthesizer();
        var voice=synth.GetInstalledVoices().FirstOrDefault(v=>v.Enabled&&v.VoiceInfo.Culture.TwoLetterISOLanguageName==lang);
        if(voice is null)throw new InvalidOperationException("선택 언어의 Windows 음성이 없습니다. Windows 언어 설정에서 음성을 추가하거나 로컬 모델을 설치하세요.");
        synth.SelectVoice(voice.VoiceInfo.Name);synth.Rate=(int)Math.Round((speed-1)*10);
        using var stream=new MemoryStream();synth.SetOutputToWaveStream(stream);
        var done=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        synth.SpeakCompleted+=(_,e)=>{if(e.Cancelled)done.TrySetCanceled(ct);else if(e.Error is not null)done.TrySetException(e.Error);else done.TrySetResult();};
        ct.ThrowIfCancellationRequested();
        synth.SpeakAsync(text);
        using var reg=ct.Register(synth.SpeakAsyncCancelAll);
        done.Task.GetAwaiter().GetResult();ct.ThrowIfCancellationRequested();
        synth.SetOutputToNull();return stream.ToArray();
    }
    void Tick()
    {
        audio.UpdateGain(currentUserVolume,currentUserMuted);
        youtube?.SetGain(ChatRules.Gain(state.Master,state.Music,100,state.MasterMuted||state.MusicMuted)*(state.Ducking&&audio.Voice.Active ? .25f : 1));
        float m=audio.Music.Peak,v=audio.Voice.Peak;
        foreach(var (key,value) in new[]{("Master",Math.Min(1,m+v)),("Music",m),("Voice",v)})
        {meters[key].Value=value;var peak=key=="Music"?audio.Music.HeldPeak:key=="Voice"?audio.Voice.HeldPeak:Math.Min(1,audio.Music.HeldPeak+audio.Voice.HeldPeak);peaks[key].Text=peak<.0001?"−∞":$"{20*Math.Log10(peak):0}";}
        if(musicReader is not null){try{time.Text=$"{musicReader.CurrentTime:mm\\:ss} / {musicReader.TotalTime:mm\\:ss}";}catch(ObjectDisposedException){}}
    }
    void AddMusic()
    {
        var picker=new Microsoft.Win32.OpenFileDialog{Filter="음악 파일|*.mp3;*.wav;*.flac",Multiselect=true};
        if(picker.ShowDialog(this)!=true)return;state.Playlist.AddRange(picker.FileNames);Save();if(trackIndex<0){trackIndex=0;StartTrack();}
    }
    void TogglePlay()
    {
        audio.Music.Blocked=false;
        if(youtubeActive&&youtube is not null){youtubePaused=!youtubePaused;youtube.Command(youtubePaused?"pauseVideo":"playVideo");playButton.Content=youtubePaused?"▶":"Ⅱ";return;}
        if(musicReader is null){if(state.Playlist.Count==0){AddMusic();return;}if(trackIndex<0)trackIndex=0;StartTrack();return;}
        audio.Music.Paused=!audio.Music.Paused;playButton.Content=audio.Music.Paused?"▶":"Ⅱ";
    }
    void Advance(int direction)
    {
        if(state.Playlist.Count==0)return;
        audio.Music.Blocked=false;
        trackIndex=state.Shuffle?Random.Shared.Next(state.Playlist.Count):(trackIndex+direction+state.Playlist.Count)%state.Playlist.Count;StartTrack();
    }
    void OpenYouTube()
    {
        var player=EnsureYouTubeWindow();
        if(!player.IsVisible)player.Show();
        if(player.WindowState==WindowState.Minimized)player.WindowState=WindowState.Normal;
        player.Activate();
        YouTubeOutputNotice();
    }
    void YouTubeOutputNotice()
    {
        if(state.MasterMuted||state.MusicMuted)Notice("YouTube 창을 열었습니다. Master / Music 음소거를 해제하면 소리가 납니다.");
        else if(state.Master<=0||state.Music<=0)Notice("YouTube 창을 열었습니다. Master / Music 볼륨이 0입니다. 슬라이더를 올려 주세요.");
        else if(state.MusicOutput.EndpointId is not null)Notice("YouTube는 Windows 기본/앱별 출력으로 재생합니다. Music Custom 설정은 로컬 음악에 적용됩니다.");
    }
    YouTubeWindow EnsureYouTubeWindow()
    {
        if(youtube is not null)return youtube;
        var player=new YouTubeWindow();youtube=player;
        player.Resources.Add(typeof(Button),MakeButtonStyle());
        player.Closed+=(_,_)=>{if(youtube==player){youtube=null;if(youtubeActive)playButton.Content="▶";youtubeActive=false;}};
        player.VideoRequested+=url=>{state.Playlist.Add(url);Save();trackIndex=state.Playlist.Count-1;StartTrack();};
        player.PreviousRequested+=()=>Advance(-1);player.NextRequested+=()=>Advance(1);
        player.Info+=info=>{if(youtubeActive&&youtube==player){title.Text=info.Title;time.Text=$"{TimeSpan.FromSeconds(info.Position):mm\\:ss} / {TimeSpan.FromSeconds(info.Duration):mm\\:ss}";}};
        player.PlaybackState+=playing=>
        {
            if(youtube!=player)return;
            if(playing)YouTubeOutputNotice();
            if(playing&&!youtubeActive)
            {
                ++trackEpoch;audio.Music.Stop();musicReader=null;youtubeActive=true;
                trackIndex=state.Playlist.FindIndex(x=>YouTubeWindow.VideoId(x)==player.CurrentVideoId);
            }
            if(youtubeActive){youtubePaused=!playing;playButton.Content=playing?"Ⅱ":"▶";}
        };
        player.Ended+=()=>{if(youtube!=player||!youtubeActive||closing)return;if(state.Repeat)StartTrack();else if(state.Shuffle||trackIndex+1<state.Playlist.Count)Advance(1);};
        player.Error+=message=>Notice(message);return player;
    }
    async void StartTrack()
    {
        var epoch=++trackEpoch;audio.Music.Stop();musicReader=null;youtubeActive=false;youtube?.Command("pauseVideo");
        if(trackIndex<0||trackIndex>=state.Playlist.Count)return;
        if(YouTubeWindow.VideoId(state.Playlist[trackIndex]) is string videoId)
        {
            var player=EnsureYouTubeWindow();youtubeActive=true;player.LoadVideo(videoId);OpenYouTube();
            title.Text="YouTube · 공식 재생 창";youtubePaused=true;playButton.Content="▶";return;
        }
        AudioFileReader? reader=null;
        try
        {
            audio.Route(audio.Music,state.MusicOutput);reader=new AudioFileReader(state.Playlist[trackIndex]);musicReader=reader;
            title.Text=Path.GetFileNameWithoutExtension(state.Playlist[trackIndex]);title.ToolTip=title.Text;playButton.Content="Ⅱ";
            var task=audio.Music.Set(reader,reader);reader=null;await task;
            if(epoch!=trackEpoch||closing)return;musicReader=null;
            if(state.Repeat)StartTrack();else if(state.Shuffle||trackIndex+1<state.Playlist.Count)Advance(1);else{playButton.Content="▶";time.Text="재생목록 끝";}
        }
        catch(OperationCanceledException){if(epoch==trackEpoch){musicReader=null;playButton.Content="▶";}}
        catch(Exception e){reader?.Dispose();musicReader=null;playButton.Content="▶";Notice("음악 재생 실패: "+e.Message);}
    }
    void OpenUser(ChatEvent e)
    {
        var u=ChatRules.User(state,e.UserKey,NeuralEngine.VoiceIds);
        var panel=new StackPanel{Width=220};panel.Children.Add(new TextBlock{Text=e.Nickname,FontWeight=FontWeights.SemiBold,Margin=new Thickness(2,0,0,5)});
        panel.Children.Add(new TextBlock{Text=e.UserId.StartsWith("account:")?"계정 ID로 설정 유지":e.UserId.StartsWith("session:")?"세션 ID · 재접속 시 달라질 수 있음":"닉네임 식별 · 동명이인 설정 공유 가능",FontSize=10,TextWrapping=TextWrapping.Wrap,Foreground=Brush("#77818C")});
        AddSlider(panel,"개인 볼륨",0,100,u.Volume,v=>{u.Volume=v;UpdateUser(e.UserKey,u);});
        AddCheck(panel,"음소거",u.Muted,v=>{u.Muted=v;if(v){queue.Cancel(e.UserKey);if(currentUser==e.UserKey)audio.Voice.Stop();}UpdateUser(e.UserKey,u);RenderChat();});
        string[] choices=["system",..NeuralEngine.VoiceIds];var combo=new ComboBox{ItemsSource=choices,SelectedItem=u.Voice,Margin=new Thickness(2,5,2,5)};
        combo.SelectionChanged+=(_,_)=>{u.Voice=combo.SelectedItem as string??"M1";Save();};panel.Children.Add(combo);
        panel.Children.Add(Button("음성 미리 듣기",()=>Preview(e.UserKey,e.Nickname,u,e)));
        panel.Children.Add(Button("자동 배정 복원",()=>{state.Users.Remove(e.UserKey);var assigned=ChatRules.User(state,e.UserKey,NeuralEngine.VoiceIds);assigned.Volume=u.Volume;assigned.Muted=u.Muted;combo.SelectedItem=assigned.Voice;u.Voice=assigned.Voice;state.Users[e.UserKey]=u;Save();}));
        var detail=new StackPanel();AddSlider(detail,"말하기 속도",.8,1.2,u.Speed,v=>{u.Speed=v;Save();});AddSlider(detail,"음높이 · 반음",-2,2,u.Pitch,v=>{u.Pitch=v;Save();});AddCheck(detail,"이 사용자의 채팅 표시 제외",u.Hidden,v=>{u.Hidden=v;Save();RenderChat();});panel.Children.Add(new Expander{Header="상세 설정",Content=detail});
        var popup=new Popup{Child=new Border{Background=Brush("#F0F2F4"),BorderBrush=Brush("#C9CED5"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(13),Padding=new Thickness(13),Child=panel},PlacementTarget=this,Placement=PlacementMode.MousePoint,StaysOpen=false,AllowsTransparency=true};
        popup.Opened+=(_,_)=>{var source=PresentationSource.FromVisual(panel) as System.Windows.Interop.HwndSource;if(source is not null)CaptureGuard.Protect(source.Handle);};popup.IsOpen=true;
    }
    void UpdateUser(string key,UserSettings u){if(currentUser==key){currentUserVolume=u.Volume;currentUserMuted=u.Muted;}Save();audio.UpdateGain(currentUserVolume,currentUserMuted);}
    void Preview(string key,string name,UserSettings u,ChatEvent? original=null)
    {
        if(u.Muted){Notice("미리 듣기 전에 사용자 음소거를 해제하세요.");return;}
        original??=messages.LastOrDefault(x=>x.Event.UserKey==key).Event;
        var sample=original??new ChatEvent("preview","",key.StartsWith("id:")?key[3..]:"",name,"",0,"");
        queue.Enqueue(sample with {MessageId="",Text="안녕하세요. 이 목소리로 채팅을 읽어 드릴게요.",Timestamp=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),EventId=Guid.NewGuid().ToString()});
    }
    static void AddCheck(Panel panel,string label,bool value,Action<bool> change)
    {var c=new CheckBox{Content=label,IsChecked=value,Margin=new Thickness(3,5,3,5)};c.Click+=(_,_)=>change(c.IsChecked==true);panel.Children.Add(c);}
    static void AddSlider(Panel panel,string label,double min,double max,double value,Action<double> change)
    {
        var text=new TextBlock{Text=$"{label} · {value:0.##}",Margin=new Thickness(3,5,3,0),FontSize=11};panel.Children.Add(text);
        var slider=new Slider{Minimum=min,Maximum=max,Value=value,Margin=new Thickness(4,3,4,4)};slider.ValueChanged+=(_,_)=>{text.Text=$"{label} · {slider.Value:0.##}";change(slider.Value);};panel.Children.Add(slider);
    }
    void OpenSettings()
    {
        if(settingsWindow is not null){settingsWindow.Activate();return;}
        var panel=new StackPanel{Margin=new Thickness(20)};
        void Heading(string text)=>panel.Children.Add(new TextBlock{Text=text,FontSize=15,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,16,0,6)});
        void Note(string text)=>panel.Children.Add(new TextBlock{Text=text,FontSize=11,TextWrapping=TextWrapping.Wrap,Foreground=Brush("#76808B"),Margin=new Thickness(2,4,2,6)});
        void Changed(){Save();RenderChat();}
        Heading("EKKK Mini Mixer · "+AppBuild.Label);Note("무료 · 내 PC에서 처리 · 기본은 로컬 청취\n믹서 창 또는 별도 공유용 채팅 창을 공유 대상으로 선택할 수 있습니다.");
        Heading("Voice / Music 독립 출력");
        var devicePanel=new StackPanel();panel.Children.Add(devicePanel);
        void DeviceControls()
        {
            devicePanel.Children.Clear();List<DeviceChoice> choices;
            try{choices=audio.ListDevices();}catch(Exception e){Notice(e.Message);return;}
            foreach(var (label,bus,output) in new[]{("Voice OUTPUT",audio.Voice,state.VoiceOutput),("Music OUTPUT",audio.Music,state.MusicOutput)})
            {
                var list=new List<DeviceChoice>(choices);if(output.EndpointId is not null&&!list.Any(x=>x.Id==output.EndpointId))list.Add(new(output.EndpointId,"Custom · 연결 끊긴 장치"));
                devicePanel.Children.Add(new TextBlock{Text=label,Margin=new Thickness(3,6,0,3)});
                var combo=new ComboBox{ItemsSource=list,SelectedItem=list.FirstOrDefault(x=>x.Id==output.EndpointId),Margin=new Thickness(2,3,2,3)};
                combo.SelectionChanged+=(_,_)=>{if(combo.SelectedItem is DeviceChoice choice){if(bus==audio.Voice)queue.Cancel();audio.Change(bus,output,choice.Id);if(bus==audio.Music&&youtube is not null)YouTubeOutputNotice();Save();}};devicePanel.Children.Add(combo);
                devicePanel.Children.Add(Button(label+" 테스트",()=>{try{if(bus==audio.Voice)queue.Cancel();audio.UpdateGain();audio.Test(bus,output);}catch(Exception e){Notice(e.Message);}}));
            }
        }
        DeviceControls();panel.Children.Add(Button("장치 목록 새로고침",DeviceControls));
        panel.Children.Add(Button("Music만 Default 복원",()=>{audio.Change(audio.Music,state.MusicOutput,null);Save();DeviceControls();}));
        panel.Children.Add(Button("두 채널 Default 복원",()=>{queue.Cancel();audio.Change(audio.Voice,state.VoiceOutput,null);audio.Change(audio.Music,state.MusicOutput,null);Save();DeviceControls();}));
        Note("Default는 현재 Windows 기본 멀티미디어 장치를 따릅니다. Custom은 endpoint ID로 저장됩니다. 로컬 음악의 장치가 끊기면 재연결 후 재생/테스트를 누르세요. YouTube는 Windows 기본/앱별 출력을 따르며, Music Custom을 선택해도 플레이어는 닫히지 않습니다. VoiceMeeter는 선택 사항입니다.");
        AddCheck(panel,"음악 덕킹 (TTS 재생 중)",state.Ducking,v=>{state.Ducking=v;Save();});AddCheck(panel,"합산 출력 리미터",state.Limiter,v=>{state.Limiter=v;Save();});
        var rates=new ComboBox{ItemsSource=new[]{44100,48000},SelectedItem=state.SampleRate};rates.SelectionChanged+=(_,_)=>{state.SampleRate=(int)rates.SelectedItem;Save();Notice("샘플레이트는 앱을 다시 실행하면 적용됩니다.");};panel.Children.Add(rates);
        Heading("무료 로컬 사람 음성");Note(neural.Installed?"Supertonic 3 설치됨 · 남성 5 / 여성 5\n10개 음성 프로필이며 별개의 학습 모델 10개를 뜻하지 않습니다.":"최초 1회 약 401MB 모델 다운로드. 이후 오프라인 실행.\nCPU 전용 · GPU 가속 미지원 · 목표 20종 중 10종 제공.");
        var install=Button("무료 음성 모델 설치 / 검사",null);install.Click+=async(_,_)=>
        {
            var license=Path.Combine(AppContext.BaseDirectory,"licenses","Supertonic-model-OpenRAIL-M.txt");
            OpenFile(license);
            if(MessageBox.Show(settingsWindow,"모델은 무료 OpenRAIL-M 라이선스입니다. 열린 라이선스의 사용 조건에 동의하면 설치합니다. 약 401MB를 다운로드하며 결제·API 키는 필요 없습니다.","무료 모델 설치",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
            install.IsEnabled=false;
            try{await ModelInstaller.Install(Path.Combine(store.DirectoryPath,"models"),m=>Dispatcher.Invoke(()=>{install.Content=m;Notice(m);}),lifetime.Token);install.Content="설치 완료 · 음성 10종";}
            catch(Exception e){Notice("모델 설치 실패: "+e.Message);install.Content="다시 설치 / 검사";}
            finally{install.IsEnabled=true;}
        };panel.Children.Add(install);
        panel.Children.Add(Button("기본 음성 미리 듣기",()=>{var u=ChatRules.User(state,"id:preview",NeuralEngine.VoiceIds);Preview("id:preview","미리 듣기",u);}));
        var languages=new ComboBox{ItemsSource=new[]{"ko","en","ja"},SelectedItem=state.Language};languages.SelectionChanged+=(_,_)=>{state.Language=languages.SelectedItem.ToString()!;Save();};panel.Children.Add(languages);Note("ko: 한국어 / en: 영어 / ja: 일본어. 언어 자동 감지는 제공하지 않습니다.");
        AddCheck(panel,"본인 채팅 읽기",state.ReadOwn,v=>{state.ReadOwn=v;Save();});AddCheck(panel,"URL 읽기",state.ReadUrls,v=>{state.ReadUrls=v;Save();});AddCheck(panel,"특수문자 읽기",state.ReadSymbols,v=>{state.ReadSymbols=v;Save();});AddCheck(panel,"이모티콘 읽기",state.ReadEmoji,v=>{state.ReadEmoji=v;Save();});
        AddSlider(panel,"음성 대기열 최대 개수",1,100,state.QueueLimit,v=>{state.QueueLimit=(int)v;Save();});AddSlider(panel,"최대 대기 시간 (초)",3,120,state.MaxWaitSeconds,v=>{state.MaxWaitSeconds=(int)v;Save();});
        Heading("확장 프로그램 연결");var copyKey=Button("로컬 연결 키 복사",null);copyKey.Click+=async(_,_)=>{copyKey.IsEnabled=false;try{await CopyConnectionKey();}finally{copyKey.IsEnabled=true;}};panel.Children.Add(copyKey);
        panel.Children.Add(Button("연결 키 보기 / 직접 선택",ShowConnectionKey));
        panel.Children.Add(Button("연결 키 재발급",()=>{state.Token=Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));if(connectionKeyBox is not null)connectionKeyBox.Text=state.Token;Save();Notice("기존 확장 연결 키가 만료됐습니다.");}));
        panel.Children.Add(Button("EKKK 라운지 열기",()=>OpenFile("https://ekkk.app/lounge/")));panel.Children.Add(Button("독립 채팅 테스트 페이지",()=>OpenFile("http://127.0.0.1:18764/fixture")));
        Note("확장 관리 → 개발자 모드 → extension 폴더 로드 → 라운지 탭에서 확장 열기 → 키 입력 → 현재 탭 연결. 브라우저 재시작 후 탭을 다시 연결하세요.");
        Heading("음악과 재생목록");panel.Children.Add(Button("MP3 / WAV / FLAC 추가",AddMusic));
        AddCheck(panel,"현재 곡 반복",state.Repeat,v=>{state.Repeat=v;Save();});AddCheck(panel,"셔플",state.Shuffle,v=>{state.Shuffle=v;Save();});
        var playlist=new ListBox{ItemsSource=state.Playlist.Select(Path.GetFileName).ToList(),MaxHeight=150,Margin=new Thickness(2,5,2,5)};
        playlist.MouseDoubleClick+=(_,_)=>{if(playlist.SelectedIndex>=0){trackIndex=playlist.SelectedIndex;StartTrack();}};panel.Children.Add(playlist);
        panel.Children.Add(Button("선택 곡 제거",()=>{if(playlist.SelectedIndex>=0){audio.Music.Stop();youtube?.Close();youtube=null;musicReader=null;state.Playlist.RemoveAt(playlist.SelectedIndex);trackIndex=-1;playlist.ItemsSource=state.Playlist.Select(Path.GetFileName).ToList();Save();}}));
        panel.Children.Add(Button("재생목록 저장 (.m3u8)",()=>{var dialog=new Microsoft.Win32.SaveFileDialog{Filter="재생목록|*.m3u8",FileName="EKKK.m3u8"};if(dialog.ShowDialog(settingsWindow)==true)File.WriteAllLines(dialog.FileName,new[]{"#EXTM3U"}.Concat(state.Playlist));}));
        panel.Children.Add(Button("재생목록 불러오기",()=>{var dialog=new Microsoft.Win32.OpenFileDialog{Filter="재생목록|*.m3u;*.m3u8"};if(dialog.ShowDialog(settingsWindow)!=true)return;var dir=Path.GetDirectoryName(dialog.FileName)!;state.Playlist.AddRange(File.ReadLines(dialog.FileName).Where(l=>!string.IsNullOrWhiteSpace(l)&&!l.StartsWith('#')).Select(l=>Path.GetFullPath(Path.Combine(dir,l))).Where(l=>new[]{".mp3",".wav",".flac"}.Contains(Path.GetExtension(l).ToLowerInvariant())));Save();playlist.ItemsSource=state.Playlist.Select(Path.GetFileName).ToList();}));
        var seek=new Slider{Minimum=0,Maximum=100,ToolTip="곡 위치 (%)"};seek.PreviewMouseUp+=(_,_)=>{if(youtubeActive&&youtube is not null){youtube.SeekPercent(seek.Value);return;}if(musicReader is not null)try{musicReader.CurrentTime=TimeSpan.FromTicks((long)(musicReader.TotalTime.Ticks*seek.Value/100));}catch(Exception e){Notice(e.Message);}};panel.Children.Add(new TextBlock{Text="재생 위치"});panel.Children.Add(seek);
        Heading("YouTube · 정상 브라우저 재생");panel.Children.Add(Button("별도 YouTube 플레이어 열기",OpenYouTube));
        var url=new TextBox{Margin=new Thickness(2),ToolTip="YouTube URL"};panel.Children.Add(url);
        panel.Children.Add(Button("YouTube 재생목록에 추가 / 재생",()=>
        {
            if(!Uri.TryCreate(url.Text.Trim(),UriKind.Absolute,out var u)||YouTubeWindow.VideoId(u.AbsoluteUri) is null){Notice("유효한 YouTube 영상 주소를 입력하세요. (watch / youtu.be / shorts)");return;}state.Playlist.Add(u.AbsoluteUri);Save();trackIndex=state.Playlist.Count-1;StartTrack();
        }));
        Note("별도 영상 창의 공식 IFrame Player API로 재생/일시정지·이전/다음·볼륨·위치를 제어합니다. 최초 재생은 영상 창에서 눌러야 할 수 있습니다. WebView2 런타임이 필요합니다. 임베드 제한·광고·네트워크 정책에 따라 재생이 거부될 수 있으며 Windows 실제 재생은 미검증입니다. YouTube 출력은 Windows 기본/앱별 설정을 따릅니다. Music Custom은 로컬 음악에 적용되며 YouTube 재생을 막지 않습니다. 플레이어의 Windows 출력 설정 버튼으로 앱별 장치를 선택할 수 있습니다. YouTube PCM 레벨 미터·광고 건너뛰기·오디오 추출은 제공하지 않습니다.");
        panel.Children.Add(Button("외부 브라우저에서 YouTube 열기",()=>{if(YouTubeWindow.VideoId(url.Text.Trim()) is not null)OpenFile(url.Text.Trim());else Notice("유효한 YouTube 영상 주소를 입력하세요.");}));
        Heading("실시간 채팅 / 공유 화면");AddCheck(panel,"채팅 표시",state.ShowChat,v=>{state.ShowChat=v;Changed();});AddCheck(panel,"음성 아이콘",state.ShowIcons,v=>{state.ShowIcons=v;Changed();});
        AddSlider(panel,"최근 표시 줄 수",1,30,state.Lines,v=>{state.Lines=(int)v;PruneChat();Changed();});AddSlider(panel,"표시 유지 시간 (초)",3,300,state.RetentionSeconds,v=>{state.RetentionSeconds=(int)v;Changed();});AddSlider(panel,"글자 크기",9,24,state.FontSize,v=>{state.FontSize=v;Changed();});AddSlider(panel,"채팅 배경 불투명도",0,1,state.ChatOpacity,v=>{state.ChatOpacity=v;Changed();});
        foreach(var (label,get,set) in new (string,Func<string>,Action<string>)[]{("글자 색상",()=>state.TextColor,v=>state.TextColor=v),("닉네임 색상",()=>state.NameColor,v=>state.NameColor=v)})
        {panel.Children.Add(new TextBlock{Text=label});var box=new TextBox{Text=get()};box.TextChanged+=(_,_)=>{if(Regex.IsMatch(box.Text,"^#[0-9A-Fa-f]{6}$")){set(box.Text);Changed();}};panel.Children.Add(box);}
        AddCheck(panel,"공유 창에 닉네임 공개",state.ShareNames,v=>{state.ShareNames=v;Changed();});AddCheck(panel,"공유 창에 채팅 내용 공개",state.ShareText,v=>{state.ShareText=v;Changed();});panel.Children.Add(Button("채팅 전용 창 열기 / 닫기",ToggleShare));
        Note("공유 창에는 설정 팝업이 없습니다. 기본은 둘 다 비공개입니다. 일반 창 공유는 투명 배경과 음악만 전달하는 것을 보장하지 않습니다. 이 앱은 외부 송출을 자동 시작하지 않습니다.");
        panel.Children.Add(Button("음악만 공유 · 연결 안내",()=>MessageBox.Show(settingsWindow,"1. Music Custom을 송출에 사용할 가상 장치로 선택합니다.\n2. Voice는 로컬 헤드폰 등 별도 경로로 둡니다.\n3. 라운지에서 해당 장치를 오디오 입력으로 직접 선택합니다.\n4. 화면 공유 오디오와 가상 장치 송출 중 한 경로만 사용합니다.\n5. 상대방에게 TTS 미수신·음악 단일 수신을 확인받습니다.\n\n같은 Default 장치를 캡처하면 TTS와 다른 PC 소리도 전달될 수 있습니다. 수신 오디오를 송출 입력에 되돌리지 마세요. 외부 피드백 자동 검출 및 상대방 수신 검증은 제공하지 않습니다.","음악만 공유 · 사용자 직접 구성")));
        Heading("창 / 투명도");Note("투명도는 기본 믹서 상단 EKKK mini mixer 옆 슬라이더에서 바로 조절합니다.");
        Note("전체 창에 적용합니다. 100%에서도 창과 음악 재생은 유지하고 UI만 완전히 투명하게 만듭니다. 클릭을 가로막지 않으며 트레이 또는 복원 단축키로 다시 표시합니다.");
        AddCheck(panel,"믹서 창을 화면공유 목록에 표시",state.AllowMixerCapture,v=>{state.AllowMixerCapture=v;NativeWindow.CaptureAllowed(this,v);Save();});
        Note("작업표시줄의 EKKK Mini Mixer 창을 공유 대상으로 선택한 뒤 투명도를 조절하세요. 공유 도구의 투명 배경 처리와 앱 오디오 포함 범위는 도구마다 다릅니다. 음악만 송출하려면 출력 경로 분리를 확인하세요. 설정창과 연결 키 창은 계속 캡처 제외를 요청합니다.");
        AddCheck(panel,"항상 위",state.Topmost,v=>{state.Topmost=v;Topmost=v;Save();});AddCheck(panel,"클릭 통과",clickThrough,v=>{clickThrough=v;NativeWindow.ClickThrough(this,v||state.Transparency>=100);});
        var hotkey=new ComboBox{ItemsSource=Enumerable.Range('A',26).Select(i=>((char)i).ToString()).ToArray(),SelectedItem=((char)state.HotkeyKey).ToString()};hotkey.SelectionChanged+=(_,_)=>{state.HotkeyKey=hotkey.SelectedItem.ToString()![0];if(!NativeWindow.Hotkey(this,state.HotkeyKey,Restore))Notice("단축키 등록 실패 · 트레이를 사용하세요.");Save();};panel.Children.Add(new TextBlock{Text="복원 단축키: Ctrl + Shift + 선택 문자"});panel.Children.Add(hotkey);
        bool startup=false;using(var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))startup=key?.GetValue("EkkkMiniMixer") is not null;
        AddCheck(panel,"Windows 로그인 시 실행",startup,v=>{using var key=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");if(v)key.SetValue("EkkkMiniMixer","\""+Environment.ProcessPath+"\"");else key.DeleteValue("EkkkMiniMixer",false);});
        panel.Children.Add(Button("믹서만 완전 투명 · 재생 유지",()=>SetTransparency(100)));panel.Children.Add(Button("설정 폴더 열기",()=>OpenFile(store.DirectoryPath)));
        panel.Children.Add(Button("설정 초기화 후 종료",()=>{if(MessageBox.Show(settingsWindow,"사용자 설정·재생목록·연결 키를 초기화하고 종료합니다. 음성 모델은 보존합니다.","초기화",MessageBoxButton.OKCancel)==MessageBoxResult.OK){queue.Cancel();saveTimer.Stop();store.Save(new Settings());CloseApp(false);}}));
        panel.Children.Add(Button("앱 종료",CloseApp));
        settingsWindow=new Window{Title="EKKK Mini Mixer · 설정 v1.0.0",Icon=AppIcons.Window,Width=460,Height=720,MinWidth=390,MinHeight=400,Background=Brush("#F4F5F7"),Foreground=Foreground,FontFamily=FontFamily,Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},Owner=this};settingsWindow.Resources.Add(typeof(Button),MakeButtonStyle());
        settingsWindow.Resources.Add(typeof(Slider),MakeSliderStyle());
        settingsWindow.SourceInitialized+=(_,_)=>NativeWindow.Protect(settingsWindow);settingsWindow.Closed+=(_,_)=>settingsWindow=null;settingsWindow.Show();
    }
    void ToggleShare()
    {
        if(share is not null){share.Close();return;}
        shareChat=new StackPanel();share=new Window{Title="EKKK · 공유용 채팅",Icon=AppIcons.Window,Width=310,Height=260,MinWidth=180,Background=Brush("#F0F2F4"),Topmost=true,Content=new ScrollViewer{Content=shareChat},FontFamily=FontFamily};share.Closed+=(_,_)=>{share=null;shareChat=null;};RenderChat();share.Show();
    }
    static void OpenFile(string target){try{Process.Start(new ProcessStartInfo(target){UseShellExecute=true});}catch(Exception e){MessageBox.Show(e.Message,"열기 실패");}}
    void CloseApp()=>CloseApp(true);
    async void CloseApp(bool save)
    {
        if(closing)return;closing=true;meterTimer.Stop();refreshTimer.Stop();saveTimer.Stop();lifetime.Cancel();
        try{if(save)store.Save(state);NativeWindow.Clear(this);tray.Visible=false;tray.Dispose();trayIcon.Dispose();connectionKeyWindow?.Close();youtube?.Close();share?.Close();settingsWindow?.Close();Hide();audio.Voice.Stop();audio.Music.Stop();await queue.DisposeAsync();await bridge.DisposeAsync();neural.Dispose();audio.Dispose();}
        finally{lifetime.Dispose();Application.Current.Shutdown();}
    }
}
static class CaptureGuard
{
    [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool SetWindowDisplayAffinity(IntPtr hwnd,uint affinity);
    public static void Protect(IntPtr hwnd)=>SetWindowDisplayAffinity(hwnd,0x11);
}
