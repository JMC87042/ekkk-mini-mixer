using System.Text.Json;
using Ekkk.Tts;
if(args.Length!=1)return 2;
var protocol=Console.Out;Console.SetOut(Console.Error);
using var engine=new NeuralEngine(args[0]);
string? line;
while((line=Console.ReadLine()) is not null)
{
    try {
        if(line.Length>12000)throw new ArgumentException("Request too large");
        using var document=JsonDocument.Parse(line);var r=document.RootElement;
        var text=r.GetProperty("text").GetString()??"";
        if(text.Length is <1 or >2000)throw new ArgumentException("Invalid text");
        var (audio,rate)=engine.Synthesize(text,r.GetProperty("voice").GetString()??"M1",r.GetProperty("language").GetString()??"ko",r.GetProperty("speed").GetSingle(),CancellationToken.None);
        var bytes=new byte[audio.Length*4];Buffer.BlockCopy(audio,0,bytes,0,bytes.Length);
        protocol.WriteLine(JsonSerializer.Serialize(new {ok=true,sampleRate=rate,audio=Convert.ToBase64String(bytes)}));
    } catch(Exception) {protocol.WriteLine("{\"ok\":false,\"error\":\"음성 합성 실패. 모델 설치 상태를 확인하세요.\"}");}
}
return 0;
