const {app,BrowserWindow,ipcMain,dialog,Tray,Menu,nativeImage,clipboard,shell,globalShortcut,protocol,net}=require('electron');
const fs=require('node:fs'),path=require('node:path'),crypto=require('node:crypto'),{spawn}=require('node:child_process'),readline=require('node:readline'),{pathToFileURL}=require('node:url');
app.setName('EKKK Mini Mixer');
const VERSION_LABEL='v1.0.0 · 수정판 6';
app.commandLine.appendSwitch('autoplay-policy','no-user-gesture-required');
protocol.registerSchemesAsPrivileged([{scheme:'ekkk-media',privileges:{standard:true,secure:true,supportFetchAPI:true,stream:true}}]);
if(!app.requestSingleInstanceLock()){app.quit();return;}
let main,settingsWindow,youtubeWindow,tray,bridge,quitting=false,saveTimer,state,logic,models,store,modelRoot;
let pending=[],working=false,generation=0,tts=null,ttsPending=null,playing=null,modelTask=null,modelStatus='',lastError='',received=0,trackIndex=-1;
const knownUsers=new Map(),seen=new Map(),mediaFiles=new Map();let playlist=[];
const root=__dirname,uiURL=name=>pathToFileURL(path.join(root,'ui',name+'.html')).href;
const send=(name,data)=>{if(main&&!main.isDestroyed())main.webContents.send(name,data);};
const emitState=()=>{const value=publicState();for(const w of [main,settingsWindow])if(w&&!w.isDestroyed())w.webContents.send('state',value);};
function save(){clearTimeout(saveTimer);saveTimer=setTimeout(()=>{try{fs.writeFileSync(store+'.tmp',JSON.stringify(state,null,2),{mode:0o600});fs.renameSync(store+'.tmp',store);}catch{lastError='설정을 저장하지 못했습니다.';}},300);}
function publicState(){return {...state,token:undefined,users:Object.entries(state.users).map(([key,u],i)=>({key,...u,name:knownUsers.get(key)||`사용자 ${i+1}`})),received,modelsReady:fs.existsSync(path.join(modelRoot,'verified.json')),modelStatus,installing:!!modelTask,lastError,playlist:playlist.map(t=>({id:t.id,name:t.name})),trackIndex};}
function safeWindow(window){window.webContents.setWindowOpenHandler(()=>({action:'deny'}));window.webContents.on('will-navigate',(e,url)=>{if(url!==window.webContents.getURL())e.preventDefault();});}
function openSettings(){if(settingsWindow&&!settingsWindow.isDestroyed()){settingsWindow.show();return;}settingsWindow=new BrowserWindow({width:490,height:720,title:'EKKK 설정 · '+VERSION_LABEL,resizable:true,webPreferences:{preload:path.join(root,'preload.cjs'),contextIsolation:true,nodeIntegration:false,sandbox:true,backgroundThrottling:false}});settingsWindow.setContentProtection(true);safeWindow(settingsWindow);settingsWindow.loadFile(path.join(root,'ui/settings.html'));}
function restore(){main.setIgnoreMouseEvents(false);state.transparency=0;main.setOpacity(.96);main.show();main.restore();main.focus();emitState();save();}
function applyWindow(){main.setAlwaysOnTop(!!state.topmost,'floating');main.setOpacity(.96*(1-state.transparency/100));main.setIgnoreMouseEvents(state.transparency===100,{forward:true});const musicGain=state.masterMuted||state.musicMuted?0:state.master*state.music/100;youtubeWindow?.webContents.executeJavaScript(`window.ekkkCommand?.('setVolume',${musicGain})`).catch(()=>{});}
function openYoutube(value){const id=logic.youtubeId(value||'');if(value&&!id)throw Error('올바른 YouTube 영상 주소를 넣어 주세요.');if(!youtubeWindow||youtubeWindow.isDestroyed()){youtubeWindow=new BrowserWindow({width:760,height:520,title:'YouTube · EKKK · '+VERSION_LABEL,webPreferences:{contextIsolation:true,nodeIntegration:false,sandbox:true,backgroundThrottling:false}});youtubeWindow.webContents.setWindowOpenHandler(({url})=>{if(/^https:\/\/(?:www\.)?youtube\.com\//.test(url))shell.openExternal(url);return {action:'deny'};});youtubeWindow.webContents.on('will-navigate',(e,url)=>{if(!url.startsWith('http://127.0.0.1:18764/youtube'))e.preventDefault();});youtubeWindow.webContents.on('did-finish-load',()=>applyWindow());}youtubeWindow.loadURL('http://127.0.0.1:18764/youtube'+(id?'?v='+id:''));youtubeWindow.show();}
function ensureUser(e){const key=logic.userKey(e);knownUsers.set(key,e.nickname);if(!Object.hasOwn(state.users,key)){if(Object.keys(state.users).length>=1000)return null;const counts=logic.voices.map(voice=>({voice,n:Object.values(state.users).filter(u=>u.voice===voice).length})).sort((a,b)=>a.n-b.n);state.users[key]=logic.normalizeUser({voice:counts[0].voice});}return key;}
function receive(e){if(!logic.validEvent(e))return false;const key=logic.digest(e);if(seen.has(key))return false;seen.set(key,Date.now());while(seen.size>4000)seen.delete(seen.keys().next().value);const user=ensureUser(e);if(!user)return false;received++;save();emitState();if((e.isOwn&&!state.readOwn)||state.masterMuted||state.voiceMuted||state.users[user].muted)return true;if(!logic.cleanText(e.text))return true;while(pending.length>=30)pending.shift();pending.push(e);void drain();return true;}
function cancelSpeech(){generation++;pending=[];if(playing){playing.resolve();playing=null;}if(ttsPending){ttsPending.reject(Error('cancelled'));ttsPending=null;}if(tts){tts.kill();tts=null;}send('speech-stop',{});}
function synthesize(e){return new Promise((resolve,reject)=>{
 if(!tts){const executable=path.join(process.resourcesPath,'tts','Ekkk.MacTts');tts=spawn(executable,[modelRoot],{stdio:['pipe','pipe','pipe']});const current=tts;const lines=readline.createInterface({input:current.stdout});lines.on('line',line=>{if(tts!==current||!ttsPending)return;try{const r=JSON.parse(line);const p=ttsPending;ttsPending=null;r.ok?p.resolve(r):p.reject(Error(r.error||'음성 합성 실패'));}catch{}});current.stderr.on('data',()=>{});const ended=()=>{if(tts===current){tts=null;if(ttsPending){ttsPending.reject(Error('음성 엔진을 시작하지 못했습니다.'));ttsPending=null;}}};current.on('error',ended);current.on('exit',ended);}
 const timer=setTimeout(()=>{if(ttsPending){ttsPending=null;tts?.kill();tts=null;reject(Error('음성 생성 시간이 초과됐습니다.'));}},120000);
 ttsPending={resolve:value=>{clearTimeout(timer);resolve(value);},reject:error=>{clearTimeout(timer);reject(error);}};
 const u=state.users[logic.userKey(e)];tts.stdin.write(JSON.stringify({text:logic.cleanText(e.text),voice:u.voice,language:state.language,speed:u.speed})+'\n',error=>{if(error&&ttsPending){ttsPending.reject(error);ttsPending=null;}});
 });}
async function drain(){if(working)return;working=true;try{while(pending.length){const e=pending.shift(),g=generation;if(Date.now()-e.timestamp>30000)continue;const u=state.users[logic.userKey(e)];if(!u||u.muted||state.masterMuted||state.voiceMuted)continue;if(!fs.existsSync(path.join(modelRoot,'verified.json'))){lastError='설정에서 무료 AI 음성을 먼저 설치하세요.';emitState();continue;}
 try{const result=await synthesize(e);if(g!==generation)continue;await new Promise(resolve=>{const id=crypto.randomUUID();const timer=setTimeout(()=>{if(playing?.id===id){playing=null;send('speech-stop',{});}resolve();},180000);playing={id,user:logic.userKey(e),resolve:()=>{clearTimeout(timer);resolve();}};send('speech',{...result,id,user:logic.userKey(e),pitch:u.pitch});});}catch(error){if(g===generation){lastError=error.message;emitState();}}
 }}finally{working=false;}}
function selectTrack(index){if(!playlist.length)return;trackIndex=(index+playlist.length)%playlist.length;send('track',{...playlist[trackIndex],url:'ekkk-media://local/'+playlist[trackIndex].id});emitState();}
app.on('second-instance',()=>{if(main)restore();});
app.whenReady().then(async()=>{
 logic=await import('./logic.mjs');models=await import('./models.mjs');const {createBridge}=await import('./bridge.mjs');
 fs.mkdirSync(app.getPath('userData'),{recursive:true});store=path.join(app.getPath('userData'),'settings.json');modelRoot=path.join(app.getPath('userData'),'models');
 try{state=logic.normalize(JSON.parse(fs.readFileSync(store,'utf8')));}catch{state=logic.defaults();}state.transparency=0;
 protocol.handle('ekkk-media',request=>{const url=new URL(request.url),id=url.pathname.slice(1);if(url.hostname!=='local'||!mediaFiles.has(id))return new Response(null,{status:404});return net.fetch(pathToFileURL(mediaFiles.get(id)).href);});
 const session=require('electron').session.defaultSession;session.setPermissionRequestHandler((_wc,_permission,callback)=>callback(false));session.setPermissionCheckHandler(()=>false);
 session.webRequest.onBeforeSendHeaders({urls:['https://www.youtube.com/embed/*']},(details,callback)=>callback({requestHeaders:{...details.requestHeaders,Referer:'https://ekkk-mini-mixer.local/'}}));
 try{bridge=await createBridge({token:()=>state.token,receive,youtube:fs.readFileSync(path.join(root,'youtube.html'),'utf8'),fixture:{'/fixture':['text/html',fs.readFileSync(path.join(root,'extension/fixture.html'),'utf8')],'/fixture.js':['text/javascript',fs.readFileSync(path.join(root,'extension/fixture.js'),'utf8')]}});}catch{dialog.showErrorBox('EKKK Mini Mixer','로컬 연결 포트 18764를 사용할 수 없습니다. 다른 믹서 앱을 종료하세요.');app.quit();return;}
 main=new BrowserWindow({width:320,height:500,minWidth:300,minHeight:420,title:'EKKK Mini Mixer · '+VERSION_LABEL,backgroundColor:'#EFF1F4',transparent:true,frame:false,resizable:true,show:false,webPreferences:{preload:path.join(root,'preload.cjs'),contextIsolation:true,nodeIntegration:false,sandbox:true,backgroundThrottling:false}});safeWindow(main);main.loadFile(path.join(root,'ui/index.html'));main.once('ready-to-show',()=>{applyWindow();main.show();});main.on('close',e=>{if(!quitting){e.preventDefault();main.hide();}});
 tray=new Tray(nativeImage.createFromPath(path.join(root,'icon.png')).resize({width:20,height:20}));tray.setToolTip('EKKK Mini Mixer');tray.setContextMenu(Menu.buildFromTemplate([{label:'믹서 표시 · 투명도 복구',click:restore},{label:'설정',click:openSettings},{type:'separator'},{label:'종료',click:()=>{quitting=true;app.quit();}}]));tray.on('click',restore);
 Menu.setApplicationMenu(Menu.buildFromTemplate([{label:'EKKK Mini Mixer',submenu:[{label:'믹서 표시 · 투명도 복구',accelerator:'CommandOrControl+Shift+M',click:restore},{label:'설정',accelerator:'CommandOrControl+,',click:openSettings},{type:'separator'},{role:'quit'}]},{role:'editMenu'},{role:'windowMenu'}]));globalShortcut.register('CommandOrControl+Shift+M',restore);save();
 ipcMain.handle('ekkk',async(event,method,value)=>{
  const sender=event.senderFrame?.url;if(![uiURL('index'),uiURL('settings')].includes(sender))throw Error('Forbidden');const privateUI=sender===uiURL('settings');
  switch(method){
   case 'state':return publicState();
   case 'settings':openSettings();break;
   case 'minimize':main.minimize();break;
   case 'close':main.close();break;
   case 'restore':restore();break;
   case 'patch':{const allowed=privateUI?['master','music','voice','masterMuted','musicMuted','voiceMuted','transparency','topmost','readOwn','language','repeat','ducking']:['master','music','voice','masterMuted','musicMuted','voiceMuted','transparency','repeat'];for(const k of allowed)if(Object.hasOwn(value||{},k))state[k]=value[k];state=logic.normalize(state);if(state.masterMuted||state.voiceMuted)cancelSpeech();applyWindow();save();emitState();break;}
   case 'user':if(privateUI&&value&&Object.hasOwn(state.users,value.key)){state.users[value.key]=logic.normalizeUser(value);if(value.muted&&playing?.user===value.key)cancelSpeech();save();emitState();}break;
   case 'key':if(privateUI)return state.token;break;
   case 'copy-key':if(privateUI)clipboard.writeText(state.token);break;
   case 'regenerate-key':if(privateUI){state.token=logic.defaults().token;save();return state.token;}break;
   case 'extension':if(privateUI)await shell.openPath(path.join(root,'extension'));break;
   case 'install-models':if(!privateUI)break;if(!modelTask){modelTask=(async()=>{try{const result=await dialog.showMessageBox(settingsWindow,{type:'info',title:'무료 AI 음성 설치',message:'로컬 AI 음성 · 약 401MB',detail:'앱 MIT / Supertonic 모델 OpenRAIL-M. 유료 API나 구독이 없습니다. 모델의 Section 5 및 Attachment A를 포함한 이용 조건을 확인한 뒤 설치하세요. 설치 파일의 licenses 폴더에서 전문을 볼 수 있습니다.',buttons:['취소','라이선스 보기','동의하고 설치'],defaultId:0,cancelId:0});if(result.response===1){await shell.openPath(path.join(root,'licenses'));return;}if(result.response!==2)return;cancelSpeech();const lock=JSON.parse(fs.readFileSync(path.join(root,'models.lock.json'),'utf8'));await models.installModels(modelRoot,lock,message=>{modelStatus=message;emitState();});lastError='';}catch(e){lastError=e.message;}finally{modelTask=null;emitState();}})();emitState();}break;
   case 'test':if(privateUI)receive({room:'https://ekkk.app/lounge/',messageId:crypto.randomUUID(),userId:'ekkk-demo',nickname:'음성 테스트',text:'안녕하세요. 에크크 미니믹서 음성 테스트입니다.',timestamp:Date.now(),eventId:crypto.randomUUID(),isOwn:false});break;
   case 'files':{const result=await dialog.showOpenDialog(main,{properties:['openFile','multiSelections'],filters:[{name:'음악',extensions:['mp3','wav','flac','m4a','ogg','aac']} ]});if(!result.canceled){for(const file of result.filePaths){const id=crypto.randomUUID();mediaFiles.set(id,file);playlist.push({id,name:path.basename(file)});}if(trackIndex<0)selectTrack(0);emitState();}break;}
   case 'next':selectTrack(trackIndex+1);break;
   case 'previous':selectTrack(trackIndex-1);break;
   case 'ended':if(state.repeat)selectTrack(trackIndex);else if(trackIndex+1<playlist.length)selectTrack(trackIndex+1);break;
   case 'youtube':openYoutube(typeof value==='string'?value:'');break;
   case 'youtube-play':youtubeWindow?.webContents.executeJavaScript("window.ekkkCommand?.('playVideo')").catch(()=>{});break;
   case 'youtube-pause':youtubeWindow?.webContents.executeJavaScript("window.ekkkCommand?.('pauseVideo')").catch(()=>{});break;
   case 'speech-done':if(playing?.id===value){playing.resolve();playing=null;}break;
  }
  return null;
 });
}).catch(()=>{dialog.showErrorBox('EKKK Mini Mixer','앱 시작에 실패했습니다. 설치 파일을 다시 확인하세요.');app.quit();});
app.on('activate',()=>{if(main)restore();});
app.on('before-quit',()=>{quitting=true;cancelSpeech();clearTimeout(saveTimer);try{if(state&&store)fs.writeFileSync(store,JSON.stringify(state),{mode:0o600});}catch{}void bridge?.close();globalShortcut.unregisterAll();tray?.destroy();});
