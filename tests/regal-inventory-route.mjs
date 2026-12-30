import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import vm from 'node:vm';
const source=readFileSync(new URL('../src_client/inventory/index.js',import.meta.url),'utf8');
const events=new Map(), emmits=[], remotes=[], windowEvents=[];
let opened=false, opens=0, closes=0, selectedRoute='';
const global={loggedin:true, binderFunctions:{},renderName:{'500ms':'timer'},menuCheck:()=>opened,
 menuOpen:()=>{opened=true;opens++;},menuClose:()=>{opened=false;closes++;},
 localplayer:{position:{x:0,y:0,z:0},vehicle:null,getHealth:()=>170,getArmour:()=>52},wait:()=>Promise.resolve()};
const previewWindow={router:{updateStatic:r=>selectedRoute=r,setHud:()=>selectedRoute='hud'},
    events:{callEvent:(...v)=>windowEvents.push(v)},gameMenuView:p=>windowEvents.push(['page',p]),accountStore:{otherStatsData:data=>windowEvents.push(["otherStats",data])}};
const context=vm.createContext({global,window:previewWindow,require:()=>{},translateText:x=>x,
 gm:{events:{add:(name,fn)=>events.set(name,fn)},discord:()=>{}},
 mp:{events:{callRemote:(...args)=>remotes.push(args),call:()=>{}},
     objects:{forEachInStreamRangeItems:()=>{},exists:()=>true},
     gui:{emmit:src=>{emmits.push(src);vm.runInContext(src,context);}},game:{gameplay:{}}},
 console});
vm.runInContext(source,context,{filename:'src_client/inventory/index.js'});
const binder=global.binderFunctions;
binder.InventoryOpen();
assert.equal(selectedRoute,'PlayerInventory');
assert.equal(opens,1);
assert.ok(windowEvents.some(e=>e[0]==='cef.inventory.Vitals'&&e[1]===70&&e[2]===52));
const activeRequest=remotes.find(e=>e[0]==='server.gamemenu.inventory.active');
assert.ok(activeRequest&&Number.isSafeInteger(activeRequest[1]));
events.get('client.inventory.ActiveItem')(activeRequest[1],1,101);
assert.ok(windowEvents.some(e=>e[0]==='cef.inventory.ActiveItem'&&e[1]===1&&e[2]===101));
const activeEvents=windowEvents.filter(e=>e[0]==='cef.inventory.ActiveItem').length;
events.get('client.inventory.ActiveItem')(activeRequest[1]+1,2,102);
assert.equal(windowEvents.filter(e=>e[0]==='cef.inventory.ActiveItem').length,activeEvents,'unmatched active snapshot ignored');
assert.equal(windowEvents.filter(e=>e[0]==='page').length,0);
global.myStats=true;
const beforeStats=remotes.filter(e=>e[0]==='server.gamemenu.updatestats').length;
binder.CharacterMenuOpen();
assert.ok(windowEvents.some(e=>e[0]==='otherStats'&&e[1]==='{}'));
assert.equal(remotes.filter(e=>e[0]==='server.gamemenu.updatestats').length,beforeStats+1);
assert.equal(selectedRoute,'PlayerGameMenu');
assert.ok(windowEvents.some(e=>e[0]==='page'&&e[1]==='Stats'));
assert.equal(opens,1,'switching must not acquire twice');
assert.equal(remotes.filter(e=>e[0]==='server.gamemenu.inventory.close').length,1);
binder.CharacterMenuOpen('Fractions');
assert.equal(selectedRoute,'PlayerGameMenu');
assert.ok(windowEvents.some(e=>e[0]==='page'&&e[1]==='Fractions'));
binder.InventoryOpen();
assert.equal(selectedRoute,'PlayerInventory');
assert.equal(opens,1);
binder.InventoryOpen();
assert.equal(selectedRoute,'hud');
assert.equal(closes,1);
binder.CharacterMenuOpen();
assert.equal(selectedRoute,'PlayerGameMenu');
events.get('client.inventory.InitTradeData')("O'Brian",'aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa');
assert.equal(selectedRoute,'PlayerInventory','external trade opens actual inventory from F2');
assert.equal(opens,2);
assert.ok(windowEvents.some(e=>e[0]==='cef.inventory.InitTradeData'&&e[1]==="O'Brian"));
const inventoryPayload=JSON.stringify({inventory:[{ItemId:5,Index:0,Count:1,Data:"O'Brian"}]});
events.get('client.inventory.InitData')(inventoryPayload,true);
assert.ok(windowEvents.some(e=>e[0]==='cef.inventory.InitData'&&e[1]===inventoryPayload&&e[2]===true),'apostrophe-safe actual inventory payload');
events.get('client.inventory.Open')();
await Promise.resolve(); await Promise.resolve();
assert.equal(selectedRoute,'PlayerInventory','server-open is idempotent and never toggles a visible inventory closed');
events.get('client.gamemenu.inventory.move')('inventory',0,'inventory',14,41);
assert.deepEqual(remotes.at(-1),['server.gamemenu.inventory.move','inventory',0,'inventory',14,41]);
events.get('client.gamemenu.inventory.move.stack')('inventory',0,'backpack',1,2,42);
assert.deepEqual(remotes.at(-1),['server.gamemenu.inventory.move.stack','inventory',0,'backpack',1,2,42]);
assert.equal(typeof events.get('client.inventory.MoveDone'),'function');
events.get('client.inventory.MoveDone')(41);
events.get('client.inventory.resync')(43);assert.deepEqual(remotes.at(-1),['server.gamemenu.inventory.resync',43]);
assert.ok(windowEvents.some(e=>e[0]==='cef.inventory.MoveDone'&&e[1]===41));
binder.GameMenuClose();
assert.equal(selectedRoute,'hud');
assert.ok(!remotes.some(e=>e[0]==='client_trycatch'),JSON.stringify(remotes));
console.log('PASS I inventory only; F2 separate; direct faction route; safe trade and item payload; vitals; idempotent server-open; one native menu lifecycle');

const cs=readFileSync(new URL('../dotnet/resources/NeptuneEvo/Chars/Events.cs',import.meta.url),'utf8');
assert.match(cs,/Repository\.ItemsMove\(player,[^;]+;[\s\S]*?finally \{ CompleteInventoryMove\(player,request\); \}/);
assert.match(cs,/Repository\.isBackpackItemsData\(player,true\);\s+CompleteInventoryMove\(player,request\);/);
assert.match(cs,/InventoryAccess\.CanRead\(player,"inventory",0\)/);

const limitSource=readFileSync(new URL('../dotnet/resources/NeptuneEvo/Chars/Repository.cs',import.meta.url),'utf8');
assert.match(limitSource,/public const int MaxSlotsInventory = 100;/);
assert.match(limitSource,/public const int QuickSlotCount = 3;/);
const access=readFileSync(new URL('../dotnet/resources/NeptuneEvo/Chars/InventoryAccess.cs',import.meta.url),'utf8');
assert.match(access,/slot==Repository.QuickSlotCount\)return false/);
const fast=readFileSync(new URL('../dotnet/resources/NeptuneEvo/Core/WeaponRepository.cs',import.meta.url),'utf8');
assert.match(fast,/key==Chars.Repository.QuickSlotCount/);
