using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ekkk.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Ekkk.App;
public sealed class LocalBridge(Settings settings,Func<ChatEvent,Task<bool>> receive) : IAsyncDisposable
{
    WebApplication? app;
    public async Task Start()
    {
        var builder=WebApplication.CreateSlimBuilder();builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(o=>{o.Listen(IPAddress.Loopback,18764);o.Limits.MaxRequestBodySize=16_384;o.Limits.RequestHeadersTimeout=TimeSpan.FromSeconds(5);});
        app=builder.Build();
        app.UseWebSockets(new WebSocketOptions { KeepAliveInterval=TimeSpan.FromSeconds(20) });
        app.Use(async(ctx,next)=>
        {
            ctx.Response.Headers.CacheControl="no-store";
            var origin=ctx.Request.Headers.Origin.ToString();
            if(origin.Length>0 && !origin.StartsWith("chrome-extension://",StringComparison.Ordinal) && origin!="http://127.0.0.1:18764")
            {ctx.Response.StatusCode=403;return;}
            if(origin.Length>0) {ctx.Response.Headers.AccessControlAllowOrigin=origin;ctx.Response.Headers.Vary="Origin";}
            if(ctx.Request.Method=="OPTIONS")
            {ctx.Response.Headers.AccessControlAllowMethods="GET, POST, OPTIONS";ctx.Response.Headers.AccessControlAllowHeaders="Content-Type, X-Ekkk-Token";ctx.Response.StatusCode=204;return;}
            if(ctx.Request.Path.StartsWithSegments("/api"))
            {
                var token=ctx.Request.Headers["X-Ekkk-Token"].ToString();
                if(ctx.Request.Path=="/api/pulse"&&ctx.WebSockets.IsWebSocketRequest)
                {
                    var protocols=ctx.WebSockets.WebSocketRequestedProtocols;
                    if(protocols.Count==2&&protocols[0]=="ekkk-v1")token=protocols[1];
                }
                var supplied=Encoding.UTF8.GetBytes(token.ToUpperInvariant());
                var expected=Encoding.UTF8.GetBytes(settings.Token);
                if(supplied.Length!=expected.Length||!CryptographicOperations.FixedTimeEquals(supplied,expected)){ctx.Response.StatusCode=401;return;}
            }
            await next();
        });
        app.MapGet("/api/pulse",async(HttpContext ctx)=>
        {
            if(!ctx.WebSockets.IsWebSocketRequest||!ctx.WebSockets.WebSocketRequestedProtocols.Contains("ekkk-v1")){ctx.Response.StatusCode=400;return;}
            var authenticatedToken=ctx.WebSockets.WebSocketRequestedProtocols.Last();
            using var socket=await ctx.WebSockets.AcceptWebSocketAsync("ekkk-v1");
            using var cancel=CancellationTokenSource.CreateLinkedTokenSource(ctx.RequestAborted,app.Lifetime.ApplicationStopping);
            var buffer=new byte[64];
            var incoming=socket.ReceiveAsync(new ArraySegment<byte>(buffer),cancel.Token);
            try
            {
                var payload=Encoding.UTF8.GetBytes("{\"type\":\"tick\"}");
                while(socket.State==WebSocketState.Open&&!incoming.IsCompleted)
                {
                    if(!string.Equals(authenticatedToken,settings.Token,StringComparison.OrdinalIgnoreCase))break;
                    await socket.SendAsync(new ArraySegment<byte>(payload),WebSocketMessageType.Text,true,cancel.Token);
                    await Task.WhenAny(incoming,Task.Delay(1000,cancel.Token));
                    cancel.Token.ThrowIfCancellationRequested();
                }
                if(socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
                    await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure,"Closed",CancellationToken.None);
            }
            catch(Exception e) when(e is OperationCanceledException or WebSocketException or IOException){ }
            finally
            {
                cancel.Cancel();
                try{await incoming;}catch(Exception e) when(e is OperationCanceledException or WebSocketException or IOException){ }
            }
        });
        app.MapGet("/api/status",()=>Results.Json(new {name="EKKK Mini Mixer",version="1.0.0",patch="hotfix6",features=new[]{"background-pulse-v1"},localOnly=true}));
        app.MapPost("/api/chat",async(HttpContext ctx)=>
        {
            if(!ctx.Request.HasJsonContentType())return Results.StatusCode(415);
            try
            {
                var e=await ctx.Request.ReadFromJsonAsync<ChatEvent>(ctx.RequestAborted);
                if(e is null||e.Room is null||e.MessageId is null||e.UserId is null||e.Nickname is null||e.Text is null||e.EventId is null)return Results.BadRequest();
                if(!(e.Room.StartsWith("https://ekkk.app/lounge/",StringComparison.Ordinal)||e.Room=="http://127.0.0.1:18764/fixture"))return Results.BadRequest();
                var accepted=await receive(e);return Results.Json(new {accepted});
            }
            catch(Exception ex) when(ex is JsonException or BadHttpRequestException){return Results.BadRequest();}
        });
        app.MapGet("/youtube",()=>Results.File(Path.Combine(AppContext.BaseDirectory,"youtube.html"),"text/html; charset=utf-8"));
        app.MapGet("/fixture",()=>Results.File(Path.Combine(AppContext.BaseDirectory,"fixture.html"),"text/html; charset=utf-8"));
        app.MapGet("/fixture.js",()=>Results.File(Path.Combine(AppContext.BaseDirectory,"fixture.js"),"text/javascript; charset=utf-8"));
        await app.StartAsync();
    }
    public async ValueTask DisposeAsync(){if(app is not null){using var cancel=new CancellationTokenSource(TimeSpan.FromSeconds(5));try{await app.StopAsync(cancel.Token);}finally{await app.DisposeAsync();}}}
}
