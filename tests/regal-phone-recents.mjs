import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
const source=fs.readFileSync(new URL('../src_client/phone/recents.js',import.meta.url),'utf8');
function boot() {
 const events=new Map(),rpcs=new Map(),remote=[];
 const s={phoneData:{},gm:{events:{add:(n,f)=>events.set(n,f)}},rpc:{register:(n,f)=>rpcs.set(n,f)},mp:{events:{callRemote:(...v)=>remote.push(v)}},global:{getContact:number=>({Name:String(number),Number:number})}};
 vm.runInNewContext(source,s);return {events,rpcs,remote,rows:()=>JSON.parse(rpcs.get('rpc.phone.getRecents')())};
}
const at='2026-12-31T12:00:00';
const next='2026-12-31T12:01:00';
test('SIM initialisation replaces previous list; invalid input becomes empty',()=>{
 const b=boot();b.events.get('client.phone.initRecents')(JSON.stringify([[101,at,true,0],[102,at,false,1]]));
 assert.equal(b.rows().length,2);
 b.events.get('client.phone.initRecents')(JSON.stringify([[103,next,true,12]]));
 assert.deepEqual(b.rows().map(x=>x.Number),[103]);
 b.events.get('client.phone.initRecents')('{oops');assert.equal(b.rows().length,0);
});
test('recent list retains latest 35 exact contacts and drops oldest, not newest',()=>{
 const b=boot();for(let i=0;i<36;i++)b.events.get('client.phone.addRecent')(1000+i,true,JSON.stringify(at),0);
 assert.equal(b.rows().length,35);
 assert.equal(b.rows()[0].Number,1035);
 assert.equal(b.rows().at(-1).Number,1001);
 b.events.get('client.phone.addRecent')(1010,false,JSON.stringify(next),-1);
 assert.equal(b.rows()[0].Number,1010);assert.equal(b.rows().length,35);
});
test('exact completion cannot mutate a different number or newer call',()=>{
 const b=boot();
 b.events.get('client.phone.addRecent')(1001,false,JSON.stringify(at),-1);
 b.events.get('client.phone.addRecent')(1002,true,JSON.stringify(next),-1);
 b.events.get('client.phone.updateRecent')(1001,JSON.stringify(at),120);
 assert.equal(b.rows().find(x=>x.Number===1001).duration,120);
 assert.equal(b.rows().find(x=>x.Number===1002).duration,-1);
 b.events.get('client.phone.addRecent')(1001,true,JSON.stringify(next),-1);
 b.events.get('client.phone.updateRecent')(1001,JSON.stringify(at),0);
 assert.equal(b.rows()[0].duration,-1);
});
