const $=id=>document.getElementById(id),call=(...args)=>window.ekkk.call(...args).catch(e=>{$('error').textContent=e.message;});
let state,voiceSource,voiceGain,voiceUser='',voiceId='',context;
const audio=$('audio');
function gains(){if(!state)return;const master=state.masterMuted?0:state.master/100;audio.volume=master*(state.musicMuted?0:state.music/100)*(state.ducking&&voiceSource ? .6 : 1);if(voiceGain){const u=state.users.find(u=>u.key===voiceUser);voiceGain.gain.value=master*(state.voiceMuted||u?.muted?0:state.voice/100)*(u?.volume??80)/100;}}
function render(s){state=s;for(const key of ['master','music','voice']){$(key).value=s[key];$(key+'-value').textContent=s[key];$(key+'-mute').textContent=s[key+'Muted']?'×':'♪';} $('transparency').value=s.transparency;$('repeat').style.opacity=s.repeat?'1':'.5';$('count').textContent=s.received?` · ${s.received}`:'';$('status').textContent=s.modelStatus||(s.modelsReady?'AI 음성 준비됨 · 확장에서 라운지 탭을 연결하세요.':'설정에서 무료 AI 음성을 설치하세요.');$('error').textContent=s.lastError;gains();}
window.ekkk.on('state',render);call('state').then(s=>s&&render(s));
for(const key of ['master','music','voice','transparency'])$(key).addEventListener('input',()=>call('patch',{[key]:+$(key).value}));
for(const key of ['master','music','voice'])$(key+'-mute').onclick=()=>call('patch',{[key+'Muted']:!state[key+'Muted']});
for(const name of ['settings','minimize','files','previous','next'])$(name).onclick=()=>call(name);
$('repeat').onclick=()=>call('patch',{repeat:!state.repeat});
$('youtube').onclick=()=>call('youtube',$('youtube-url').value.trim());$('youtube-url').onkeydown=e=>{if(e.key==='Enter')$('youtube').click();};
$('play').onclick=()=>{if(audio.src){if(audio.paused)audio.play().catch(e=>{$('error').textContent=e.message;});else audio.pause();}else call('youtube-play');};
audio.onplay=()=>{$('play').textContent='Ⅱ';};audio.onpause=()=>{$('play').textContent='▶';};audio.onended=()=>call('ended');audio.onerror=()=>{$('error').textContent='이 음악 파일을 재생하지 못했습니다. MP3 또는 WAV로 확인해 주세요.';};
const time=n=>Number.isFinite(n)?`${Math.floor(n/60).toString().padStart(2,'0')}:${Math.floor(n%60).toString().padStart(2,'0')}`:'00:00';audio.ontimeupdate=()=>{$('time').textContent=`${time(audio.currentTime)} / ${time(audio.duration)}`;};
window.ekkk.on('track',t=>{audio.src=t.url;$('music-title').textContent=t.name;gains();audio.play().catch(e=>{$('error').textContent=e.message;});});
function stopVoice(){if(voiceSource){voiceSource.onended=null;try{voiceSource.stop();}catch{}voiceSource=null;}gains();}
window.ekkk.on('speech-stop',stopVoice);
window.ekkk.on('speech',async r=>{stopVoice();voiceId=r.id;try{context??=new AudioContext();await context.resume();const binary=atob(r.audio),raw=new Uint8Array(binary.length);for(let i=0;i<binary.length;i++)raw[i]=binary.charCodeAt(i);const floats=new Float32Array(raw.buffer);const buffer=context.createBuffer(1,floats.length,r.sampleRate);buffer.copyToChannel(floats,0);voiceSource=context.createBufferSource();voiceSource.buffer=buffer;voiceSource.detune.value=(r.pitch||0)*100;voiceGain=context.createGain();voiceUser=r.user;voiceSource.connect(voiceGain).connect(context.destination);const id=r.id;voiceSource.onended=()=>{voiceSource=null;gains();call('speech-done',id);};gains();voiceSource.start();}catch(e){$('error').textContent='소리 출력 실패: '+e.message;call('speech-done',r.id);}});
