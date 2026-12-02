using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Ekkk.Core;

public sealed class UserSettings
{
    public string Voice { get; set; } = "";
    public double Volume { get; set; } = 80;
    public bool Muted { get; set; }
    public bool Hidden { get; set; }
    public double Speed { get; set; } = 1;
    public double Pitch { get; set; } = 0;
}
public sealed class OutputSettings
{
    public string? EndpointId { get; set; } // null means follow the multimedia default, independently per channel.
}
public sealed class Settings
{
    public double Master { get; set; } = 80;
    public double Music { get; set; } = 60;
    public double Voice { get; set; } = 80;
    public bool MasterMuted { get; set; }
    public bool MusicMuted { get; set; }
    public bool VoiceMuted { get; set; }
    public OutputSettings MusicOutput { get; set; } = new();
    public OutputSettings VoiceOutput { get; set; } = new();
    public Dictionary<string, UserSettings> Users { get; set; } = new();
    public List<string> Playlist { get; set; } = new();
    public Dictionary<string, long> Seen { get; set; } = new(); // SHA256 keys only; no chat text.
    public string Token { get; set; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    public double Transparency { get; set; }
    public double Left { get; set; } = 80;
    public double Top { get; set; } = 80;
    public bool Topmost { get; set; } = true;
    public bool AllowMixerCapture { get; set; } = true;
    public bool Ducking { get; set; }
    public bool Limiter { get; set; } = true;
    public bool Repeat { get; set; }
    public bool Shuffle { get; set; }
    public bool ReadOwn { get; set; }
    public bool ReadUrls { get; set; }
    public bool ReadSymbols { get; set; }
    public bool ReadEmoji { get; set; }
    public bool ShowChat { get; set; } = true;
    public bool ShowIcons { get; set; } = true;
    public bool ShareNames { get; set; } // explicitly opt in
    public bool ShareText { get; set; }
    public int Lines { get; set; } = 5;
    public int RetentionSeconds { get; set; } = 15;
    public int QueueLimit { get; set; } = 30;
    public int MaxWaitSeconds { get; set; } = 30;
    public int SampleRate { get; set; } = 48000;
    public int HotkeyKey { get; set; } = 0x4D;
    public double FontSize { get; set; } = 12;
    public string TextColor { get; set; } = "#353B43";
    public string NameColor { get; set; } = "#626F7D";
    public double ChatOpacity { get; set; } = .6;
    public string Language { get; set; } = "ko";
    public void Normalize()
    {
        static double Clamp(double x, double min, double max, double fallback) => double.IsFinite(x) ? Math.Clamp(x,min,max) : fallback;
        Master=Clamp(Master,0,100,80); Music=Clamp(Music,0,100,60); Voice=Clamp(Voice,0,100,80);
        Transparency=Clamp(Transparency,0,100,0); Left=Clamp(Left,-10000,10000,80); Top=Clamp(Top,-10000,10000,80);
        Lines=Math.Clamp(Lines,1,30); RetentionSeconds=Math.Clamp(RetentionSeconds,3,300);
        QueueLimit=Math.Clamp(QueueLimit,1,100); MaxWaitSeconds=Math.Clamp(MaxWaitSeconds,3,120);
        FontSize=Clamp(FontSize,9,24,12); ChatOpacity=Clamp(ChatOpacity,0,1,.6);
        if (SampleRate is not (44100 or 48000)) SampleRate=48000;
        if (Language is not ("ko" or "en" or "ja")) Language="ko";
        if (HotkeyKey < 0x41 || HotkeyKey > 0x5A) HotkeyKey=0x4D;
        Users ??= new(); Seen ??= new(); Playlist ??= new(); MusicOutput ??= new(); VoiceOutput ??= new();
        if (Token is null || !Regex.IsMatch(Token,"^[A-F0-9]{64}$")) Token=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        foreach(var u in Users.Values) { u.Volume=Clamp(u.Volume,0,100,80); u.Speed=Clamp(u.Speed,.8,1.2,1); u.Pitch=Clamp(u.Pitch,-2,2,0); }
    }
}
public sealed record ChatEvent(string Room, string MessageId, string UserId, string Nickname, string Text, long Timestamp, string EventId, bool IsOwn=false)
{
    public string UserKey => !string.IsNullOrWhiteSpace(UserId) ? "id:"+UserId : IsOwn ? "self:"+Room : "nick:"+Room+":"+Nickname;
    public string Digest => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Room+"\0"+(string.IsNullOrEmpty(MessageId) ? UserKey+"\0"+Text+"\0"+Timestamp+"\0"+EventId : MessageId))));
    public bool Valid(long now) => Room.Length is >0 and <=300 && MessageId.Length<=256 && UserId.Length<=256 && Nickname.Length is >0 and <=100 && Text.Length is >0 and <=2000 && EventId.Length<=256 && Timestamp>now-120_000 && Timestamp<now+60_000;
}
public sealed class StateStore(string directory)
{
    public string DirectoryPath { get; } = directory;
    public string FilePath => Path.Combine(DirectoryPath,"settings.json");
    public string? Warning { get; private set; }
    public Settings Load()
    {
        Directory.CreateDirectory(DirectoryPath);
        try { if(!File.Exists(FilePath)) return new(); var s=JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? throw new JsonException(); s.Normalize(); return s; }
        catch(Exception e) when(e is IOException or JsonException or ArgumentException or NullReferenceException)
        { Warning="설정 파일을 복구했습니다. 손상 파일은 settings.corrupt.json으로 보관됩니다."; if(File.Exists(FilePath)) File.Copy(FilePath,Path.Combine(DirectoryPath,"settings.corrupt.json"),true); return new(); }
    }
    public void Save(Settings settings)
    {
        settings.Normalize(); Directory.CreateDirectory(DirectoryPath);
        File.WriteAllText(FilePath+".tmp",JsonSerializer.Serialize(settings,new JsonSerializerOptions { WriteIndented=true }));
        File.Move(FilePath+".tmp",FilePath,true);
    }
}
public static class ChatRules
{
    public static bool Accept(Settings s, ChatEvent e, long now)
    {
        if(!e.Valid(now)) return false;
        foreach(var k in s.Seen.Where(kv=>kv.Value<now-86_400_000).Select(kv=>kv.Key).ToArray()) s.Seen.Remove(k);
        if(s.Seen.ContainsKey(e.Digest))return false;
        s.Seen[e.Digest]=now;
        while(s.Seen.Count>4000)s.Seen.Remove(s.Seen.MinBy(x=>x.Value).Key);
        return true;
    }
    public static UserSettings User(Settings s, string key, IReadOnlyList<string> voices)
    {
        if(s.Users.TryGetValue(key,out var u))return u;
        var voice=voices.OrderBy(v=>s.Users.Values.Count(x=>x.Voice==v)).FirstOrDefault()??"system";
        s.Users[key]=u=new UserSettings { Voice=voice };return u;
    }
    public static string SpeechText(string text, Settings s)
    {
        if(!s.ReadUrls) text=Regex.Replace(text,@"https?://\S+|www\.\S+"," ");
        // Inline expression tags must never turn untrusted chat into model commands.
        text=Regex.Replace(text,"<[^>]*>"," ");
        if(!s.ReadEmoji)text=Regex.Replace(text,@"[\p{Cs}\p{So}\uFE0F\u200D]"," ");
        if(!s.ReadSymbols)text=Regex.Replace(text,@"[^\p{L}\p{N}\p{M}\s.,!?。！？、]"," ");
        return Regex.Replace(text,@"\s+"," ").Trim();
    }
    public static double Opacity(double extra, bool hover=false) => .92*(1-(hover?0:Math.Clamp(extra,0,100))/100);
    public static float Gain(double master,double channel,double user=100,bool muted=false) => muted?0:(float)(Math.Clamp(master,0,100)*Math.Clamp(channel,0,100)*Math.Clamp(user,0,100)/1_000_000);
}
