import crypto from 'node:crypto';
export const voices=['M1','M2','M3','M4','M5','F1','F2','F3','F4','F5'];
export const defaults=()=>({token:crypto.randomBytes(32).toString('hex').toUpperCase(),master:80,music:60,voice:80,masterMuted:false,musicMuted:false,voiceMuted:false,transparency:0,topmost:true,readOwn:false,language:'ko',users:{},repeat:false,ducking:false});
export function normalize(input={}) {
 const s={...defaults(),...input};
 for(const k of ['master','music','voice','transparency'])s[k]=clamp(s[k],0,100,0);
 if(!/^[A-F0-9]{64}$/.test(s.token||''))s.token=defaults().token;
 if(!['ko','en','ja'].includes(s.language))s.language='ko';
 if(!s.users||typeof s.users!=='object'||Array.isArray(s.users))s.users={};
 s.users=Object.fromEntries(Object.entries(s.users).slice(0,1000).map(([k,u])=>[k,normalizeUser(u)]));
 return s;
}
export const clamp=(n,min,max,fallback=min)=>Number.isFinite(+n)?Math.max(min,Math.min(max,+n)):fallback;
export function normalizeUser(u={}) {return {voice:voices.includes(u.voice)?u.voice:'M1',volume:clamp(u.volume??80,0,100),speed:clamp(u.speed??1,.8,1.2),pitch:clamp(u.pitch??0,-2,2),muted:!!u.muted};}
export function validEvent(e,now=Date.now()) {
 if(!e||typeof e!=='object')return false;
 for(const [k,max] of [['room',300],['messageId',256],['userId',256],['nickname',100],['text',2000],['eventId',256]])if(typeof e[k]!=='string'||e[k].length>max)return false;
 return e.nickname.length>0&&e.text.length>0&&(e.room.startsWith('https://ekkk.app/lounge/')||e.room==='http://127.0.0.1:18764/fixture')&&Number.isFinite(e.timestamp)&&e.timestamp>now-120000&&e.timestamp<now+60000;
}
export const userKey=e=>e.userId?'id:'+e.userId:e.isOwn?'self:'+e.room:'nick:'+e.room+':'+e.nickname;
export const digest=e=>crypto.createHash('sha256').update(e.room+'\0'+(e.messageId||[userKey(e),e.text,e.timestamp,e.eventId].join('\0'))).digest('hex');
export const cleanText=text=>text.replace(/https?:\/\/\S+|www\.\S+/gu,' ').replace(/<[^>]*>/gu,' ').replace(/[^\p{L}\p{N}\p{M}\s.,!?。！？、]/gu,' ').replace(/\s+/gu,' ').trim();
export function verifyToken(actual,expected) {const a=Buffer.from((actual||'').toUpperCase()),b=Buffer.from(expected);return a.length===b.length&&crypto.timingSafeEqual(a,b);}
export function allowedOrigin(origin) {return !origin||/^chrome-extension:\/\/[a-p]{32}$/.test(origin)||origin==='http://127.0.0.1:18764';}
export function youtubeId(value) {
 try {if(/^[\w-]{11}$/.test(value))return value;const u=new URL(value);if(u.protocol!=='https:'&&u.protocol!=='http:')return null;
 let id;if(u.hostname==='youtu.be')id=u.pathname.slice(1).split('/')[0];else if(['youtube.com','www.youtube.com','m.youtube.com'].includes(u.hostname))id=u.searchParams.get('v')||u.pathname.match(/^\/(?:shorts|embed|live)\/([\w-]{11})/)?.[1];return /^[\w-]{11}$/.test(id||'')?id:null;}catch{return null;}
}
