import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
import {createRequire} from 'node:module';
import path from 'node:path';

const handlers=new Map(),output=[],sent=[],remote=[],draw=[],colors=[],hidden=[];
let time=1000, clockReads=0;
const noop=()=>{};
const player={handle:99,vehicle:null,isInAnyVehicle(){return !!this.vehicle;},setConfigFlag:noop};
const context=vm.createContext({
    performance:{now(){clockReads++;return time;}},
    Date:class extends Date {constructor(...a){super(...(a.length?a:[time]));}static now(){return time;}},
    loggedin:true,isAdmin:false,isTagsHead:true,localplayer:player,renderName:{"1s":"1s","125ms":"125ms","5s":"5s","150ms":"150ms","2s":"2s"},
    binderFunctions:{},Keys:{VK_Z:90},wait:()=>new Promise(()=>{}),translateText:s=>s,trycatchtime:{},passports:{},friends:{},
    Natives:{GET_FRAME_COUNT:()=>0,GET_GAME_TIMER:()=>time,HIDE_HUD_AND_RADAR_THIS_FRAME:()=>hidden.push('all')},
    rpc:{register:noop},crushLog:(...a)=>remote.push(a),console,
    mp:{_events:{add:(name,fn)=>{if(!handlers.has(name))handlers.set(name,[]);handlers.get(name).push(fn);}},nametags:{},
        events:{addDataHandler:noop,callRemote:(...a)=>remote.push(a),call:noop},
        console:{logInfo:(line)=>output.push(line)},vehicles:{exists:v=>!!v},players:{exists:p=>!!p,local:player},
        gui:{emmit:script=>sent.push(script)},keys:{bind:noop},game:{
            gameplay:{setFakeWantedLevel:noop},vehicle:{getVehicleModelMaxSpeed:()=>80},
            ui:{setRadarZoom:noop,setRadarBigmapEnabled:noop,setHudColour:(...a)=>colors.push(a),hideHudComponentThisFrame:id=>hidden.push(id)},
            graphics:{drawText:(...a)=>{draw.push(a);time+=0.1;},drawRect:noop},
            player:{isFreeAimingAtEntity:()=>false,isTargettingEntity:()=>false}
        }
    }
});
context.global=context;
for(const file of ['src_client/debug/events.js','src_client/player/gamertag.js','src_client/player/hud.js']){
    context.require=createRequire(path.resolve(file));
    vm.runInContext(fs.readFileSync(file,'utf8'),context,{filename:file});
}
const event=(name,...args)=>{for(const handler of handlers.get(name)||[])handler(...args);};
const control=action=>event('regal.clientPerf.control',action);
const report=()=>JSON.parse(output.at(-1).slice('[REGAL PERF] '.length));
const other={nameTag:'A',hasLosTo:true,isOnScreen:()=>true,getVariable:()=>false,getHealth:()=>100,getArmour:()=>0};
const tags=[[other,0.5,0.5,10],[{...other,hasLosTo:false},0.1,0.1,20],[other,0.2,0.2,1000]];
assert.ok(handlers.has('regal.clientPerf.control'),'native local diagnostics control registered');
control('start'); // not admin
event('render',tags);event('125ms');
assert.equal(clockReads,0,'disabled/non-admin path must not read profiling clock');
assert.equal(output.length,0);
assert.deepEqual(colors,[[143,228,66,66,255],[144,228,66,66,255],[145,228,66,66,255]],'retain exact HUD colors each frame until real-native persistence is proven');
assert.deepEqual(hidden,[2,3,6,7,8,9,19,20,22],'all existing ThisFrame calls remain');
assert.equal(draw.length,1,'visibility filters unchanged');

context.isAdmin=true;
control('start');
for(let i=0;i<5;i++){time+=16;event('render',tags);}
player.vehicle={handle:1,remoteId:1,model:1,position:{x:0,y:0,z:0},gear:3,_speed:20,
 getPedInSeat:()=>99,getSpeed(){return this._speed},getClass:()=>2,getIsEngineRunning:()=>true,
 getDoorLockStatus:()=>2,getLightsState:()=>({lightsOn:1,highbeamsOn:0}),
 getVariable:key=>({PETROL:80,vIL:'0|0',vLock:1,vDoor:'[0,0,0,0,0,0]',vEngine:1})[key]};
time+=125;event('125ms');
time+=125;player.vehicle._speed=21;event('125ms');
time+=125;player.vehicle=null;event('125ms');
control('report');
const r=report();
assert.equal(r.enabled,true);
assert.equal(r.metrics['native.hud.render'].duration.total,5);
assert.equal(r.metrics['native.hud.render'].interval.total,4);
assert.equal(r.metrics['native.nametags.render'].duration.total,5);
assert.equal(r.metrics['native.nametags.render'].duration.p95,0.1);
assert.equal(r.metrics['native.vehicle.125ms'].duration.total,3);
assert.equal(r.metrics['native.vehicle.snapshotDispatch'].events,sent.filter(s=>s.startsWith('window.vehicleState.telemetry(')).length);
assert.ok(r.metrics['native.vehicle.snapshotDispatch'].events>=3);
assert.deepEqual(remote,[],'diagnostics never transmit or mutate gameplay');
control('stop');
assert.equal(report().enabled,false);
const reads=clockReads;
event('render',tags);event('125ms');
assert.equal(clockReads,reads,'stopped probe has zero clock reads in hot path');
assert.equal(colors.length,7*3,'profiling never suppresses native HUD calls');

const require=createRequire(import.meta.url);
const {createClientPerf}=require('../src_client/debug/clientPerf.js');
let now=0;
const probe=createClientPerf(()=>now);
probe.start();
for(let i=0;i<5000;i++){now+=10;const token=probe.begin('test');now+=1;probe.end('test',token);}
const limited=probe.report().metrics.test.duration;
assert.equal(limited.total,5000);
assert.equal(limited.retained,4096,'bounded fixed-size ring');
assert.equal(limited.p99,1);
now=601000;
assert.equal(probe.begin('test'),null,'expires automatically after ten minutes');
assert.equal(probe.report().enabled,false);

// Standalone CEF DevTools probe exercises the real vehicleState.telemetry entry
// shape without editing or rebuilding any Svelte view.
let cefNow=0,rafId=0,raf=new Map(),calls=[];
const state={telemetry(raw){assert.equal(this,state);calls.push(raw);cefNow+=2;return 'ok';}};
const win={vehicleState:state,performance:{now:()=>cefNow,memory:{usedJSHeapSize:123456}},
 requestAnimationFrame:fn=>{raf.set(++rafId,fn);return rafId;},cancelAnimationFrame:id=>raf.delete(id)};
const original=state.telemetry;
const cef=vm.createContext({window:win,console:{log:noop}});
vm.runInContext(fs.readFileSync('scripts/profile-cef-hud.js','utf8'),cef);
assert.notEqual(state.telemetry,original);
assert.equal(state.telemetry({active:true,speed:80}),'ok');
cefNow+=14;for(const [id,fn] of [...raf]){raf.delete(id);fn(cefNow);}
cefNow+=109;assert.equal(state.telemetry({active:false}),'ok');
cefNow+=14;for(const [id,fn] of [...raf]){raf.delete(id);fn(cefNow);}
const cr=win.regalHudProfile.report();
assert.equal(cr.received,2);
assert.equal(cr.callbackMs.p95,2);
assert.equal(cr.intervalMs.p95,125);
assert.equal(cr.nextFrameMs.p95,16);
assert.equal(cr.heapBytesStart,123456);
assert.equal(cr.heapBytesCurrent,123456);
assert.equal(calls.length,2,'every snapshot forwarded exactly once');
win.regalHudProfile.stop();
assert.equal(state.telemetry,original,'stop restores exact callback');
assert.equal(raf.size,0);

// Re-installing after remount must neither double-wrap nor clobber a new
// authoritative callback. A diagnostic RAF error cannot alter game returns.
vm.runInContext(fs.readFileSync('scripts/profile-cef-hud.js','utf8'),cef);
win.requestAnimationFrame=()=>{throw new Error('test RAF unavailable');};
assert.equal(state.telemetry({active:true}),'ok');
const replacement=()=>42;
state.telemetry=replacement;
assert.equal(win.regalHudProfile.report().stillAttached,false);
win.regalHudProfile.stop();
assert.equal(state.telemetry,replacement);
console.log('PASS real native render / HUD driver dispatch diagnostics, disabled hot path, bounded expiry and standalone CEF measurement');
