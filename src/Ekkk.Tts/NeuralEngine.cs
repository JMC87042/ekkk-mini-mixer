namespace Ekkk.Tts;

public sealed class NeuralEngine(string modelDirectory) : IDisposable
{
    readonly object gate=new();
    DateTime lastUsed=DateTime.UtcNow;
    Supertonic.TextToSpeech? engine;
    readonly Dictionary<string,Supertonic.Style> styles=new();
    public static readonly string[] VoiceIds=["M1","M2","M3","M4","M5","F1","F2","F3","F4","F5"];
    public IReadOnlyList<string> AvailableVoices => VoiceIds.Where(v=>File.Exists(Path.Combine(modelDirectory,"voice_styles",v+".json"))).ToArray();
    public bool Installed => File.Exists(Path.Combine(modelDirectory,"verified.json"));
    public (float[] Audio,int SampleRate) Synthesize(string text,string voice,string language,float speed,CancellationToken ct)
    {
        lock(gate) {
        lastUsed=DateTime.UtcNow;
        if(!Installed)throw new InvalidOperationException("설정에서 무료 음성 모델을 먼저 설치하세요. Windows 기본 TTS도 선택할 수 있습니다.");
        ct.ThrowIfCancellationRequested();
        engine ??= Supertonic.Helper.LoadTextToSpeech(Path.Combine(modelDirectory,"onnx"));
        engine.Cancellation=ct;
        if(!VoiceIds.Contains(voice))voice="M1";
        if(!styles.TryGetValue(voice,out var style))styles[voice]=style=Supertonic.Helper.LoadVoiceStyle([Path.Combine(modelDirectory,"voice_styles",voice+".json")]);
        var (wav,dur)=engine.Call(text,language,style,5,Math.Clamp(speed,.8f,1.2f));
        ct.ThrowIfCancellationRequested();
        var n=Math.Min(wav.Length,(int)(dur[0]*engine.SampleRate));
        var audio=wav.AsSpan(0,n).ToArray();
        // Modest peak normalization with at most 3x boost; no persistent audio or chat cache.
        float peak=audio.Length==0?0:audio.Max(x=>Math.Abs(x));
        var gain=peak>0?Math.Min(3,.85f/peak):1;
        for(int i=0;i<audio.Length;i++)audio[i]*=gain;
        lastUsed=DateTime.UtcNow;
        return(audio,engine.SampleRate);
        }
    }
    public void UnloadIfIdle(TimeSpan idle) { lock(gate) { if(DateTime.UtcNow-lastUsed>idle)Dispose(); } }
    public void Dispose() { lock(gate) { engine?.Dispose();engine=null;styles.Clear(); } }
}
