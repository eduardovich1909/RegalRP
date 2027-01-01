import assert from 'node:assert/strict';
import fs from 'node:fs';
import { createRequire } from 'node:module';
const require=createRequire(import.meta.url);
const {VehicleHudTelemetry,tankCapacity}=require('../src_client/vehicle/hudTelemetry.js');
const server=fs.readFileSync('dotnet/resources/NeptuneEvo/Core/Vehicle.cs','utf8');
const capacityBody=server.split('VehicleTank = new Dictionary<int, int>()')[1].split('};')[0];
for(const match of capacityBody.matchAll(/\{\s*(-?\d+)\s*,\s*(\d+)\s*\}/g)){
 const [,cls,cap]=match;assert.equal(tankCapacity(Number(cls)),Number(cap),`class ${cls}`);
}
assert.equal(tankCapacity(21),110);
assert.match(fs.readFileSync('dotnet/resources/NeptuneEvo/Core/VehicleSync.cs','utf8'),/MaxPetrol = .*VehicleTank.* : 110,/);
assert.match(fs.readFileSync('dotnet/resources/NeptuneEvo/VehicleData/LocalData/Models/DoorState.cs','utf8'),/DoorClosed,\s*DoorOpen,\s*DoorBroken,/);
assert.match(fs.readFileSync('src_client/player/bind.js','utf8'),/\{\/\/53\s+title:.*?ремень безопасности.*?function: "onBelt"/s);
assert.match(fs.readFileSync('src_cef/src/views/player/hudevo/elements/speedometr.svelte','utf8'),/keys\[53\]/);
assert.doesNotMatch(fs.readFileSync('src_client/vehicle/hudTelemetry.js','utf8'),/callRemote|server\.vehicle\.updateMileage|TaxiPay/);

const car=(id,model=1)=>({
 handle:id,remoteId:id,model,position:{x:0,y:0,z:0},gear:3,_class:2,_speed:20,_fuel:80,_engine:true,_lock:1,_doors:'[0,1,0,0,0,0]',_lights:{lightsOn:1,highbeamsOn:0},_il:'1|0',
 getSpeed(){return this._speed},getClass(){return this._class},getIsEngineRunning(){return this._engine},
 getLightsState(){return this._lights},getDoorLockStatus(){return this._lock?2:1},getVariable(key){return {PETROL:this._fuel,vIL:this._il,vLock:this._lock,vDoor:this._doors,vEngine:this._engine?1:0}[key]}
});
const tracker=new VehicleHudTelemetry();
const first=car(101),second=car(202);
let state=tracker.observe(first,1000,{driver:true,belt:true,cruise:true,maxSpeed:250});
assert.equal(state.active,true);assert.equal(state.speed,72);assert.equal(state.fuel.liters,80);assert.equal(state.fuel.capacity,200);assert.equal(state.fuel.percent,40);
assert.equal(state.gear,3);assert.equal(state.engine,true);assert.equal(state.locked,true);assert.equal(state.rightIL,true);assert.equal(state.leftIL,false);
assert.equal(state.doorState,'open');assert.equal(state.lowBeam,true);assert.equal(state.highBeam,false);assert.equal(state.belt,true);assert.equal(state.cruise,true);assert.equal(state.tripKm,0);
first.position={x:2.5,y:0,z:0};state=tracker.observe(first,1125,{driver:true,belt:true,cruise:true});
assert.equal(state.tripKm,0.0025);
first.position={x:1000,y:1000,z:50};state=tracker.observe(first,1250,{driver:true,belt:true});assert.equal(state.tripKm,0.0025,'teleport rejected');
first.position={x:1002,y:1000,z:50};state=tracker.observe(first,2500,{driver:true});assert.equal(state.tripKm,0.0025,'long gap rejected');
let epoch=state.epoch;
second._fuel=undefined;second._lock=0;second._doors='[0,0,0,0,2,0]';second._engine=false;second._il='0|1';second.gear=0;second._lights={lightsOn:true,highbeamsOn:true};
state=tracker.observe(second,2625,{driver:true,belt:false,cruise:false});
assert(state.epoch>epoch);assert.equal(state.tripKm,0);assert.equal(state.belt,false);assert.equal(state.cruise,false);assert.equal(state.fuel.liters,null);assert.equal(state.fuel.percent,null);
assert.equal(state.gear,0,'raw gear 0, not invented PRND');assert.equal(state.locked,false);assert.equal(state.doorState,'broken');assert.equal(state.engine,false);assert.equal(state.leftIL,true);assert.equal(state.highBeam,true);
state=tracker.observe(second,2750,{driver:false});assert.equal(state.active,false);assert.equal(state.tripKm,0);
epoch=state.epoch;
second._class=13;second._fuel=1;state=tracker.observe(second,2875,{driver:true,belt:true});
assert(state.epoch>epoch);assert.equal(state.gear,null);assert.equal(state.belt,null);assert.equal(state.fuel.applicable,false);
second._class=0;second._fuel=9999;state=tracker.observe(second,3000,{driver:true});assert.equal(state.fuel.liters,9999);assert.equal(state.fuel.percent,100);
second._speed=NaN;second.gear='3';second._lights=null;second._lock=undefined;state=tracker.observe(second,3125,{driver:true});
assert.equal(state.speed,null);assert.equal(state.lowBeam,null);assert.equal(state.gear,null);
console.log('PASS actual fuel capacities, native speed/gear/light/lock/belt, bounded trip, missing values and exact vehicle lifecycle');

// Exercise the actual production HUD event handler with native mocks; this is
// the same 125ms path that drives the player's CEF.
const vm=await import('node:vm');
const handlers=new Map(),scripts=[],remote=[],notifications=[],noop=()=>{};
const player={handle:99,vehicle:null,isInAnyVehicle(){return !!this.vehicle;},setConfigFlag:noop};
const g={loggedin:true,chatActive:false,editing:false,menuCheck:()=>false,renderName:{"1s":"1s","125ms":"125ms","5s":"5s","150ms":"150ms"},localplayer:player,
 FadeScreen:noop,binderFunctions:{},Keys:{VK_Z:90},getVehicleHudBelt:v=>v._belt??false};
let now=1000;
const sandbox={global:g,require:id=>require('../src_client/vehicle/hudTelemetry.js'),gm:{events:{add:(n,f)=>handlers.set(n,f)}},rpc:{register:noop},
 mp:{vehicles:{exists:v=>!!v&&!v.invalid},players:{local:player},gui:{emmit:s=>scripts.push(s)},events:{callRemote:(...a)=>remote.push(a),call:(...a)=>notifications.push(a)},
 game:{gameplay:{setFakeWantedLevel:noop},vehicle:{getVehicleModelMaxSpeed:()=>80},ui:{setRadarZoom:noop,setRadarBigmapEnabled:noop}},keys:{bind:noop}},
 Date:class extends Date{constructor(...a){super(...(a.length?a:[now]));}static now(){return now;}},Natives:{GET_FRAME_COUNT:()=>0,GET_GAME_TIMER:()=>now},translateText:s=>s,console};
vm.runInNewContext(fs.readFileSync('src_client/player/hud.js','utf8'),sandbox);
const tick=()=>{now+=125;handlers.get('125ms')();};
const payload=()=>JSON.parse(scripts.filter(x=>x.startsWith('window.vehicleState.telemetry(')).at(-1).slice('window.vehicleState.telemetry('.length,-1));
const live=(id,owner)=>Object.assign(car(id),{_seat:owner,_belt:id===1,_limits:[],getPedInSeat(){return this._seat},isOnAllWheels:()=>true,isTyreBurst:()=>false,setMaxSpeed(value){this._limits.push(value)}});
const a=live(1,99),b=live(2,99);
player.vehicle=a;tick();
assert(payload().active);assert.equal(payload().belt,true);assert.equal(g.hudstatus.invehicle,true);
g.binderFunctions.cruise();tick();assert(a._limits.includes(20));assert.equal(payload().cruise,true);
assert.deepEqual(notifications,[],'no fake initial-state notifications');
a._engine=false;a._belt=false;tick();
assert(notifications.some(x=>x[3]==='Двигатель выключен'));
assert(notifications.some(x=>x[3]==='Ремень безопасности отстёгнут'));
const firstShow=scripts.findIndex(x=>x==='window.hudStore.inVehicle (true)');
assert(scripts.findIndex(x=>x.startsWith('window.vehicleState.telemetry('))<firstShow,'initial telemetry before visibility');
a._seat=42;tick();assert(!payload().active);assert.equal(g.hudstatus.invehicle,false);
player.vehicle=b;b._fuel=12;b._engine=false;b.gear=1;tick();assert(payload().active);assert.equal(payload().belt,false);assert.equal(payload().fuel.liters,12);assert.equal(payload().cruise,false);assert(!b._limits.includes(20),'old cruise limit not applied on another vehicle');
player.vehicle=a;a._seat=99;tick();assert.equal(payload().fuel.liters,80);assert.equal(payload().tripKm,0);
player.vehicle=null;tick();assert(!payload().active);assert.equal(g.hudstatus.invehicle,false);assert.equal(g.Petrol,0);
player.vehicle=b;b._seat=99;tick();assert(payload().active);
const beforeHeartbeat=scripts.filter(x=>x.startsWith("window.vehicleState.telemetry(")).length;
now+=1001;tick();assert(scripts.filter(x=>x.startsWith("window.vehicleState.telemetry(")).length>beforeHeartbeat);
g.loggedin=false;tick();assert(!payload().active);assert.equal(g.hudstatus.invehicle,false);

assert.deepEqual(remote,[]);
console.log('PASS actual 125ms HUD entry/driver/passenger/swap/exit event flow');
const {normalizeVehicleHud,fuelLabel,beamLabel}=await import('../src_cef/src/api/vehicle-hud-state.mjs');
const display=normalizeVehicleHud({active:true,epoch:2,speed:94,gear:3,fuel:{liters:80,capacity:200,percent:999,applicable:true},lowBeam:true,highBeam:false,beltSupported:true,belt:false});
assert.equal(display.fuel.percent,40,'CEF recalculates accurate bar from actual liters and capacity');
assert.equal(fuelLabel(display.fuel),'80 / 200 л');
assert.equal(beamLabel(display),'Ближний');
assert.equal(normalizeVehicleHud({active:true,epoch:3,speed:NaN,fuel:{liters:5,capacity:0},gear:'3'}).fuel.percent,null);
assert.equal(normalizeVehicleHud({active:false,epoch:4,gear:3}).gear,null);
assert.equal(normalizeVehicleHud({active:1,epoch:2}),null);
console.log('PASS CEF precise fuel normalization, unknown fields and inactive snapshot');

// Real stats bridge: F2/I is no longer required to initialise character-scoped HUD.
// Server snapshots for a new character must bootstrap its own UUID and balances,
// but refreshing one character cannot overwrite live wallet/XP updates.
const firstStats=(uuid,name,cash,bank,fraction=null,org=null)=>{
 const row=Array(41).fill(null);Object.assign(row,{0:'login',1:0,2:'2027-01-01',3:0,4:'2027-01-01',5:0,6:0,7:0,8:0,9:[],10:[],11:[],12:name,13:false,14:'Нет',15:true,16:2,17:3,18:123,19:0,20:fraction,21:fraction?'Ранг':null,22:org,24:uuid,25:101,26:bank,27:cash,28:'2026-12-30',39:[1,0,0,0,0,0,0,0,0],40:0});
 return JSON.stringify(row);
};
const actualStats=handlers.get('client.inventory.stats');
const realCall=sandbox.mp.events.call;
sandbox.mp.events.call=(event,...args)=>{if(handlers.has(event))handlers.get(event)(...args);else realCall(event,...args)};
const storeState={},fakeCef={accountStore:{otherStatsData:value=>{storeState.otherStats=JSON.parse(value)}},charStore:new Proxy({}, {get:(_,key)=>(value)=>{storeState[key]=key==='charData'?JSON.parse(value):value}})};
let from=scripts.length;
actualStats(firstStats(888,'Unselected Player',999,999));
assert.equal(scripts.length,from,'unsolicited stats before selection must be ignored');
handlers.get('client.character.selection.accepted')(701);g.loggedin=true;
actualStats(firstStats(701,'First Player',500,750,3,7));
if(process.env.REGAL_CHARACTER_BOOTSTRAP_FIXTURE)fs.writeFileSync(process.env.REGAL_CHARACTER_BOOTSTRAP_FIXTURE,JSON.stringify(scripts.slice(from)));
const flush=()=>{for(const script of scripts.slice(from))vm.runInNewContext(script,{window:fakeCef});from=scripts.length;};
flush();assert.equal(storeState.charUUID,701);assert.equal(storeState.charMoney,500);assert.equal(storeState.charBankMoney,750);
handlers.get('client.charStore.Money')(777);flush();
actualStats(firstStats(701,'First Player',500,750,3,7));flush();
assert.equal(storeState.charMoney,777,'same-character refresh cannot overwrite newer wallet events');
assert.equal(g.regalRequestProfileStats(),false,'fresh prewarmed profile avoids menu-open request');
now+=16000;assert.equal(g.regalRequestProfileStats(),true);assert.equal(g.regalRequestProfileStats(),false,'duplicate request suppressed');
handlers.get('client.character.selection.accepted')(702);flush();
assert.equal(storeState.charUUID,0);assert.equal(storeState.charData.UUID,0);assert.equal(storeState.charMoney,0);assert.deepEqual(storeState.otherStats,{});
actualStats(firstStats(701,'Late First Player',999,999));flush();assert.equal(storeState.charUUID,0,'previous actor cannot repopulate');
actualStats(firstStats(702,"Second O'Name",12,34));flush();
assert.equal(storeState.charUUID,702,'new character UUID must be initialised on its own first snapshot');
assert.equal(storeState.charName,"Second O'Name");assert.equal(storeState.charMoney,12);assert.equal(storeState.charBankMoney,34);
assert.equal(storeState.charFractionID,0);assert.equal(storeState.charOrganizationID,0);
handlers.get('client.character.selection.accepted')(702);flush();assert.equal(storeState.charUUID,0);
actualStats(firstStats(702,"Second O'Name",90,34));flush();assert.equal(storeState.charMoney,90,'same actor reselect must reinitialise');
assert.equal(g.regalRequestProfileStats(),false);
handlers.get('client.character.selection.accepted')(703);flush();
assert.equal(g.regalRequestProfileStats(),true,'cold selected actor requests current stats');
assert.equal(g.regalRequestProfileStats(),false,'cold requests are throttled');
handlers.get('toslots')('{}','{}','{}','{}');
assert.equal(g.regalUiActor,null);
const beforeLate=scripts.length;actualStats(firstStats(702,'Late after slots',12,34));assert.equal(scripts.length,beforeLate);
// Newly created characters enter the editor directly, not selection.accepted.
assert.equal(typeof handlers.get('client.regal.profile.scope'),'function');
handlers.get('client.regal.profile.scope')(704);actualStats(firstStats(704,'New Character',100,0));
assert.equal(g.regalUiActor,704);
const mainSource=fs.readFileSync('dotnet/resources/NeptuneEvo/Main.cs','utf8');
const spawn=mainSource.slice(mainSource.indexOf('public static void ClientEvent_Spawn'),mainSource.indexOf('public static bool IHaveDemorgan'));
assert.ok(spawn.includes('Chars.Repository.PlayerStats(player);'),'spawn must publish initial stats without F2');
assert.ok(spawn.indexOf('Trigger.ClientEvent(player, "client.regal.profile.scope", characterData.UUID);')>=0,'direct character creation must bind actor in common first-spawn path');
assert.ok(spawn.indexOf('Trigger.ClientEvent(player, "client.regal.profile.scope", characterData.UUID);')<spawn.indexOf('Chars.Repository.PlayerStats(player);'));
assert.ok(spawn.indexOf('Chars.Repository.PlayerStats(player);')<spawn.indexOf('Trigger.ClientEvent(player, "ready");'),'stats identity before playable HUD');
assert.ok(spawn.indexOf('Chars.Repository.PlayerStats(player);')<spawn.indexOf('Character.PassiveProgressRuntime.BeginSpawn(player);'),'do not clear initial XP/needs when first opening F2');
const selection=fs.readFileSync('dotnet/resources/NeptuneEvo/Character/Load/Repository.cs','utf8');
assert.match(selection,/oldPlayerStats = null;[\s\S]{0,180}Trigger\.ClientEvent\(player, "client.character.selection.accepted", characterData.UUID\);/);
const serverStats=fs.readFileSync('dotnet/resources/NeptuneEvo/Chars/Events.cs','utf8');
assert.match(serverStats,/public void UpdateStats[\s\S]{0,1000}IsSpawned != true[\s\S]{0,700}Repository\.PlayerStats\(player, forceSelf: true\)/);
console.log('PASS initial spawn/HUD identity, scoped prewarm, cold retry, live balance preservation, same-character reselect and stale actor rejection');
