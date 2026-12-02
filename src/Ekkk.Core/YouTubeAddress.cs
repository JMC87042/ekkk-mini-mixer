using System.Text.RegularExpressions;

namespace Ekkk.Core;
public static class YouTubeAddress
{
    public static string? VideoId(string url)
    {
        if(!Uri.TryCreate(url,UriKind.Absolute,out var u)||u.Scheme!="https"||u.UserInfo.Length>0)return null;
        string? id=null;
        if(u.Host=="youtu.be")id=u.AbsolutePath.Trim('/');
        else if(u.Host is "www.youtube.com" or "youtube.com" or "m.youtube.com")
        {
            var match=Regex.Match(u.Query,@"(?:\?|&)v=([A-Za-z0-9_-]{11})(?:&|$)");
            if(match.Success)id=match.Groups[1].Value;
            else if(u.AbsolutePath.StartsWith("/shorts/",StringComparison.Ordinal))id=u.AbsolutePath[8..].Trim('/');
        }
        return id is not null&&Regex.IsMatch(id,"^[A-Za-z0-9_-]{11}$")?id:null;
    }
}
