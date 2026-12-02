import http from 'node:http';
import {WebSocketServer} from 'ws';
import {allowedOrigin,verifyToken,validEvent} from './logic.mjs';
export async function createBridge({token,receive,youtube,fixture,port=18764}) {
 const server=http.createServer(async(req,res)=>{
  const origin=req.headers.origin||'';res.setHeader('Cache-Control','no-store');
  if(!allowedOrigin(origin)){res.writeHead(403).end();return;}
  if(origin){res.setHeader('Access-Control-Allow-Origin',origin);res.setHeader('Vary','Origin');}
  if(req.method==='OPTIONS'){res.setHeader('Access-Control-Allow-Methods','GET, POST, OPTIONS');res.setHeader('Access-Control-Allow-Headers','Content-Type, X-Ekkk-Token');res.writeHead(204).end();return;}
  const url=new URL(req.url,'http://127.0.0.1');
  if(url.pathname.startsWith('/api')&&!verifyToken(req.headers['x-ekkk-token'],token())){res.writeHead(401).end();return;}
  const json=(status,value)=>{res.writeHead(status,{'Content-Type':'application/json'}).end(JSON.stringify(value));};
  if(req.method==='GET'&&url.pathname==='/api/status'){json(200,{name:'EKKK Mini Mixer',version:'1.0.0',platform:'macOS',features:['background-pulse-v1'],localOnly:true});return;}
  if(req.method==='POST'&&url.pathname==='/api/chat') {
   if(!/^application\/json(?:;|$)/i.test(req.headers['content-type']||'')){res.writeHead(415).end();return;}
   const parts=[];let size=0;
   try {for await(const part of req){size+=part.length;if(size>16384){res.writeHead(413).end();req.destroy();return;}parts.push(part);}
    const e=JSON.parse(Buffer.concat(parts).toString('utf8'));if(!validEvent(e)){json(400,{accepted:false});return;}json(200,{accepted:!!receive(e)});
   }catch{if(!res.headersSent)json(400,{accepted:false});}return;
  }
  if(req.method==='GET'&&url.pathname==='/youtube'){res.writeHead(200,{'Content-Type':'text/html; charset=utf-8','Referrer-Policy':'strict-origin-when-cross-origin'}).end(youtube);return;}
  if(req.method==='GET'&&fixture&&fixture[url.pathname]){const [type,body]=fixture[url.pathname];res.writeHead(200,{'Content-Type':type}).end(body);return;}
  res.writeHead(404).end();
 });
 server.requestTimeout=10000;server.headersTimeout=5000;
 const ws=new WebSocketServer({noServer:true,maxPayload:128,handleProtocols:()=> 'ekkk-v1'});
 server.on('upgrade',(req,socket,head)=>{
  const protocols=(req.headers['sec-websocket-protocol']||'').split(',').map(x=>x.trim());
  if(req.url!=='/api/pulse'||!allowedOrigin(req.headers.origin||'')||protocols.length!==2||protocols[0]!=='ekkk-v1'||!verifyToken(protocols[1],token())){socket.end('HTTP/1.1 401 Unauthorized\r\nConnection: close\r\n\r\n');return;}
  ws.handleUpgrade(req,socket,head,client=>{const key=token();const timer=setInterval(()=>{if(key!==token()){client.close();return;}if(client.readyState===1)client.send('{"type":"tick"}');},1000);client.on('close',()=>clearInterval(timer));client.on('error',()=>{});client.send('{"type":"tick"}');});
 });
 await new Promise((resolve,reject)=>{server.once('error',reject);server.listen(port,'127.0.0.1',resolve);});
 return {port:server.address().port,close:()=>new Promise(resolve=>{for(const c of ws.clients)c.terminate();ws.close();server.close(resolve);server.closeAllConnections();})};
}
