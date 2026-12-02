import {test} from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
const source=fs.readFileSync(new URL('../extension/pump.js',import.meta.url),'utf8');
const {tickHiddenLounge}=await import('data:text/javascript,'+encodeURIComponent(source));
function withPage(hidden,multi,run){const oldDoc=globalThis.document,oldApi=globalThis.__api;globalThis.document={hidden};globalThis.__api={multi};try{run();assert.equal(document.hidden,hidden);}finally{globalThis.document=oldDoc;globalThis.__api=oldApi;}}
test('visible lounge keeps its normal render/update cadence',()=>withPage(false,{status:'connected',update(){throw Error('must not call')}},()=>assert.equal(tickHiddenLounge().advanced,false)));
test('hidden lounge uses existing update(0) without changing visibility',()=>{let calls=0;withPage(true,{status:'connected',update(dt){assert.equal(dt,0);calls++;}},()=>assert.equal(tickHiddenLounge().advanced,true));assert.equal(calls,1);});
test('loading/disconnected lounge is not driven',()=>withPage(true,{status:'connecting',update(){throw Error('must not call')}},()=>assert.equal(tickHiddenLounge().waiting,true)));
test('unknown page API fails safely',()=>withPage(true,undefined,()=>assert.equal(tickHiddenLounge().supported,false)));
test('changed page API exceptions do not break future pulse handling',()=>withPage(true,{status:'connected',update(){throw Error('page changed')}},()=>assert.equal(tickHiddenLounge().supported,false)));
