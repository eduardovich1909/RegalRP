import assert from 'node:assert/strict';
import test from 'node:test';
import {createHandlingProbe as createProbe} from '../src_client/vehicle/handlingProbe.ts';
import {analyzeHandlingRun} from '../src_client/vehicle/handlingMeasurement.ts';
const createHandlingProbe=(mode,vehicle,time)=>createProbe(mode,vehicle,time,analyzeHandlingRun);
const K100=100/3.6;
const observation=(tMs,speedMps,extras={})=>({tMs,speedMps,vehicle:17,driver:true,onGround:true,collision:false,throttle:1,brake:0,...extras});

test('acceleration waits at rest, starts on real full throttle, ends locally when throttle released',()=>{
 const p=createHandlingProbe('acceleration',17,0);
 assert.equal(p.observe(observation(100,0,{throttle:0})).status,'waiting');
 assert.equal(p.observe(observation(200,0)).status,'running');
 for(let i=1;i<=55;i++)assert.equal(p.observe(observation(200+i*100,i/50*K100)).status,'running');
 const r=p.observe(observation(5800,1.1*K100,{throttle:0}));assert.equal(r.status,'complete');assert.equal(r.measurement.zeroTo100Seconds,5);assert.equal(r.measurement.maxObservedKmh,110);
 assert.equal(p.observe(observation(5900,0)).status,'complete');
});
test('braking waits for controlled 100–102 km/h start and completes at near stop',()=>{
 const p=createHandlingProbe('braking',17,0);
 assert.equal(p.observe(observation(100,20,{throttle:0,brake:0})).status,'waiting');
 assert.equal(p.observe(observation(200,K100,{throttle:0,brake:1})).status,'running');
 for(let i=1;i<30;i++)assert.equal(p.observe(observation(200+i*100,K100*(1-i/30),{throttle:0,brake:1})).status,'running');
 const r=p.observe(observation(3200,0,{throttle:0,brake:1}));assert.equal(r.status,'complete');assert.ok(r.measurement.brakeDistanceMetres>40);
});
test('stale driver, collision, native time discontinuity and excessive wait are invalid, not completed telemetry',()=>{
 for(const extra of [{vehicle:18},{driver:false},{collision:true},{onGround:false}]){const p=createHandlingProbe('acceleration',17,0);p.observe(observation(100,0));const r=p.observe(observation(200,1,extra));assert.equal(r.status,'invalid');assert.equal(r.measurement,null);}
 const p=createHandlingProbe('acceleration',17,0);p.observe(observation(100,0));assert.equal(p.observe(observation(500,1)).status,'invalid');
 const q=createHandlingProbe('acceleration',17,0);assert.equal(q.observe(observation(10100,0,{throttle:0})).status,'invalid');
});
test('rolling start never becomes a valid acceleration measurement; cancel reports no result',()=>{
 const p=createHandlingProbe('acceleration',17,0);assert.equal(p.observe(observation(100,6)).status,'invalid');
 const q=createHandlingProbe('acceleration',17,0);assert.equal(q.cancel().status,'cancelled');assert.equal(q.observe(observation(100,0)).status,'cancelled');
});

test('native capture is bounded, local-only, exact driver and timer cleanup',async()=>{
 const {readFileSync}=await import('node:fs');const vm=await import('node:vm');
 const api=await import('../src_client/vehicle/handlingProbe.ts');const measure=await import('../src_client/vehicle/handlingMeasurement.ts');
 const baseline=await import('../src_client/vehicle/handlingBaseline.ts');
 const source=readFileSync(new URL('../src_client/vehicle/handlingProbeRuntime.js',import.meta.url),'utf8');
 let time=0,speed=0,throttle=0,brake=0,cb=null,cleared=0,driver=11;
 const vehicle={type:'vehicle',model:123,remoteId:2,handle:17,getPedInSeat:()=>driver,getSpeed:()=>speed,isOnAllWheels:()=>true,hasCollidedWithAnything:()=>false,getClass:()=>6,getHandling:()=>1,getDefaultHandling:()=>2};
 const player={vehicle,handle:11},events=new Map(),messages=[],logs=[];
 vm.runInNewContext(source,{require:p=>p.includes('Measurement')?measure:p.includes('Baseline')?baseline:api,mp:{players:{local:player},vehicles:{exists:v=>v===vehicle},game:{gameplay:{getGameTimer:()=>time},controls:{getControlNormal:(_,k)=>k===71?throttle:brake}},events:{add:(name,fn)=>events.set(name,fn)},gui:{chat:{push:s=>messages.push(s)}},console:{logInfo:s=>logs.push(s)}},setInterval:f=>{cb=f;return 99;},clearInterval:id=>{assert.equal(id,99);cb=null;cleared++;}});
 const start=events.get('client.regal.handling.probe');assert.ok(start);
 start('invalid');assert.equal(cb,null);driver=5;start('acceleration');assert.equal(cb,null);start('snapshot');assert.equal(logs.filter(l=>l.startsWith('[Handling baseline]')).length,0);driver=11;
 start('snapshot');assert.equal(cb,null);let raw=logs.find(l=>l.startsWith('[Handling baseline] '));assert.ok(raw);assert.equal(JSON.parse(raw.slice('[Handling baseline] '.length)).modelHash,123);speed=5;start('snapshot');assert.equal(logs.filter(l=>l.startsWith('[Handling baseline]')).length,1);speed=0;
 start('acceleration');assert.ok(cb);time=100;cb();throttle=1;time=200;cb();
 for(let i=1;i<=55;i++){time=200+i*100;speed=i/50*K100;cb();}
 time=5800;throttle=0;cb();assert.equal(cb,null);assert.ok(messages.some(x=>x.includes('5.00')));assert.ok(cleared>=1);
 const records=logs.filter(l=>l.startsWith('[Handling measurement] '));
 assert.equal(records.length,1);const record=JSON.parse(records[0].slice('[Handling measurement] '.length));
 assert.deepEqual(Object.keys(record).sort(),['measurement','mode','modelHash','schema']);
 assert.equal(record.modelHash,123);assert.equal(record.mode,'acceleration');assert.equal(record.measurement.zeroTo100Seconds,5);
 assert.equal(record.measurement.valid,true);
 time=6000;speed=0;start('acceleration');assert.ok(cb);events.get('playerLeaveVehicle')();assert.equal(cb,null);
 assert.doesNotMatch(source,/callRemote|setHandling\(|setMaxSpeed\(|setControlNormal\(/);
});

test('native readback snapshot records raw default/current fields, rejects unsupported or changed identity',async()=>{
 const {captureHandlingBaseline}=await import('../src_client/vehicle/handlingBaseline.ts');
 const car={model:-1,handle:17,remoteId:2,getClass:()=>6,getHandling:key=>key==='fMass'?1500:key==='fInitialDriveForce'?.3:NaN,getDefaultHandling:key=>key==='fMass'?1450:key==='fInitialDriveForce'?.2:undefined};
 const r=captureHandlingBaseline(car);assert.ok(r);assert.equal(r.modelHash,4294967295);assert.equal(r.vehicleClass,6);assert.equal(r.fields.fMass.current,1500);assert.equal(r.fields.fMass.default,1450);
 assert.equal(r.fields.fInitialDriveForce.current,.3);assert.equal(r.fields.fBrakeForce.current,null);assert.equal(r.fields.fBrakeForce.default,null);
 assert.equal(r.units,'native-raw');assert.equal(r.fields.fMass.current,1500);
 assert.equal(captureHandlingBaseline({...car,handle:0}),null);
 let v={...car,getHandling:()=>{v.handle=99;return 5}};assert.equal(captureHandlingBaseline(v),null);
});
