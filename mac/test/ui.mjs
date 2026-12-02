import {createRequire} from 'node:module';
import assert from 'node:assert/strict';
import {pathToFileURL} from 'node:url';
const require=createRequire(new URL('../../tests/package.json',import.meta.url));const {chromium}=require('playwright');
const browser=await chromium.launch({executablePath:process.env.CHROMIUM_PATH,headless:true,args:['--no-sandbox','--autoplay-policy=no-user-gesture-required']});
try{
 const context=await browser.newContext();
 await context.addInitScript(()=>{const listeners={};window.calls=[];window.mockState={master:80,music:60,voice:80,masterMuted:false,musicMuted:false,voiceMuted:false,transparency:0,users:[{key:'id:u',name:'<img src=x onerror=alert(1)>',voice:'F1',volume:80,speed:1,pitch:0,muted:false}],received:0,modelsReady:true,installing:false,modelStatus:'',lastError:'',language:'ko',readOwn:false,topmost:true,ducking:false};window.emit=(name,value)=>listeners[name]?.(value);window.ekkk={on:(name,handler)=>listeners[name]=handler,call:async(method,value)=>{window.calls.push({method,value});if(method==='state')return mockState;if(method==='key')return 'A'.repeat(64);if(method==='patch'){Object.assign(mockState,value);listeners.state?.(mockState);}return null;}};});
 const page=await context.newPage();await page.goto(pathToFileURL(new URL('../ui/index.html',import.meta.url).pathname).href);
 await page.waitForFunction(()=>document.querySelector('#master').value==='80');
 await page.locator('#master-mute').click();assert.equal(await page.locator('#master-mute').textContent(),'×');
 await page.locator('#transparency').fill('100');await page.locator('#transparency').dispatchEvent('input');assert.equal(await page.evaluate(()=>mockState.transparency),100);
 await page.locator('#settings').click();assert.ok(await page.evaluate(()=>calls.some(c=>c.method==='settings')));
 assert.equal(await page.locator('body').textContent().then(t=>t.includes('<img')),false);
 await page.evaluate(()=>emit('speech',{id:'speech-1',user:'id:u',sampleRate:24000,audio:btoa(String.fromCharCode(...new Uint8Array(2400*4))),pitch:0}));
 await page.waitForFunction(()=>calls.some(c=>c.method==='speech-done'&&c.value==='speech-1'));console.log('PASS: main controls, private data separation, transparency request, WebAudio completion');
 const settings=await context.newPage();await settings.goto(pathToFileURL(new URL('../ui/settings.html',import.meta.url).pathname).href);await settings.waitForFunction(()=>document.querySelector('#key').value.length===64);
 assert.equal(await settings.locator('#users img').count(),0);assert.equal(await settings.locator('#users strong').textContent(),'<img src=x onerror=alert(1)>');
 await settings.locator('#users select').selectOption('M3');assert.ok(await settings.evaluate(()=>calls.some(c=>c.method==='user'&&c.value.voice==='M3')));
 await settings.locator('#extension').click();assert.ok(await settings.evaluate(()=>calls.some(c=>c.method==='extension')));
 console.log('PASS: settings key display, nickname escaping, per-user voice edit, extension action');
}finally{await browser.close();}
