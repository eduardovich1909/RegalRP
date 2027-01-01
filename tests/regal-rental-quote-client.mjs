import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
const source=fs.readFileSync(new URL('../src_client/vehicle/rentcar.js',import.meta.url),'utf8');
function setup(){
 const handlers=new Map(), remote=[],emits=[];
 let now=2000;
 const sandbox={global:{menuCheck:()=>false,menuOpen:()=>{},menuClose:()=>{}},
  gm:{events:{add:(n,f)=>handlers.set(n,f)},discord:()=>{}},translateText:x=>x,Date:class{getTime(){return now;}},
  mp:{game:{joaat:s=>s,vehicle:{getVehicleModelMaxSpeed:s=>s==="Faggio"?28.2826786:NaN}},events:{call:(n,...a)=>handlers.get(n)?.(...a),callRemote:(...a)=>remote.push(a)},gui:{emmit:x=>emits.push(x)}}};
 vm.runInNewContext(source,sandbox);
 return {handlers,remote,emits,advance:()=>now+=2000};
}
const row=[8,"Faggio",150,false,[202,405,608,810,1012,1215,1418,1620]];
test('native forwards exact server quote once and preserves data safely',()=>{
 const {handlers,remote,emits}=setup();
 handlers.get('client.rentcar.open')(JSON.stringify([row]));
 assert.ok(emits[0].includes('"Prices":[202,405,608,810,1012,1215,1418,1620]'));
 handlers.get('client.rentcar.buy')(8,3,2,405);
 handlers.get('client.rentcar.buy')(8,3,2,405);
 assert.deepEqual(remote,[['server.rentcar.buy',8,3,2,405]]);
});
test('native rejects absent, wrong, stale, malformed quote and invalid colors',()=>{
 const {handlers,remote,advance}=setup();
 handlers.get('client.rentcar.buy')(8,3,2,405);
 handlers.get('client.rentcar.open')(JSON.stringify([row]));
 for (const [id,color,hour,price] of [[8,3,2,404],[9,0,1,202],[8,9,1,202],[8,0,9,1620],[8,0,1,null],[8,0,1,'202']])
   handlers.get('client.rentcar.buy')(id,color,hour,price);
 assert.deepEqual(remote,[]);
 handlers.get('client.rentcar.exit')();advance();
 handlers.get('client.rentcar.buy')(8,3,2,405);
 handlers.get('client.rentcar.open')(JSON.stringify([[8,'Faggio',150,false,[1]]]));
 handlers.get('client.rentcar.buy')(8,0,1,1);
 assert.deepEqual(remote,[]);
});
test('one-hour configured free mower supports zero quote, not unknown duration',()=>{
 const {handlers,remote}=setup();
 handlers.get('client.rentcar.open')(JSON.stringify([[95,'mower',0,true,[0]]]));
 handlers.get('client.rentcar.buy')(95,0,2,0);
 handlers.get('client.rentcar.buy')(95,0,1,0);
 assert.deepEqual(remote,[['server.rentcar.buy',95,0,1,0]]);
});
test('native projects model speed in rounded kilometres per hour, missing speed stays null',()=>{
 const {handlers,emits}=setup();
 handlers.get('client.rentcar.open')(JSON.stringify([row,[9,'Unknown',1,true,[1]]]));
 const data=JSON.parse(emits[0].slice(emits[0].indexOf('[',emits[0].indexOf('PlayerRentCar')),-2));
 assert.equal(data[0].MaxSpeedKmh,102);
 assert.equal(data[1].MaxSpeedKmh,null);
});
