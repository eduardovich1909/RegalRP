import assert from 'node:assert/strict';
import test from 'node:test';
import fs from 'node:fs';
import vm from 'node:vm';
import {createRequire,stripTypeScriptTypes} from 'node:module';
import contract from '../shared/weather-forecast.cjs';
const {snapshot,current,degrees,legacy,rangePosition}=contract;
const nativeWeather=new URL('../src_client/phone/weather.ts',import.meta.url);
const displayWeather=new URL('../src_cef/src/views/player/hudevo/phonenew/components/weather/data.ts',import.meta.url);
const valid = {
    version:1,revision:7,serverUnix:1800000000,today:'2026-12-31',overrideActive:false,
    current:{weatherId:2,hour:23,minute:11,temp:0},
    slots:[{start:1800001800,weatherId:3,hour:23,minute:30,temp:-2},{start:1800003600,weatherId:4,hour:0,minute:0,temp:8}],
    days:[{date:'2026-12-31',weekday:4,weatherId:2,min:-2,max:0,complete:false,samples:2},
        {date:'2027-01-01',weekday:5,weatherId:1,min:0,max:10,complete:true,samples:48}]
};
test('display does not fabricate unknown values and preserves signs and zero',()=>{
    assert.equal(degrees(0),'0°');assert.equal(degrees(-3),'−3°');assert.equal(degrees(26),'26°');
    for(const value of [null,undefined,'',false,'0',Infinity,NaN])assert.equal(degrees(value),'—');
    assert.equal(current({weatherId:2,hour:1,temp:null}).temp,null);
    assert.equal(current({weatherId:2,hour:1,temp:'0'}),null);
    const pos=rangePosition({min:0,max:5},-5,10);assert.ok(Math.abs(pos.left-100/3)<1e-8&&Math.abs(pos.width-100/3)<1e-8);
    assert.deepEqual(rangePosition({min:0,max:0},0,0),{left:0,width:100});
});
test('bounded server forecast, ordered dates/slots and admin unknown temperature',()=>{
    assert.deepEqual(snapshot(JSON.stringify(valid)),valid);
    assert.equal(snapshot({...valid,days:[{...valid.days[0],date:'2026-02-31'}]}),null);
    assert.equal(snapshot({...valid,days:[valid.days[1],valid.days[0]]}),null);
    assert.equal(snapshot({...valid,slots:[valid.slots[1],valid.slots[0]]}),null);
    assert.equal(snapshot({...valid,overrideActive:true}),null);
    const custom=snapshot({...valid,overrideActive:true,current:{...valid.current,weatherId:14,temp:null}});
    assert.equal(custom.current.temp,null);
    assert.equal(custom.current.weatherId,14);
    assert.equal(legacy('bad'),null);
    assert.deepEqual(legacy([[2,23,30,0],[1,0,0,-1]]),[{weatherId:2,hour:23,minute:30,temp:0},{weatherId:1,hour:0,minute:0,temp:-1}]);
});
test('typed phone display maps every condition, night boundaries and invalid inputs',async()=>{
    const {getWeatherIdToName,weatherName,formatTime,weekdayNames}=await import(displayWeather.href);
    const api=await import(new URL('../src_cef/src/api/weather-forecast.ts',import.meta.url).href);
    assert.equal(api.snapshot,contract.snapshot,'both actual runtimes must use the exact same validator');
    assert.deepEqual(api.snapshot(JSON.stringify(valid)),valid);
    const day=['sunny','sunny','cloud','cloud','fog','cloud','rain','thunder','rain','cloud','snow','snow','snow','snow','halloween'];
    for(let i=0;i<day.length;i++){
        assert.equal(getWeatherIdToName(i,8),day[i]);
        assert.equal(getWeatherIdToName(i,20),day[i]);
        const night=day[i]==='halloween'?'halloween':day[i]==='sunny'?'night':'night'+day[i];
        assert.equal(getWeatherIdToName(i,7),night);
        assert.equal(getWeatherIdToName(i,21),night);
        assert.equal(getWeatherIdToName(i,null),night);
        assert.ok(weatherName[night]);
    }
    for(const id of [null,undefined,'1',NaN,Infinity,-1,15,2.1])assert.equal(getWeatherIdToName(id,12),'unknown');
    for(const v of [null,'1',NaN,-1,60,5.5])assert.equal(formatTime(v),'—');
    assert.equal(formatTime(0),'00');assert.equal(formatTime(9),'09');assert.equal(formatTime(59),'59');
    assert.deepEqual(weekdayNames,['Вс','Пн','Вт','Ср','Чт','Пт','Сб']);
});
test('actual native bridge accepts authoritative revision and rejects legacy overwrite',()=>{
    const events=new Map(),rpcs=new Map(),emits=[];
    const context={require:createRequire(nativeWeather),
      phoneData:{},gm:{events:{add:(name,fn)=>events.set(name,fn)}},
      rpc:{register:(name,fn)=>rpcs.set(name,fn)},mp:{gui:{emmit:command=>emits.push(command)}}};
    vm.runInNewContext(stripTypeScriptTypes(fs.readFileSync(nativeWeather,'utf8')),context);
    const event=(n,...args)=>events.get('client.phone.'+n)(...args);
    const rpc=n=>JSON.parse(rpcs.get('rpc.phone.'+n)());
    assert.equal(rpc('getCurrentWeather'),null);
    event('updWeather',2,5);event('initWeather','bad');
    assert.equal(rpc('getCurrentWeather'),null);
    event('initWeather','[[2,23,30,0]]');
    assert.equal(rpc('getCurrentWeather').temp,0);
    event('weatherSnapshot',JSON.stringify(valid));
    event('weatherSnapshot', {version:1,revision:'9'});
    event('weatherSnapshot', {...valid,revision:9,current:{...valid.current,temp:'0'}});
    assert.deepEqual(rpc('getWeatherForecast'),valid);
    assert.equal(rpc('getWeather').length,3);assert.equal(rpc('getCurrentWeather').temp,0);
    event('addWeather',1,0,0,5);event('updWeather',1,5);event('initWeather','[[1,0,0,5]]');
    assert.equal(rpc('getWeather')[0].temp,0);
    event('weatherSnapshot',JSON.stringify({...valid,revision:6,current:{...valid.current,temp:10}}));
    assert.equal(rpc('getCurrentWeather').temp,0);
    event('weatherSnapshot',JSON.stringify({...valid,revision:8,overrideActive:true,current:{...valid.current,weatherId:14,temp:null}}));
    assert.equal(rpc('getCurrentWeather').temp,null);
    assert.equal(rpc('getCurrentWeather').weatherId,14);
    assert.ok(emits.some(x=>x.includes('phoneWeatherForecast')));
    assert.ok(emits.some(x=>x.includes('phoneWeatherWidget')));
    assert.ok(emits.some(x=>x.includes('phoneWeatherLock')));
});
test('actual native world clock progresses transition using the received server timestamp',()=>{
    let now=1000000;const calls=[],events=new Map(),hud=[];
    const context={Date:{now:()=>now},global:{loggedin:true,renderName:new Proxy({}, {get:(_,key)=>String(key)})},setInterval:()=>{},
        gm:{events:{add:(name,fn)=>events.set(name,fn)}},
        mp:{gui:{emmit:call=>hud.push(call),chat:{push:()=>{}}},game:{gameplay:{getHashKey:x=>x,setWeatherTypeTransition:(a,b,p)=>calls.push([a,b,p]),setWeatherTypeNow:x=>calls.push([x])},time:{setClockTime:()=>{}}},events:{call:()=>{}}}};
    vm.runInNewContext(fs.readFileSync(new URL('../src_client/world/environment.js',import.meta.url),'utf8'),context);
    events.get('render')();assert.equal(calls.length,0);
    events.get('SetWeather')(2,6,1800,0);assert.equal(calls.at(-1)[2],0);
    now+=900000;events.get('render')();
    assert.equal(calls.at(-1)[2],0.5);
    assert.ok(hud.some(x=>x.includes('RAIN')));
    now+=900000;events.get('render')();assert.equal(calls.at(-1)[2],1);
    events.get('SetWeatherCMD')(14);events.get('render')();assert.deepEqual(calls.at(-1),['HALLOWEEN']);
});
