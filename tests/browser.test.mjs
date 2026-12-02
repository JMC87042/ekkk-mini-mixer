import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import http from 'node:http';
import os from 'node:os';
import {chromium} from 'playwright';
import {WebSocketServer} from 'ws';
const ext=path.resolve(new URL('../extension',import.meta.url).pathname);
const token='A'.repeat(64),events=[];
const fixture=fs.readFileSync(path.join(ext,'fixture.html'));
const server=http.createServer(async(req,res)=>{
 res.setHeader('Access-Control-Allow-Origin','*');res.setHeader('Access-Control-Allow-Headers','Content-Type,X-Ekkk-Token');
 if(req.method==='OPTIONS'){res.end();return;}
 if(req.url==='/fixture'){res.setHeader('Content-Type','text/html');res.end(fixture);return;}
 if(req.url==='/fixture.js'){res.setHeader('Content-Type','text/javascript');res.end(fs.readFileSync(path.join(ext,'fixture.js')));return;}
 if(req.headers['x-ekkk-token']!==token){res.writeHead(401);res.end();return;}
 if(req.url==='/api/status'){res.setHeader('Content-Type','application/json');res.end('{"features":["background-pulse-v1"]}');return;}
 if(req.url==='/api/chat'){let body='';for await(const chunk of req)body+=chunk;events.push(JSON.parse(body));res.setHeader('Content-Type','application/json');res.end('{"accepted":true}');return;}
 res.writeHead(404);res.end();
});
const websocket=new WebSocketServer({noServer:true,handleProtocols:protocols=>protocols.has('ekkk-v1')?'ekkk-v1':false});
server.on('upgrade',(req,socket,head)=>{
 const protocols=String(req.headers['sec-websocket-protocol']||'').split(',').map(x=>x.trim());
 if(req.url!=='/api/pulse'||protocols[0]!=='ekkk-v1'||protocols[1]!==token){socket.end('HTTP/1.1 401 Unauthorized\r\n\r\n');return;}
 websocket.handleUpgrade(req,socket,head,ws=>{
  const timer=setInterval(()=>{if(ws.readyState===1)ws.send('{"type":"tick"}');},100);timer.unref();ws.on('close',()=>clearInterval(timer));
 });
});
await new Promise(resolve=>server.listen(18764,'127.0.0.1',resolve));
const profile=fs.mkdtempSync(path.join(os.tmpdir(),'ekkk-chromium-'));
let context;
try {
 context=await chromium.launchPersistentContext(profile,{executablePath:process.env.CHROMIUM_PATH||'/usr/lib/chromium/chromium',headless:true,ignoreDefaultArgs:['--disable-extensions'],args:['--no-sandbox',`--disable-extensions-except=${ext}`,`--load-extension=${ext}`]});
 let worker=context.serviceWorkers()[0]||await context.waitForEvent('serviceworker');
 const extensionId=new URL(worker.url()).host;
 const page=await context.newPage();await page.goto('http://127.0.0.1:18764/fixture');
 const tabId=await worker.evaluate(async()=>{const tabs=await chrome.tabs.query({url:'http://127.0.0.1:18764/fixture'});return tabs[0].id;});
 await worker.evaluate(async({token,tabId})=>chrome.storage.local.set({token,tabId,enabled:true}),{token,tabId});
 await page.waitForTimeout(1700);assert.equal(events.length,0);console.log('PASS: Real Chromium MV3 skips initial history');
 await page.locator('#send').click();await page.waitForTimeout(500);assert.equal(events.length,1);assert.equal(events[0].userId,'account:테스트 사용자');console.log('PASS: Real content script → service worker → authenticated HTTP relay');
 await page.locator('#send').click();await page.waitForTimeout(500);assert.equal(events.length,2);assert.notEqual(events[0].messageId,events[1].messageId);console.log('PASS: Real repeated sentence has distinct message IDs');
 await page.locator('#system').click();await page.waitForTimeout(300);assert.equal(events.length,2);console.log('PASS: Real observer skips system messages');
 const second=await context.newPage();await second.goto('http://127.0.0.1:18764/fixture');await second.waitForTimeout(1700);await second.locator('#send').click();await second.waitForTimeout(500);assert.equal(events.length,2);console.log('PASS: Non-selected second tab does not relay');
 // Model the inspected EKKK queue: it only reaches the DOM when multi.update runs.
 await page.evaluate(()=>{window.pendingLounge=[];window.__api={multi:{status:'connected',update(dt){if(dt!==0)throw Error('Unexpected dt');for(const text of pendingLounge.splice(0)){document.querySelector('#text').value=text;document.querySelector('#send').click();}}}};});
 await second.bringToFront();
 // Override only in the test fixture; product code never overrides document.hidden.
 await page.evaluate(()=>Object.defineProperty(document,'hidden',{configurable:true,get:()=>true}));
 await page.evaluate(()=>pendingLounge.push('background-event'));
 await page.waitForTimeout(1800);assert.equal(events.length,3);assert.equal(events[2].text,'background-event');console.log('PASS: Inactive selected source drains queued lounge messages through native WebSocket pulses');
 const cdp=await context.newCDPSession(page);const {windowId}=await cdp.send('Browser.getWindowForTarget');
 await cdp.send('Browser.setWindowBounds',{windowId,bounds:{windowState:'minimized'}});
 assert.equal((await cdp.send('Browser.getWindowBounds',{windowId})).bounds.windowState,'minimized');
 await page.evaluate(()=>pendingLounge.push('minimized-event'));await page.waitForTimeout(1800);
 assert.equal(events.length,4);assert.equal(events[3].text,'minimized-event');console.log('PASS: Minimized Chromium window keeps background pulse chat relay');
 await cdp.send('Browser.setWindowBounds',{windowId,bounds:{windowState:'normal'}});
 const guarded=await worker.evaluate(async tabId=>(await chrome.tabs.get(tabId)).autoDiscardable,tabId);assert.equal(guarded,false);console.log('PASS: Only selected source is protected from automatic discard');
 await worker.evaluate(async()=>chrome.storage.local.set({enabled:false,tabId:null}));
 await page.waitForTimeout(300);
 const restored=await worker.evaluate(async tabId=>(await chrome.tabs.get(tabId)).autoDiscardable,tabId);assert.equal(restored,true);console.log('PASS: Stopping connection restores the source tab discard preference');
 await worker.evaluate(async()=>chrome.storage.local.set({enabled:false}));await page.locator('#send').click();await page.waitForTimeout(300);assert.equal(events.length,4);console.log('PASS: Disable switch stops relay');
 const popup=await context.newPage();await popup.goto(`chrome-extension://${extensionId}/popup.html`);await popup.waitForTimeout(200);assert.equal(await popup.locator('#token').inputValue(),token);await popup.screenshot({path:process.env.EKKK_SCREENSHOT||path.join(profile,'popup.png')});console.log('PASS: Extension popup loads with saved pairing state');
 await popup.evaluate(tabId=>{chrome.tabs.query=async()=>[{id:tabId,url:'http://127.0.0.1:18764/fixture'}];},tabId);
 await worker.evaluate(async tabId=>{await chrome.scripting.executeScript({target:{tabId},func:()=>globalThis.__ekkkMixerObserver?.dispose()});},tabId);
 await popup.locator('#connect').click();await popup.waitForTimeout(500);
 assert.equal(await worker.evaluate(async()=>(await chrome.storage.local.get('enabled')).enabled),true);console.log('PASS: Popup connect sends an authenticated runtime request to the module worker');
 const countBeforeReconnect=events.length;
 await page.locator('#send').click();await page.waitForTimeout(400);assert.equal(events.length,countBeforeReconnect+1);console.log('PASS: Connect repairs a missing content observer without lounge reload');
 await popup.locator('#connect').click();await popup.waitForTimeout(300);await page.locator('#send').click();await page.waitForTimeout(400);assert.equal(events.length,countBeforeReconnect+2);console.log('PASS: Repeated connect does not duplicate the content observer');
 await popup.locator('#stop').click();await popup.waitForTimeout(300);
 assert.equal(await worker.evaluate(async()=>(await chrome.storage.local.get('enabled')).enabled),false);console.log('PASS: Popup stop closes its background connection');
 await popup.locator('#token').fill('B'.repeat(64));await popup.locator('#connect').click();await popup.waitForTimeout(400);assert.match(await popup.locator('#status').textContent(),/연결 키가 다릅니다/);assert.equal(await worker.evaluate(async()=>(await chrome.storage.local.get('enabled')).enabled),false);console.log('PASS: Wrong key displays a precise error without activating a broken connection');
 // Verify official IFrame API commands with a deterministic API stub; this does not validate YouTube service playback.
 const youtube=await context.newPage();await youtube.route('https://www.youtube.com/iframe_api',route=>route.fulfill({contentType:'text/javascript',body:`window.calls=[];window.YT={Player:class{constructor(id,opts){setTimeout(()=>opts.events.onReady(),0)}playVideo(){calls.push('play')}pauseVideo(){calls.push('pause')}setVolume(v){calls.push(['volume',v])}seekTo(v){calls.push(['seek',v])}getCurrentTime(){return 1}getDuration(){return 3}getVideoData(){return{title:'stub'}}}};onYouTubeIframeAPIReady();`}));
 await youtube.goto('http://127.0.0.1:18764/fixture');await youtube.setContent(fs.readFileSync(new URL('../src/Ekkk.App/youtube.html',import.meta.url),'utf8').replace("const id=new URLSearchParams(location.search).get('v');","const id='abcdefghijk';"));await youtube.waitForTimeout(200);
 await youtube.evaluate(()=>{ekkkCommand('playVideo');ekkkCommand('pauseVideo');ekkkCommand('setVolume',35);ekkkCommand('seekTo',2);});assert.deepEqual(await youtube.evaluate(()=>calls),[['volume',100],'play','pause',['volume',35],['seek',2]]);console.log('PASS: Official IFrame API command wiring (stub only; live YouTube unverified)');
 await youtube.locator('#start').click();assert.equal(await youtube.evaluate(()=>calls.at(-1)),'play');console.log('PASS: In-page play button sends a browser user-gesture play request');
 const early=await context.newPage();await early.route('https://www.youtube.com/iframe_api',route=>route.fulfill({contentType:'text/javascript',body:`window.calls=[];window.YT={Player:class{constructor(id,opts){setTimeout(()=>opts.events.onReady(),700)}playVideo(){calls.push('play')}setVolume(v){calls.push(['volume',v])}}};onYouTubeIframeAPIReady();`}));
 await early.goto('http://127.0.0.1:18764/fixture');await early.setContent(fs.readFileSync(new URL('../src/Ekkk.App/youtube.html',import.meta.url),'utf8').replace("const id=new URLSearchParams(location.search).get('v');","const id='abcdefghijk';"));await early.evaluate(()=>ekkkCommand('playVideo'));await early.waitForTimeout(900);assert.deepEqual(await early.evaluate(()=>calls),[['volume',100],'play']);console.log('PASS: Play request made before player readiness is retained');
 const blank=await context.newPage();let blankApiRequests=0;
 await blank.route('https://www.youtube.com/iframe_api',route=>{blankApiRequests++;return route.abort();});
 await blank.goto('http://127.0.0.1:18764/fixture');await blank.setContent(fs.readFileSync(new URL('../src/Ekkk.App/youtube.html',import.meta.url),'utf8'));await blank.waitForTimeout(150);
 assert.equal(await blank.locator('#player').getAttribute('class'),'empty');assert.equal(blankApiRequests,0);console.log('PASS: Empty YouTube player shows URL hint without loading external API');
 console.log('RESULT: 20 browser checks passed');
}finally{await context?.close();for(const client of websocket.clients)client.terminate();websocket.close();server.close();fs.rmSync(profile,{recursive:true,force:true});}
