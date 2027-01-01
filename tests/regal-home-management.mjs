import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import vm from 'node:vm';
const handlers={},rpcs={},remote=[],emitted=[],local=[];
vm.runInNewContext(readFileSync(new URL('../src_client/phone/property/house.js',import.meta.url),'utf8'),{gm:{events:{add:(n,f)=>handlers[n]=f},discord:()=>{}},rpc:{register:(n,f)=>rpcs[n]=f},mp:{gui:{emmit:s=>emitted.push(s)},events:{callRemote:(...args)=>remote.push(args),call:(...args)=>local.push(args)}},global:{getAreaName:()=>''},translateText:x=>x});
const event=name=>handlers['client.phone.house.'+name];
const token='a'.repeat(32), second='b'.repeat(32), owner={id:1000,scope:123,isOwner:true,price:240000,sellPrice:96000};
const rooms={Alex_Morgan:{Date:'2026-12-30T18:25:00Z',isFurniture:false,isPark:true}};
const offers={Alex_Morgan:{isFurniture:token,isPark:second,dell:token}};
const json=JSON.stringify;
const init=(data=owner)=>event('init')(json(['roommates','upgrades','removeall','sell']),'[]',json(rooms),json(data),'{}','{}','[]',json({'1':token,'2':second}),null,'{}',json(offers));
const snapshot=()=>JSON.parse(rpcs['rpc.phone.house.snapshot']());
event('load')(1000);init({...owner,id:999});assert.equal(snapshot().houseData.id,undefined);
init();assert.deepEqual(snapshot().residentActions,{Alex_Morgan:['isPark','isFurniture','dell']});assert.deepEqual(snapshot().upgradeActions,[1,2]);assert.equal(json(snapshot()).includes(token),false,'do not leak server token to CEF');
remote.length=0;event('rAccess')('Alex_Morgan','isFurniture');assert.deepEqual(remote,[['server.house.resident.confirm',token,'Alex_Morgan','isFurniture']]);assert.equal(snapshot().residentsData.Alex_Morgan.isFurniture,false,'no optimistic toggle');assert.equal(snapshot().residentPending,true);
event('rAccess')('Alex_Morgan','isPark');assert.equal(remote.length,1,'no concurrent resident action');
event('residents.update')(json({...rooms,Alex_Morgan:{...rooms.Alex_Morgan,isFurniture:true}}),json(offers),999,123,token,true);assert.equal(snapshot().residentsData.Alex_Morgan.isFurniture,false,'reject wrong house');
event('residents.update')(json({...rooms,Alex_Morgan:{...rooms.Alex_Morgan,isFurniture:true}}),json(offers),1000,123,second,true);assert.equal(snapshot().residentsData.Alex_Morgan.isFurniture,false,'reject wrong request');
event('residents.update')(json({...rooms,Alex_Morgan:{...rooms.Alex_Morgan,isFurniture:true}}),json(offers),1000,123,token,true);assert.equal(snapshot().residentsData.Alex_Morgan.isFurniture,true);
event('rDell')('Alex_Morgan');assert.equal(local.some(x=>x[0]==='client.phone.close'),false,'eviction result stays on phone');assert.ok(snapshot().residentsData.Alex_Morgan);
event('residents.update')(json(rooms),json(offers),1000,123,token,false);assert.ok(snapshot().residentsData.Alex_Morgan);assert.equal(snapshot().residentResult,false);
event('rDell')('Alex_Morgan');event('residents.update')('{}','{}',1000,123,token,true);assert.deepEqual(snapshot().residentsData,{});
event('close')();event('residents.update')(json(rooms),json(offers),1000,123,token,true);assert.deepEqual(snapshot().residentsData,{});assert.deepEqual(snapshot().residentActions,{});
// A timeout does not reuse an offer; explicit close/load refreshes the same scope.
// A late reply for the abandoned request must never overwrite freshly loaded data.
event('load')(1000);init();event('rAccess')('Alex_Morgan','isFurniture');assert.equal(snapshot().residentPending,true);
event('close')();event('load')(1000);init();assert.equal(snapshot().residentPending,false);
event('residents.update')(json({...rooms,Alex_Morgan:{...rooms.Alex_Morgan,isFurniture:true}}),json(offers),1000,123,token,true);
assert.equal(snapshot().residentsData.Alex_Morgan.isFurniture,false,'late abandoned request rejected');

// Keep existing native action semantics when close synchronously tears down the scope.
event('load')(1000);init();remote.length=0;event('fBuy')('Домашняя аптечка');assert.deepEqual(remote,[['server.house.upgrade.confirm',1,token]]);
event('load')(1000);event('init')('["leavehouse"]','[]','{}',json({...owner,isOwner:false}),'{}','{}','[]','{}',null,'{}',json({'$self':{leave:token}}));remote.length=0;event('action')('leavehouse');assert.deepEqual(remote,[['server.house.resident.leave',token]]);
console.log('PASS home native scoped snapshot, authority-only updates, permission gating, stale/close rejection');
const confirmHandlers={},confirmEmits=[],confirmRemote=[];
const confirmContext=vm.createContext({global:{menuOpened:false,menuOpen:()=>{},menuClose:()=>{}},gm:{events:{add:(n,f)=>confirmHandlers[n]=f},discord:()=>{}},mp:{gui:{emmit:s=>confirmEmits.push(s),cursor:{}},events:{callRemote:(...args)=>confirmRemote.push(args),call:()=>{}}},translateText:x=>x});
vm.runInContext(readFileSync(new URL('../src_client/player/confirm.js',import.meta.url),'utf8'),confirmContext);
confirmHandlers.openDialog('HouseGov:'+token,'Server-issued amount',1000,96000);
assert.ok(confirmEmits.at(-1).includes('"houseSale":{"id":1000,"amount":96000}'));
assert.equal(confirmEmits.at(-1).includes(token),false);
confirmHandlers['client:OnDialogCallback'](true);confirmHandlers['client:OnDialogCallback'](true);
assert.deepEqual(confirmRemote,[['dialogCallback','HouseGov:'+token,true]],'exact existing sale token consumed once');
confirmHandlers.openDialog('anotherAction','Generic prompt');
assert.ok(confirmEmits.at(-1).includes('"houseSale":null'));
confirmHandlers['client:OnDialogCallback'](false);
assert.deepEqual(confirmRemote.at(-1),['dialogCallback','anotherAction',false]);
console.log('PASS government sale structured quote and existing token callback, legacy dialogs preserved');
