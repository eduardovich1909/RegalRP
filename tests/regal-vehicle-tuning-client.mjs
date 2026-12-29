import assert from 'node:assert/strict';import fs from 'node:fs';import vm from 'node:vm';
const events={},calls=[],dialogs=[],noop=()=>{};
const vehicle=new Proxy({model:1,handle:1},{get:(o,k)=>k in o?o[k]:()=>1});
const c={gm:{events:{add:(n,f)=>events[n]=f},discord:noop},mp:{gui:{emmit:noop},events:{callRemote:(...x)=>calls.push(x),call:(...x)=>dialogs.push(x)},keys:{bind:noop},vehicles:{exists:()=>true},game:{invoke:noop,vehicle:{getVehicleModelMaxSpeed:()=>40}}},Keys:{VK_ESCAPE:1},IsSeatVehicle:async()=>{},localplayer:{vehicle},FadeScreen:noop,menuOpen:noop,menuClose:noop,wait:async()=>{},cameraManager:{stopCamera:noop},createCamera:noop,setTimeout:noop,translateText:x=>x,
 ModIndexs:{Engine:11,Turbo:18,Transmission:13,Suspension:15,Brakes:12},Components:[],ComponentsPrice:{Engine:25},ModUses:[],blockedModLabels:[],getStockValue:()=>null,getModLabel:()=>'',ComponentsName:{},OtherComponents:()=>[],OtherCategory:()=>[{index:1,name:'one'}],PlacePos:[],vehicleComponentToUse:()=>true,JSON,Math};
c.global=c;vm.runInNewContext(fs.readFileSync('src_client/shop/custom/index.js','utf8').replace(/^import .*$/gm,''),c);
const token='0123456789abcdef0123456789abcdef',next='0123456789abcdef0123456789abcdee';
const data=JSON.stringify({Engine:-1,NeonColor:{Alpha:0,Red:0,Green:0,Blue:0}});
for(const mode of [0,1,2]){
 await events['client.custom.open'](100,100000,data,mode,token);
 events['client.custom.category']('Engine');events['client.custom.item'](1);events['client.custom.buy']();
 events['client.custom.item'](2);events['client.custom.sbuy'](true);events['client.custom.sbuy'](true);
 assert.equal(calls.length,1);assert.equal(calls[0][0],'server.custom.confirm');assert.equal(calls[0][1],token);assert.equal(calls[0][2],'Engine');assert.equal(calls[0][3],1);calls.length=0;
 events['client.custom.updatecomponents'](data,next);events['client.custom.exit']();
 assert.deepEqual(calls.splice(0),[['server.custom.leave',next]]);
}
await events['client.custom.open'](100,100000,data,0,'bad');events['client.custom.category']('Engine');events['client.custom.item'](1);events['client.custom.buy']();events['client.custom.sbuy'](true);assert.equal(calls.length,0);
console.log('Vehicle tuning actual client bridge: exact dialog selection, three mode-bound server tokens, replay prevention, typed exit.');
