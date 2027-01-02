import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import vm from 'node:vm';
const handlers={},rpcs={},calls=[],remote=[],gui=[];
const global={regalUiActor:123,loggedin:true,menuOpened:false,binderFunctions:{},menuCheck(){return this.menuOpened},menuOpen(){this.menuOpened=true},menuClose(){this.menuOpened=false}};
vm.runInNewContext(readFileSync('src_client/player/tablet.js','utf8'),{global,gm:{events:{add:(n,f)=>handlers[n]=f}},rpc:{register:(n,f)=>rpcs[n]=f},mp:{events:{call:(...a)=>calls.push(a),callRemote:(...a)=>remote.push(a)},gui:{emmit:s=>gui.push(s)},game:{controls:{}}}});
const fire=(n,...a)=>handlers[n](...a);
assert.equal(global.binderFunctions.openTablet(),true);
assert.equal(global.isTabletOpen,true);
const first=global.tabletSession;
fire('client.tablet.property.action',first,'loadProperty',true);assert.deepEqual(calls.at(-1),['client.phone.loadProperty',true]);
fire('client.tablet.property.action',first,'house.action','sell');assert.deepEqual(calls.at(-1),['client.phone.house.action','sell']);
const count=calls.length;fire('client.tablet.property.action',first,'anything.remote','secret');assert.equal(calls.length,count);
fire('client.tablet.property.modal',first,true);assert.equal(global.binderFunctions.openTablet(),false);assert.equal(global.isTabletOpen,true);
fire('client.tablet.property.modal',first,false);
// Exact loaded asset and actor, not first owned business or arbitrary destination.
global.regalPropertyReads={'business.getStats':()=>JSON.stringify({id:94,scope:123}),'house.houseData':()=>JSON.stringify({id:128,scope:123})};
fire('client.tablet.property.gps',first,'biz',72);assert.equal(remote.length,0);assert.equal(global.isTabletOpen,true);
fire('client.tablet.property.gps',first,'biz',94);assert.deepEqual(remote.at(-1),['server.tablet.property.waypoint','biz',94]);assert.equal(global.isTabletOpen,false);
assert.equal(global.binderFunctions.openTablet(),true);const second=global.tabletSession;assert.notEqual(second,first);
const count2=calls.length;fire('client.tablet.property.action',first,'house.action','sell');assert.equal(calls.length,count2);
fire('client.tablet.property.taxi',second);assert.deepEqual(calls.at(-1),['client.phone.open','taxi']);assert.equal(global.isTabletOpen,false);
assert.equal(global.binderFunctions.openTablet(),true);const third=global.tabletSession;
global.regalUiActor=456;const count3=calls.length;fire('client.tablet.property.action',third,'house.action','sell');assert.equal(calls.length,count3);
fire('render');assert.equal(global.isTabletOpen,false);
global.isPhoneOpen=true;assert.equal(global.binderFunctions.openTablet(),false);
console.log('PASS tablet session, actor, allowlist, exact GPS target, taxi handoff, Escape and phone exclusion');
// Actual adapters: same-ID reopen cannot accept a delayed previous response.
const g={isTabletOpen:true,regalUiActor:123,getAreaName:()=>'',closeTablet:()=>{}};
for(const [kind,id] of [['house',7],['business',94]]){
 const events={},reads={},remote=[];
 vm.runInNewContext(readFileSync(`src_client/phone/property/${kind}.js`,'utf8'),{global:g,gm:{events:{add:(n,f)=>events[n]=f},discord:()=>{}},rpc:{register:(n,f)=>reads[n]=f},mp:{events:{callRemote:(...a)=>remote.push(a),call:()=>{}},gui:{emmit:()=>{}}},translateText:x=>x});
 const load=events[`client.phone.${kind}.load`],close=events[`client.phone.${kind}.close`];
 const packet=kind==='house'? (req,actor=123)=>events['client.phone.house.init']('[]','[]','{}',JSON.stringify({id,scope:actor,isOwner:true,price:100}),'{}','{}','[]','{}',null,'{}','{}',req):
 (req,actor=123)=>events['client.phone.business.init']('[1,2,100,20,5,0,0,0,50]','[]','[]',id,actor,req);
 const snapshot=()=>JSON.parse(reads[`rpc.phone.${kind}.${kind==='house'?'houseData':'getStats'}`]());
 load(id);const first=remote.at(-1)[2];assert.equal(remote.at(-1)[0],`server.tablet.${kind}.load`);
 packet(first);assert.equal(snapshot().id,id);close();assert.deepEqual(remote.at(-1),[`server.tablet.${kind}.close`,id,first]);load(id);const second=remote.at(-1)[2];assert.notEqual(first,second);
 packet(first);assert.equal(snapshot().id,undefined);packet(second,456);assert.equal(snapshot().id,undefined);packet(second);assert.equal(snapshot().id,id);
 if(kind==='business'){events['client.phone.business.addOrder']('fixture',2);assert.deepEqual(remote.at(-1),['server.tablet.business.addOrder',id,second,'fixture',2]);}
 const n=remote.length;g.regalUiActor=456;if(kind==='business')events['client.phone.business.addOrder']('fixture',2);else events['client.phone.house.action']('sell');assert.equal(remote.length,n,'wrong actor mutation refused');g.regalUiActor=123;
 close();packet(second);assert.equal(snapshot().id,undefined);
}
console.log('PASS native house/business same-object stale responses, wrong actor and scoped writes');
// Execute the actual bind-config handler with minimal fixtures. Do not lose existing personal F9 or explicit unbind.
const bind=readFileSync('src_client/player/bind.js','utf8');const start=bind.indexOf("gm.events.add('loadBindConfig'");const end=bind.indexOf('gm.events.add("client:binder"',start);
const loadSource=bind.slice(start,end);assert.ok(start>=0&&end>start);
let load;const userBinder=Array.from({length:65},()=>({keyCode:0}));const bg={Keys:{VK_F9:120,VK_F2:113,VK_K:75},userBinder};
vm.runInNewContext(loadSource,{global:bg,gm:{events:{add:(_n,f)=>load=f}},binderAvailable:[120,113,75,76],binder:{update:(key,i)=>userBinder[i].keyCode=key},mp:{events:{callRemote:()=>assert.fail('loadBindConfig threw')}}});
load('{}');assert.equal(userBinder[64].keyCode,120);load('{"64":0}');assert.equal(userBinder[64].keyCode,0);load('{"31":120}');assert.equal(userBinder[31].keyCode,120);assert.equal(userBinder[64].keyCode,0);load('{"64":76}');assert.equal(userBinder[64].keyCode,76);
console.log('PASS personalized F9 conflict and explicit tablet unbind survive reload');

// An outgoing transitioned property subview must not unregister its replacement.
const callbackSource=readFileSync('src_cef/src/api/functions.js','utf8').split('export const hasJsonStructure')[0].replace("import { onDestroy } from 'svelte';",'').replace('export const addListernEvent','const addListernEvent')+'\nthis.add=addListernEvent;';
const cleanup=[],w={},context=vm.createContext({window:w,onDestroy:f=>cleanup.push(f)});vm.runInContext(callbackSource,context);
let value=0;context.add('phoneBusinessUpdate',()=>value=1);context.add('phoneBusinessUpdate',()=>value=2);cleanup[0]();w.listernEvent('phoneBusinessUpdate');assert.equal(value,2);cleanup[1]();assert.equal(w.functionList.phoneBusinessUpdate,undefined);
console.log('PASS outgoing property transition cannot remove the newest event listener');
