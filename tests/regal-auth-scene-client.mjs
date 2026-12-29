import assert from 'node:assert/strict';
import vm from 'node:vm';
import fs from 'node:fs';
import {createRequire} from 'node:module';
const require=createRequire(import.meta.url);
const cameraCalls=[], clockCalls=[];
const camera={setCoord:(...v)=>cameraCalls.push(['coord',...v]),pointAtCoord:(...v)=>cameraCalls.push(['look',...v])};
let active=camera, exists=true, loggedin=false, now=1000;
const controller=require('../src_client/player/authentication-scene.js').createSceneController({
    isActive:cam=>exists&&active===cam&&!loggedin,
    setNight:toggled=>clockCalls.push(toggled),
    now:()=>now
});
controller.start(camera);
assert.deepEqual(clockCalls,[true]);
assert.equal(cameraCalls.length,2);
const first=cameraCalls[0];
now+=9000; controller.tick();
assert.notDeepEqual(cameraCalls[2],first,'3D view must actually travel');
assert.ok(cameraCalls[2].slice(1).every(Number.isFinite));
now+=27000; controller.tick();
for(let i=0;i<3;i++)assert.ok(Math.abs(cameraCalls[4][i+1]-first[i+1])<1e-8,'closed loop has no jump');
active={}; const n=cameraCalls.length; controller.tick();
assert.equal(cameraCalls.length,n,'never move a different camera');
assert.deepEqual(clockCalls,[true,false]);
controller.tick(); assert.deepEqual(clockCalls,[true,false],'restore once');
active=camera; controller.start(camera); loggedin=true; controller.tick();
assert.deepEqual(clockCalls,[true,false,true,false]);
const source=fs.readFileSync(new URL('../src_client/player/auth.js',import.meta.url),'utf8');
assert.match(source,/authentication-scene/);
assert.match(source,/authScene\.start\(camera\)/);
assert.match(source,/authScene\.tick\(\)/);
assert.match(source,/initCustomizationCharsData', \(\) => authScene\.stop\(\)/);
const events=new Map(),times=[];
const env=fs.readFileSync(new URL('../src_client/world/environment.js',import.meta.url),'utf8').split('const rendersData')[0];
const context={global:{renderName:{'1s':'1s'}},gm:{events:{add:(name,cb)=>events.set(name,cb)}},mp:{gui:{emmit:()=>{}},game:{time:{setClockTime:(...args)=>times.push(args)},gameplay:{setWeatherTypeTransition:()=>{},setWeatherTypeNow:()=>{}}}}};
vm.runInNewContext(env,context);
events.get('SetTime')(12,30,1);
events.get('client.auth.scene.clock')(true);
events.get('SetTime')(14,45,2);
assert.deepEqual(times,[[12,30,0],[22,15,0]]);
events.get('1s')(); assert.deepEqual(times.at(-1),[22,15,0]);
events.get('client.auth.scene.clock')(false);
assert.deepEqual(times.at(-1),[14,45,0],'restore the newest server clock');
console.log('PASS native 3D auth camera motion, clean handoff, scoped cinematic clock');
