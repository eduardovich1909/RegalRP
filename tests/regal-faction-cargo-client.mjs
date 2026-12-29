import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
const events={},calls=[];
const state={menuCheck:()=>false,menuOpen:()=>{},menuClose:()=>{},input:{set:(...a)=>calls.push(['input',...a])}};
vm.runInNewContext(fs.readFileSync('src_client/fractions/mats.js','utf8'),{
 gm:{events:{add:(n,f)=>events[n]=f}},mp:{gui:{emmit:()=>{}},events:{callRemote:(...a)=>calls.push(a)}},global:state,translateText:s=>s
});
const first='a'.repeat(32),second='b'.repeat(32);
events.matsOpen(true,false,first);events.matsL(1);
assert.deepEqual(calls.splice(0),[['server.fraccargo.draft',first,1,1]]);
events.matsL(1);assert.deepEqual(calls.splice(0),[]);
events.matsOpen(false,false,second);events.matsU(3);assert.deepEqual(calls.splice(0),[['server.fraccargo.draft',second,2,2]]);
events.matsOpen(false,true,first);events.matsU(4);assert.deepEqual(calls.splice(0),[['server.fraccargo.draft',first,3,2]]);
events.matsOpen(false,false,first);events.matsU(0);assert.deepEqual(calls.splice(0),[['server.fraccargo.cancel',first]]);
events.matsOpen(false,false,'');events.matsL(3);assert.deepEqual(calls.splice(0),[]);
events.matsOpen(false,false,first);events.matsOpen(false,false,second);assert.deepEqual(calls.splice(0),[['server.fraccargo.cancel',first]]);
events.matsL(2);assert.deepEqual(calls.splice(0),[['server.fraccargo.draft',second,1,1]]);
console.log('Faction cargo native client bridge: passed');
