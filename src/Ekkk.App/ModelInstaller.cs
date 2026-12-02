using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace Ekkk.App;
public static class ModelInstaller
{
    public static async Task Install(string directory,Action<string> progress,CancellationToken ct)
    {
        using var manifest=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory,"models.lock.json"),ct));
        var root=manifest.RootElement;
        using var http=new HttpClient { Timeout=TimeSpan.FromMinutes(20) };
        var files=root.GetProperty("files").EnumerateArray().ToArray();
        int index=0;
        foreach(var file in files)
        {
            var relative=file.GetProperty("path").GetString()!;
            var target=Path.GetFullPath(Path.Combine(directory,relative));
            if(!target.StartsWith(Path.GetFullPath(directory)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new IOException("Invalid model path");
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            var expected=file.GetProperty("sha256").GetString()!;
            if(File.Exists(target)&&await Hash(target,ct)==expected)continue;
            progress($"무료 모델 {++index}/{files.Length} · {relative}");
            string url=$"https://huggingface.co/{root.GetProperty("repository").GetString()}/resolve/{root.GetProperty("revision").GetString()}/{relative}";
            using(var response=await http.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,ct))
            {
                response.EnsureSuccessStatusCode();
                await using var output=File.Create(target+".part");await response.Content.CopyToAsync(output,ct);
            }
            if(await Hash(target+".part",ct)!=expected){File.Delete(target+".part");throw new IOException("음성 모델 무결성 검증 실패. 다시 설치해 주세요.");}
            File.Move(target+".part",target,true);
        }
        await File.WriteAllTextAsync(Path.Combine(directory,"verified.json"),root.GetProperty("revision").GetString(),ct);
        progress("설치 완료 · 남성 5 / 여성 5 · CPU 로컬 합성");
    }
    static async Task<string> Hash(string path,CancellationToken ct) { await using var s=File.OpenRead(path);return Convert.ToHexString(await SHA256.HashDataAsync(s,ct)).ToLowerInvariant(); }
}
