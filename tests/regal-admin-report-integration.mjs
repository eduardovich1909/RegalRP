import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
// Both production native modules in the SAME context. The game's existing
// menu ownership is modelled, transport replies retain separate request scopes.
const handlers=new Map(), remote=[], scripts=[];
let mode=null, now=10000;
const global={loggedin:true,isAdmin:true,regalUiActor:42,binderFunctions:{
 CharacterMenuActive:()=>mode==='f2', CharacterMenuOpen:()=>{if(!mode)mode='f2';}
},renderName:{'500ms':'tick500','1s':'tick1000'},menuCheck:()=>!!mode,
menuOpen:()=>mode='f6',menuClose:()=>mode=null,closeHelpMenu(){}};
const env={global,gm:{events:{add:(name,fn)=>handlers.set(name,[...(handlers.get(name)||[]),fn])}},
mp:{events:{callRemote:(...args)=>remote.push(args)},gui:{emmit:s=>scripts.push(s)}},
setTimeout:()=>{},Date:{now:()=>now}};
const fire=(name,...args)=>{for(const fn of handlers.get(name)||[])fn(...args)};
for(const path of ['src_client/admin/regal-panel.js','src_client/player/report.js']){
 // Native scripts use their separate CommonJS module scope.
 vm.runInNewContext('(function(){'+fs.readFileSync(path,'utf8')+'\n})()',env);
}
const count=(event)=>remote.filter(r=>r[0]===event).length;
global.binderFunctions.CharacterMenuOpen('Reports');
fire('client.regal.reports.prewarm');fire('client.regal.reports.load');
assert.equal(mode,'f2');assert.equal(count('server.regal.reports.load'),1);
global.binderFunctions.RegalAdminOpen();
assert.equal(count('server.regal.admin.snapshot'),0,'F6 must not steal F2');
const rr=remote.at(-1)[2];mode=null;fire('tick1000');
global.binderFunctions.RegalAdminOpen();
const ar=remote.at(-1)[1];
fire('client.regal.admin.snapshot',JSON.stringify({code:'ready',request:ar,scope:'scope42',actor:{uuid:42,rank:3},players:[],staff:[],vehicles:[],actions:['world.lights']}));
assert.equal(mode,'f6');
const n=scripts.length;
fire('client.regal.reports.result',42,rr,JSON.stringify({staff:true,own:[],queue:[]}));
assert.equal(scripts.length,n,'late F2 response must not appear in F6');
fire('client.regal.reports.load');assert.equal(count('server.regal.reports.load'),1);
global.binderFunctions.RegalAdminClose();assert.equal(mode,null);
assert.deepEqual(remote.at(-1),['server.regal.admin.close','scope42']);
global.isAdmin=false;global.binderFunctions.RegalAdminOpen();assert.equal(count('server.regal.admin.snapshot'),1);
global.binderFunctions.CharacterMenuOpen('Reports');fire('client.regal.reports.load');
assert.equal(count('server.regal.reports.load'),2,'non-admin still has F2 reports');
global.regalUiActor=43;fire('client.character.selection.accepted',43);
fire('client.regal.reports.result',42,remote.at(-1)[2],JSON.stringify({staff:true,own:[],queue:[]}));
assert(scripts.at(-1).includes('unavailable'));
console.log('PASS combined F6/F2 ownership, stale response isolation, role and character change');
