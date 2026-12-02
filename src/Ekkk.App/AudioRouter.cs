using Ekkk.Core;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace Ekkk.App;

public sealed record DeviceChoice(string? Id,string Name) { public override string ToString()=>Name; }

// Each physical endpoint gets ONE WASAPI session and a stereo summing mixer.
// Voice and music targeting different IDs get independent sessions.
public sealed class AudioRouter : IDisposable
{
    readonly MMDeviceEnumerator devices=new();
    readonly Dictionary<string,Session> sessions=new();
    readonly Settings settings;
    public Bus Music { get; }
    public Bus Voice { get; }
    public event Action<string>? Warning;
    public AudioRouter(Settings settings)
    {
        this.settings=settings;
        Music=new Bus(settings.SampleRate);Voice=new Bus(settings.SampleRate);
        Music.Failed+=m=>Warning?.Invoke("Music: "+m);Voice.Failed+=m=>Warning?.Invoke("Voice: "+m);
    }
    public List<DeviceChoice> ListDevices()
    {
        string name="Default · 기본 장치 없음";
        try{using var current=devices.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia);name="Default · "+current.FriendlyName+" · 연결됨";}catch{ }
        var list=new List<DeviceChoice>{new(null,name)};
        foreach(var device in devices.EnumerateAudioEndPoints(DataFlow.Render,DeviceState.Active))
            using(device)list.Add(new(device.ID,"Custom · "+device.FriendlyName+" · 연결됨"));
        return list;
    }
    string Resolve(OutputSettings output)
    {
        if(output.EndpointId is not null)return output.EndpointId;
        using var device=devices.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia);return device.ID;
    }
    public void Route(Bus bus,OutputSettings output)
    {
        try { RouteCore(bus,output); }
        catch { if(output.EndpointId is not null)bus.Blocked=true;throw; }
    }
    void RouteCore(Bus bus,OutputSettings output)
    {
        if(bus.Blocked)throw new InvalidOperationException("출력이 안전 중지 상태입니다. 장치를 다시 연결한 뒤 설정의 출력 테스트로 재개하세요.");
        var id=Resolve(output);
        if(bus.Endpoint==id&&sessions.ContainsKey(id))return;
        foreach(var s in sessions.Values)s.Mixer.RemoveMixerInput(bus);
        bus.Endpoint=null;
        if(!sessions.TryGetValue(id,out var session))
        {
            using var device=devices.GetDevice(id);
            if(device.State!=DeviceState.Active)throw new InvalidOperationException("출력 장치 연결 끊김. 다른 장치로 자동 전환하지 않습니다.");
            session=new Session(device,settings.SampleRate,()=>settings.Limiter);
            sessions[id]=session;
        }
        session.Mixer.AddMixerInput(bus);bus.Endpoint=id;
        foreach(var key in sessions.Where(s=>!s.Value.Mixer.MixerInputs.Any()).Select(s=>s.Key).ToArray()){sessions[key].Dispose();sessions.Remove(key);}
    }
    public void Refresh()
    {
        foreach(var (bus,output) in new[]{(Music,settings.MusicOutput),(Voice,settings.VoiceOutput)})
        {
            if(bus.Endpoint is null)continue;
            try
            {
                using var d=devices.GetDevice(bus.Endpoint);
                if(d.State!=DeviceState.Active)throw new InvalidOperationException("장치 연결이 끊어졌습니다. 연결 후 재생을 눌러 주세요.");
                if(output.EndpointId is null && Resolve(output)!=bus.Endpoint)Route(bus,output);
                if(sessions.TryGetValue(bus.Endpoint!,out var session)&&session.Error is not null)throw new InvalidOperationException(session.Error);
            }
            catch(Exception e)
            {
                bus.Stop();bus.Blocked=true;foreach(var s in sessions.Values)s.Mixer.RemoveMixerInput(bus);bus.Endpoint=null;
                Warning?.Invoke((bus==Music?"Music: ":"Voice: ")+e.Message);
            }
        }
        foreach(var key in sessions.Where(s=>!s.Value.Mixer.MixerInputs.Any()).Select(s=>s.Key).ToArray()){sessions[key].Dispose();sessions.Remove(key);}
    }
    public void Change(Bus bus,OutputSettings output,string? id) { bus.Stop();bus.Blocked=false;output.EndpointId=id;try{Route(bus,output);}catch(Exception e){Warning?.Invoke(e.Message);} }
    public void UpdateGain(double userVolume=100,bool userMuted=false)
    {
        Music.Gain=ChatRules.Gain(settings.Master,settings.Music,100,settings.MasterMuted||settings.MusicMuted)*(settings.Ducking&&Voice.Active ? .25f : 1);
        Voice.Gain=ChatRules.Gain(settings.Master,settings.Voice,userVolume,settings.MasterMuted||settings.VoiceMuted||userMuted);
    }
    public void Test(Bus bus,OutputSettings output)
    {
        bus.Blocked=false;Route(bus,output);
        var samples=Enumerable.Range(0,settings.SampleRate/3).Select(i=>(float)(.15*Math.Sin(2*Math.PI*440*i/settings.SampleRate)*Math.Min(1,i/200.0)*Math.Min(1,(settings.SampleRate/3-i)/200.0))).ToArray();
        bus.Set(new MonoToStereoSampleProvider(new ArraySamples(samples,settings.SampleRate)));
    }
    public void Dispose(){Music.Stop();Voice.Stop();foreach(var s in sessions.Values)s.Dispose();sessions.Clear();devices.Dispose();}
    sealed class Session : IDisposable
    {
        public MixingSampleProvider Mixer { get; }
        readonly WasapiOut output;
        public string? Error;
        public Session(MMDevice d,int rate,Func<bool> limiter)
        {
            Mixer=new MixingSampleProvider(WaveFormat.CreateIeeeFloatWaveFormat(rate,2)){ReadFully=true};
            output=new WasapiOut(d,AudioClientShareMode.Shared,true,60);
            output.PlaybackStopped+=(_,e)=>{if(e.Exception is not null)Error=e.Exception.Message;};
            output.Init(new OutputGuard(Mixer,limiter).ToWaveProvider());output.Play();
        }
        public void Dispose(){output.Stop();output.Dispose();}
    }
}

public sealed class Bus(int rate) : ISampleProvider
{
    readonly object gate=new();
    ISampleProvider? input;
    IDisposable? owner;
    TaskCompletionSource? completion;
    float gain;
    public float Gain;
    public float Peak { get; private set; }
    public float HeldPeak { get; private set; }
    public bool Paused;
    public bool Blocked;
    public string? Endpoint;
    public bool Active { get {lock(gate)return input is not null&&!Paused;} }
    public event Action<string>? Failed;
    public WaveFormat WaveFormat { get; }=WaveFormat.CreateIeeeFloatWaveFormat(rate,2);
    public Task Set(ISampleProvider source,IDisposable? lifetime=null)
    {
        lock(gate)
        {
            Stop();
            if(source.WaveFormat.Channels==1)source=new MonoToStereoSampleProvider(source);
            if(source.WaveFormat.Channels!=2)throw new NotSupportedException("모노 또는 스테레오 음원만 지원합니다.");
            if(source.WaveFormat.SampleRate!=rate)source=new WdlResamplingSampleProvider(source,rate);
            input=source;owner=lifetime;Paused=false;gain=0;
            completion=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);return completion.Task;
        }
    }
    public void Stop()
    {
        lock(gate){input=null;owner?.Dispose();owner=null;completion?.TrySetCanceled();completion=null;Peak=0;Paused=false;}
    }
    public int Read(float[] buffer,int offset,int count)
    {
        lock(gate)
        {
            Array.Clear(buffer,offset,count);Peak=0;
            if(input is null||Paused)return count;
            int read;
            try{read=input.Read(buffer,offset,count);}catch(Exception e){Stop();Failed?.Invoke(e.Message);return count;}
            if(read==0){input=null;owner?.Dispose();owner=null;completion?.TrySetResult();completion=null;return count;}
            var step=1f/(rate*.02f);
            for(int i=offset;i<offset+read;i++)
            {
                if((i-offset)%2==0)gain+=Math.Clamp(Gain-gain,-step,step);
                if(!float.IsFinite(buffer[i]))buffer[i]=0;
                buffer[i]*=gain;Peak=Math.Max(Peak,Math.Abs(buffer[i]));
            }
            HeldPeak=Math.Max(Peak,HeldPeak*.997f);return count;
        }
    }
}
public sealed class ArraySamples(float[] data,int sampleRate) : ISampleProvider
{
    int position;
    public WaveFormat WaveFormat { get; }=WaveFormat.CreateIeeeFloatWaveFormat(sampleRate,1);
    public int Read(float[] buffer,int offset,int count){var n=Math.Min(count,data.Length-position);Array.Copy(data,position,buffer,offset,n);position+=n;return n;}
}
sealed class OutputGuard(ISampleProvider source,Func<bool> limiter) : ISampleProvider
{
    public WaveFormat WaveFormat=>source.WaveFormat;
    public int Read(float[] buffer,int offset,int count)
    {
        var n=source.Read(buffer,offset,count);var soft=limiter();
        for(int i=offset;i<offset+n;i++)
        {var x=buffer[i];if(!float.IsFinite(x))x=0;buffer[i]=soft?(float)(.98*Math.Tanh(x/.98)):Math.Clamp(x,-.98f,.98f);}
        return n;
    }
}
