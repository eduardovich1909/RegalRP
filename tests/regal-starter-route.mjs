import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
const read=p=>fs.readFileSync(new URL('../'+p,import.meta.url),'utf8');
function setup(){
 const handlers=new Map(),remote=[],calls=[];
 const source=read('src_client/player/npc_dialogs.js');
 const start=source.indexOf('const getNearestPed =');const end=source.indexOf('let UsePedPosition',start);
 assert.ok(start>=0&&end>start);
 const ped={position:{x:10,y:20,z:0}};
 const s={global:{loggedin:true,localplayer:{position:{x:0,y:0}},vdist2:()=>0},questNameToPeds:{npc_zdobich:[ped],npc_granny:[ped]},translateText:x=>x,
 gm:{events:{add:(name,cb)=>handlers.set(name,cb)}},mp:{peds:{exists:()=>true},events:{callRemote:(...args)=>remote.push(args),call:(...args)=>calls.push(args)}}};
 vm.runInNewContext(source.slice(start,end),s);
 return {handlers,remote,calls};
}
test('starter route uses server stage not nearest mentor; latest valid reply only',()=>{
 const {handlers,remote,calls}=setup();const route=handlers.get('client.quest.router');
 route('npc_zdobich');route('npc_zdobich');
 assert.deepEqual(remote,[['server.quest.routeStarter',1],['server.quest.routeStarter',2]]);
 assert.equal(calls.length,0);
 const result=handlers.get('client.quest.routeStarter.result');
 result(1,true,1,2);assert.equal(calls.length,0);
 result(2,true,435.8382,-984.11847);
 assert.deepEqual(calls.at(-1),['createWaypoint',435.8382,-984.11847]);
 const count=calls.length;result(2,true,6,9);assert.equal(calls.length,count);
 route('npc_zdobich');result(3,true,NaN,5);assert.equal(calls.filter(x=>x[0]==='createWaypoint').length,1);
});
test('other quest retains existing route and cancels outstanding starter response',()=>{
 const {handlers,remote,calls}=setup();const route=handlers.get('client.quest.router');
 route('npc_zdobich');route('npc_granny');
 assert.deepEqual(calls.at(-1),['createWaypoint',10,20]);
 handlers.get('client.quest.routeStarter.result')(1,true,1,2);
 assert.deepEqual(calls.at(-1),['createWaypoint',10,20]);
 assert.equal(calls.filter(x=>x[0]==='createWaypoint').length,1);
 assert.equal(remote.length,1);
});
test('server endpoint requires active exact character and uses live NPC coordinates',()=>{
 const q=read('dotnet/resources/NeptuneEvo/Quests/qMain.cs');
 assert.match(q,/\[RemoteEvent\("server.quest.routeStarter"\)\]/);
 const section=q.slice(q.indexOf('[RemoteEvent("server.quest.routeStarter")]'),q.indexOf('[RemoteEvent("server.quest.selectQuest")]'));
 for(const value of ['IsSpawned','IsConnect','GetPlayerByUUID','Zdobich.QuestName','q.Use','StarterQuestRoute.Resolve','DrivingSchool.Position','Zdobich.Position']) assert.ok(section.includes(value),value);
 assert.match(read('dotnet/resources/NeptuneEvo/Quests/Main/Zdobich.cs'),/CreateQuest\("u_m_m_partytarget",\s*Position,/);
});
