import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
const handlers=new Map(),remote=[],scripts=[];
let mode='f2',now=10000;
const global={loggedin:true,isAdmin:true,regalUiActor:77,binderFunctions:{
 CharacterMenuActive:()=>mode==='f2',CharacterMenuOpen:()=>{if(!mode)mode='f2';}
},renderName:{'500ms':'tick500','1s':'tick1000'},menuCheck:()=>!!mode,
menuOpen:()=>mode='f6',menuClose:()=>mode=null,closeHelpMenu(){}};
const ctx={global,gm:{events:{add:(name,fn)=>handlers.set(name,[...(handlers.get(name)||[]),fn])},discord:()=>{}},rpc:{register:()=>{}},
mp:{events:{callRemote:(...a)=>remote.push(a)},gui:{emmit:s=>scripts.push(s)}},translateText:x=>x,setTimeout:()=>{},clearTimeout:()=>{},Date:{now:()=>now}};
const fire=(name,...args)=>{for(const fn of handlers.get(name)||[])fn(...args)};
for(const path of ['src_client/admin/regal-panel.js','src_client/player/report.js','src_client/player/donatemenu.js','src_client/player/sim-change.js']){
 vm.runInNewContext('(function(){'+fs.readFileSync(path,'utf8')+'\n})()',ctx);
}
const count=event=>remote.filter(r=>r[0]===event).length;
const modal='a'.repeat(32),token='b'.repeat(32);
fire('client.regal.simChange.modal',modal,77,true);fire('client.regal.simChange.quote',modal,77,'123');
assert.equal(count('server.donate.simChange.quote'),0,'arbitrary F2 page cannot initiate paid SIM');
const premium=Array.from({length:5},(_,i)=>({Price:500+i,GiveMoney:100,GiveRb:5}));
const price=Array.from({length:11},(_,i)=>500+i),list=Array.from({length:11},()=>['Предмет']);
const payload=[premium,price,list,[['Кейсы','case',[4]]],[[4,123,'case','Кейс','Описание',[['Предмет','kit',0,1,'']],254]]].map(JSON.stringify);
fire('client.donate.f2.load',77);fire('client.donate.f2.init',1,77,...payload);
fire('client.donate.f2.popup',true);
fire('client.regal.simChange.modal',modal,77,true);fire('client.regal.simChange.quote',modal,77,'123');
assert.deepEqual(remote.at(-1),['server.donate.simChange.quote',123,1,77]);
fire('client.donate.simChange.quote',1,77,123,5000,token,'available');
global.binderFunctions.RegalAdminOpen();assert.equal(count('server.regal.admin.snapshot'),0,'F6 cannot steal active F2');
assert.equal(global.binderFunctions.StoreF2Escape(),true);
assert.deepEqual(remote.at(-1),['server.donate.simChange.cancel',token,77],'Escape native cancels quote before CEF callback');
fire('client.regal.simChange.confirm',modal,77,1,123);assert.equal(count('server.donate.simChange.confirm'),0);
assert.equal(global.binderFunctions.StoreF2Escape(),false);
fire('client.donate.f2.cancel');fire('client.regal.reports.load');
assert.equal(count('server.regal.reports.load'),1,'Reports remains in F2');
mode=null;fire('tick1000');global.binderFunctions.RegalAdminOpen();
const request=remote.find(r=>r[0]==='server.regal.admin.snapshot')[1];
fire('client.regal.admin.snapshot',JSON.stringify({code:'ready',request,scope:'scope77',actor:{uuid:77,rank:3},players:[],staff:[],vehicles:[],actions:[]}));
assert.equal(mode,'f6');
fire('client.regal.simChange.modal',modal,77,true);fire('client.regal.simChange.quote',modal,77,'123');assert.equal(count('server.donate.simChange.quote'),1,'F6 cannot initiate Store purchases');
global.binderFunctions.RegalAdminClose();assert.equal(mode,null);
console.log('PASS all four production modules: F6 exclusive, F2 report/store scope, immediate SIM cancellation on native ESC');
