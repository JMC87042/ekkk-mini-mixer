using System.Diagnostics;
using System.Net;
using System.Net.WebSockets;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Ekkk.Core;
using Ekkk.Tts;
using Ekkk.App;

if(args.Length>1&&args[0]=="--offline")
{
 using var local=new NeuralEngine(Path.GetFullPath(args[1]));
 var(audio,rate)=local.Synthesize("인터넷 없이 이 컴퓨터에서 음성을 만듭니다.","F1","ko",1,CancellationToken.None);
 if(audio.Length<rate||!audio.All(float.IsFinite))throw new Exception("Offline inference failed");
 Console.WriteLine($"PASS: offline PCM {rate}Hz, {audio.Length} samples");return;
}
int passed=0;
void Check(bool condition,string label){if(!condition)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);passed++;}
long Now()=>DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
ChatEvent Event(string id="1",string user="account:a",string text="안녕하세요.")=>new("https://ekkk.app/lounge/",id,user,"테스트",text,Now(),Guid.NewGuid().ToString());
// Reported Windows clipboard regression: only CLIPBRD_E_CANT_OPEN is retried.
int clipboardAttempts=0;
var recoveredClipboard=await ClipboardCopy.TryAsync(()=>{if(++clipboardAttempts<3)throw new System.Runtime.InteropServices.COMException("busy",ClipboardCopy.BusyHResult);},delay:(_,_)=>Task.CompletedTask);
Check(recoveredClipboard&&clipboardAttempts==3,"Clipboard busy recovers after transient lock");
clipboardAttempts=0;
var exhausted=await ClipboardCopy.TryAsync(()=>{clipboardAttempts++;throw new System.Runtime.InteropServices.COMException("busy",ClipboardCopy.BusyHResult);},attempts:4,delay:(_,_)=>Task.CompletedTask);
Check(!exhausted&&clipboardAttempts==4,"Persistent clipboard lock returns fallback instead of throwing");
clipboardAttempts=0;
Check(await ClipboardCopy.TryAsync(()=>clipboardAttempts++)&&clipboardAttempts==1,"Available clipboard writes once without delay");
try{await ClipboardCopy.TryAsync(()=>throw new InvalidOperationException("unexpected"));throw new Exception("Unexpected error swallowed");}catch(InvalidOperationException e) when(e.Message=="unexpected"){Check(true,"Clipboard retry does not mask unrelated errors");}
using(var cancelledClipboard=new CancellationTokenSource())
{
 cancelledClipboard.Cancel();clipboardAttempts=0;
 try{await ClipboardCopy.TryAsync(()=>clipboardAttempts++,cancelledClipboard.Token);throw new Exception("Cancellation ignored");}catch(OperationCanceledException){Check(clipboardAttempts==0,"Cancelled clipboard action never accesses clipboard");}
}
using(var ui=new Ekkk.Tests.UiContextHarness())
{
 var uiThread=Environment.CurrentManagedThreadId;var usedThreads=new List<int>();int n=0;
 ui.Run(async()=>{await ClipboardCopy.TryAsync(()=>{usedThreads.Add(Environment.CurrentManagedThreadId);if(++n<3)throw new System.Runtime.InteropServices.COMException("busy",ClipboardCopy.BusyHResult);},delayMilliseconds:1);});
 Check(usedThreads.Count==3&&usedThreads.All(id=>id==uiThread),"Delayed clipboard retries remain on caller UI context");
}
foreach(var address in new[]{"https://www.youtube.com/watch?v=abcdefghijk","https://youtu.be/abcdefghijk?t=2","https://m.youtube.com/watch?v=abcdefghijk&list=x","https://youtube.com/shorts/abcdefghijk"})
 Check(YouTubeAddress.VideoId(address)=="abcdefghijk","YouTube address recognized: "+address);
foreach(var address in new[]{"http://youtu.be/abcdefghijk","https://youtube.com.evil.example/watch?v=abcdefghijk","https://x@youtube.com/watch?v=abcdefghijk","https://youtu.be/abc","javascript:alert(1)","https://youtu.be/abcdefghijk/more"})
 Check(YouTubeAddress.VideoId(address) is null,"Invalid or unsafe YouTube address rejected: "+address);
var state=new Settings();
Check(state.VoiceOutput.EndpointId is null&&state.MusicOutput.EndpointId is null,"Both channels default to Windows Default");
var one=Event();Check(ChatRules.Accept(state,one,Now()),"First message accepted");
Check(!ChatRules.Accept(state,one,Now()),"Same message ID rejected");
Check(ChatRules.Accept(state,Event("2"),Now()),"Repeated sentence with new ID accepted");
var fallback=Event("");Check(ChatRules.Accept(state,fallback,Now()),"Fallback message accepted");
Check(!ChatRules.Accept(state,fallback,Now()),"Fallback same event rejected");
Check(ChatRules.Accept(state,Event(""),Now()),"Fallback genuinely repeated event accepted");
Check(!ChatRules.Accept(state,one with{MessageId="stale",Timestamp=Now()-130000},Now()),"Old messages rejected");
Check(!ChatRules.Accept(state,one with{MessageId="future",Timestamp=Now()+70000},Now()),"Future timestamps rejected");
Check(!ChatRules.Accept(state,one with{Text=new string('x',2001)},Now()),"Oversize text rejected");
var voices=NeuralEngine.VoiceIds;
var assigned=Enumerable.Range(0,10).Select(i=>ChatRules.User(state,"id:"+i,voices).Voice).ToArray();
Check(assigned.Distinct().Count()==10,"10 unique voice profiles assigned before reusing");
Check(ChatRules.User(state,"id:0",voices).Voice==assigned[0],"Assignment remains stable");
var temp=Path.Combine(Path.GetTempPath(),"ekkk-tests-"+Guid.NewGuid());
var store=new StateStore(temp);store.Save(state);var loaded=store.Load();
Check(loaded.Users["id:0"].Voice==assigned[0],"Assignment survives save/restart");
Check(!ChatRules.Accept(loaded,one,Now()),"Message dedup survives save/restart");
Check(!File.ReadAllText(store.FilePath).Contains("안녕하세요"),"Chat text never persisted");
File.WriteAllText(store.FilePath,"{broken");var recovered=store.Load();Check(store.Warning is not null&&recovered.Master==80,"Corrupt settings recover safely");
Check(File.Exists(Path.Combine(temp,"settings.corrupt.json")),"Corrupt settings backup retained");
Check(ChatRules.SpeechText("안녕 <laugh> https://example.com 😻",new Settings())=="안녕","URL/emoji/expression filtering");
Check(ChatRules.Gain(50,80,50)==.2f,"Master/channel/user gains preserve ratios");
Check(ChatRules.Opacity(100)==0&&Math.Abs(ChatRules.Opacity(50)-.46)<.001&&ChatRules.Opacity(100,true)==.92,"Transparency and hover formula");
state.Master=500;state.Lines=-2;state.VoiceOutput.EndpointId="custom-stable-id";state.Normalize();
Check(state.Master==100&&state.Lines==1&&state.VoiceOutput.EndpointId=="custom-stable-id","Setting bounds and stable endpoint preservation");
// Real concurrent queue tests with cancellation controlled by synchronization primitives.
var started=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
var second=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
int active=0,maxActive=0;var seen=new List<string>();
await using(var q=new SpeechQueue(async(e,ct)=>{
 int n=Interlocked.Increment(ref active);maxActive=Math.Max(maxActive,n);
 try{lock(seen)seen.Add(e.MessageId);if(e.MessageId=="q1"){started.TrySetResult();await Task.Delay(Timeout.Infinite,ct);}else{second.TrySetResult();await Task.Delay(10,ct);}}
 finally{Interlocked.Decrement(ref active);}
},()=>2,()=>30))
{
 q.Enqueue(Event("q1","one"));await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
 q.Enqueue(Event("drop","two"));q.Enqueue(Event("remove","one"));q.Enqueue(Event("keep","two"));
 q.Cancel("id:one");await second.Task.WaitAsync(TimeSpan.FromSeconds(5));
 await Task.Delay(80);Check(maxActive==1,"TTS never overlaps, including cancellation");
 Check(seen.SequenceEqual(new[]{"q1","keep"}),"Queue bound drops oldest and user mute cancels pending/current");
}
var called=0;await using(var q=new SpeechQueue((e,c)=>{called++;return Task.CompletedTask;},()=>3,()=>3))
{q.Enqueue(Event("expired") with{Timestamp=Now()-4000});await Task.Delay(80);Check(called==0,"Expired queue entries skipped");}
// Run the real HTTP server implementation on loopback, including auth and CORS.
state=new Settings();int received=0;
await using(var bridge=new LocalBridge(state,e=>Task.FromResult(e.Valid(Now())&&Interlocked.Increment(ref received)>0)))
{
 await bridge.Start();using var http=new HttpClient{BaseAddress=new Uri("http://127.0.0.1:18764")};
 Check((await http.GetAsync("/api/status")).StatusCode==HttpStatusCode.Unauthorized,"Bridge rejects missing authentication");
 http.DefaultRequestHeaders.Add("X-Ekkk-Token",state.Token);
 Check((await http.GetAsync("/api/status")).IsSuccessStatusCode,"Bridge accepts valid authentication");
 http.DefaultRequestHeaders.Add("Origin","https://evil.example");Check((await http.PostAsJsonAsync("/api/chat",Event())).StatusCode==HttpStatusCode.Forbidden,"Bridge rejects website origins even with token");
 http.DefaultRequestHeaders.Remove("Origin");http.DefaultRequestHeaders.Add("Origin","chrome-extension://example");
 Check((await http.PostAsJsonAsync("/api/chat",Event())).IsSuccessStatusCode&&received==1,"Authenticated extension reaches real chat receiver");
 Check((await http.PostAsync("/api/chat",new StringContent("{bad",Encoding.UTF8,"application/json"))).StatusCode==HttpStatusCode.BadRequest,"Malformed JSON rejected");
 Check((await http.PostAsJsonAsync("/api/chat",Event() with{Room="https://other.example/"})).StatusCode==HttpStatusCode.BadRequest,"Other source rooms rejected");
 Check((await http.PostAsync("/api/chat",new StringContent("x",Encoding.UTF8,"text/plain"))).StatusCode==HttpStatusCode.UnsupportedMediaType,"Wrong content type rejected");
 using(var unauthorized=new ClientWebSocket())
 {
  unauthorized.Options.AddSubProtocol("ekkk-v1");unauthorized.Options.AddSubProtocol(new string('0',64));
  try{await unauthorized.ConnectAsync(new Uri("ws://127.0.0.1:18764/api/pulse"),CancellationToken.None);throw new Exception("Unauthenticated pulse accepted");}
  catch(WebSocketException){Check(true,"Background pulse rejects an invalid token");}
 }
 using(var hostile=new ClientWebSocket())
 {
  hostile.Options.AddSubProtocol("ekkk-v1");hostile.Options.AddSubProtocol(state.Token);hostile.Options.SetRequestHeader("Origin","https://evil.example");
  try{await hostile.ConnectAsync(new Uri("ws://127.0.0.1:18764/api/pulse"),CancellationToken.None);throw new Exception("Website origin accepted");}
  catch(WebSocketException){Check(true,"Background socket rejects a website origin even with a token");}
 }
 using(var live=new ClientWebSocket())
 {
  live.Options.AddSubProtocol("ekkk-v1");live.Options.AddSubProtocol(state.Token);
  live.Options.SetRequestHeader("Origin","chrome-extension://example");
  await live.ConnectAsync(new Uri("ws://127.0.0.1:18764/api/pulse"),CancellationToken.None);
  var data=new byte[128];using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(5));
  var first=await live.ReceiveAsync(new ArraySegment<byte>(data),timeout.Token);
  Check(live.SubProtocol=="ekkk-v1"&&Encoding.UTF8.GetString(data,0,first.Count)=="{\"type\":\"tick\"}","Authenticated background connection receives a native tick");
  var next=await live.ReceiveAsync(new ArraySegment<byte>(data),timeout.Token);
  Check(next.MessageType==WebSocketMessageType.Text,"Native pulse continues independently of window focus/timers");
  state.Token=Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
  var closed=await live.ReceiveAsync(new ArraySegment<byte>(data),timeout.Token);
  Check(closed.MessageType==WebSocketMessageType.Close,"Regenerating the connection key invalidates an existing pulse connection");
  await live.CloseOutputAsync(WebSocketCloseStatus.NormalClosure,"Done",CancellationToken.None);
 }

}
var shutdownBridge=new LocalBridge(state,e=>Task.FromResult(true));await shutdownBridge.Start();
using(var shutdownClient=new ClientWebSocket())
{
 shutdownClient.Options.AddSubProtocol("ekkk-v1");shutdownClient.Options.AddSubProtocol(state.Token);
 await shutdownClient.ConnectAsync(new Uri("ws://127.0.0.1:18764/api/pulse"),CancellationToken.None);
 var timer=Stopwatch.StartNew();await shutdownBridge.DisposeAsync();
 Check(timer.Elapsed<TimeSpan.FromSeconds(5),"App bridge shuts down promptly with an active background connection");
}
// Exercise real audio-bus DSP without opening a Windows hardware endpoint.
var bus=new Bus(48000){Gain=.8f};
var busDone=bus.Set(new ArraySamples(Enumerable.Repeat(.5f,6000).ToArray(),48000));
var buffer=new float[2400];bus.Read(buffer,0,buffer.Length);
Check(buffer[0]<buffer[^1]&&Math.Abs(buffer[^1]-.4f)<.001,"Audio gain ramp reaches target smoothly");
Check(Enumerable.Range(0,buffer.Length/2).All(i=>buffer[2*i]==buffer[2*i+1]),"Mono voice expands to matched stereo frames");
bus.Paused=true;bus.Read(buffer,0,buffer.Length);Check(buffer.All(x=>x==0)&&!bus.Active,"Pause produces silence without consuming input");
bus.Paused=false;bus.Stop();Check(busDone.IsCanceled,"Bus stop immediately cancels playback completion");
var stereo=new NAudio.Wave.SampleProviders.MultiplexingSampleProvider(new NAudio.Wave.ISampleProvider[]{new ArraySamples(Enumerable.Repeat(.2f,20000).ToArray(),48000),new ArraySamples(Enumerable.Repeat(.6f,20000).ToArray(),48000)},2);
var stereoBus=new Bus(48000){Gain=1};stereoBus.Set(stereo);stereoBus.Read(buffer,0,buffer.Length);
Check(Math.Abs(buffer[^2]-.2f)<.001&&Math.Abs(buffer[^1]-.6f)<.001,"Stereo music channels remain distinct");stereoBus.Stop();
var mix=new NAudio.Wave.SampleProviders.MixingSampleProvider(NAudio.Wave.WaveFormat.CreateIeeeFloatWaveFormat(48000,2)){ReadFully=true};
var a=new Bus(48000){Gain=1};var b=new Bus(48000){Gain=1};a.Set(new ArraySamples(Enumerable.Repeat(.9f,20000).ToArray(),48000));b.Set(new ArraySamples(Enumerable.Repeat(.9f,20000).ToArray(),48000));mix.AddMixerInput(a);mix.AddMixerInput(b);
var guard=new OutputGuard(mix,()=>true);guard.Read(buffer,0,buffer.Length);Check(buffer.All(x=>float.IsFinite(x)&&Math.Abs(x)<.98f)&&buffer[^1]>.8f,"Shared-endpoint sum is limited after mixing");
a.Stop();b.Stop();
var invalid=new Bus(48000){Gain=1};invalid.Set(new ArraySamples(new[]{float.NaN,float.PositiveInfinity,float.NegativeInfinity},48000));invalid.Read(buffer,0,buffer.Length);Check(buffer.All(float.IsFinite)&&float.IsFinite(invalid.Peak),"Malformed float audio cannot poison output meters");invalid.Stop();
var resampled=new Bus(48000){Gain=1};var resampledDone=resampled.Set(new ArraySamples(Enumerable.Range(0,4410).Select(i=>(float)Math.Sin(2*Math.PI*440*i/44100)).ToArray(),44100));
for(int i=0;i<8;i++)resampled.Read(buffer,0,buffer.Length);Check(resampledDone.IsCompletedSuccessfully&&resampled.WaveFormat.SampleRate==48000,"44.1kHz input resamples to 48kHz and completes");

Directory.Delete(temp,true);
if(args.Length>0)
{
 var models=Path.GetFullPath(args[0]);
 File.WriteAllText(Path.Combine(models,"verified.json"),"aafc6e32416a594460b32413efc49d7fe4ce6d46");
 using var engine=new NeuralEngine(models);
 Check(engine.Installed&&engine.AvailableVoices.Count==10,"Downloaded model and 10 actual voice profiles present");
 foreach(var voice in voices)
 {
  var watch=Stopwatch.StartNew();var(audio,rate)=engine.Synthesize("안녕하세요. 오늘도 즐겁게 작업해요.",voice,"ko",1,CancellationToken.None);watch.Stop();
  Check(rate==44100&&audio.Length>rate&&audio.All(float.IsFinite)&&audio.Max(x=>Math.Abs(x))>.01f,$"Korean synthesis {voice}: {watch.Elapsed.TotalSeconds:F2}s / {audio.Length/(double)rate:F2}s audio");
  var output=Path.Combine(models,"samples");Directory.CreateDirectory(output);Supertonic.Helper.WriteWavFile(Path.Combine(output,voice+"-ko.wav"),audio,rate);
 }
 foreach(var language in new[]{"en","ja"}){var(audio,rate)=engine.Synthesize(language=="ja"?"こんにちは。今日はいい天気ですね。":"Hello. Have a pleasant day.","F1",language,1,CancellationToken.None);Check(audio.Length>rate&&audio.All(float.IsFinite),language+" inference produces finite PCM");}
 using var cancelled=new CancellationTokenSource();cancelled.Cancel();try{engine.Synthesize("안녕","M1","ko",1,cancelled.Token);throw new Exception("Cancellation failed");}catch(OperationCanceledException){Check(true,"Neural engine honors cancellation");}
 Console.WriteLine($"PROCESS peak working set: {Process.GetCurrentProcess().PeakWorkingSet64/1048576.0:F1} MiB (Linux CPU, not GTX1660/Windows measurement)");
}
Console.WriteLine($"RESULT: {passed} checks passed");
