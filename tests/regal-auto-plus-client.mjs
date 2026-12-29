import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import vm from 'node:vm';
const handlers={}, rpcs={}, emitted=[], remote=[];
const context=vm.createContext({gm:{events:{add:(name,fn)=>handlers[name]=fn}},rpc:{register:(name,fn)=>rpcs[name]=fn},mp:{events:{callRemote:(...args)=>remote.push(args)},gui:{emmit:(s)=>emitted.push(s)}},translateText:s=>s});
vm.runInContext(readFileSync(new URL('../src_client/phone/cars.js',import.meta.url),'utf8'),context);
const snapshot=()=>JSON.parse(rpcs['rpc.phone.cars.catalogData']());
const list=()=>JSON.parse(rpcs['rpc.phone.cars.getCarsList']());
const init=handlers['client.phone.cars.init'];
const load=handlers['client.phone.cars.load'];
const error=handlers['client.phone.cars.error'];
assert.equal(typeof rpcs['rpc.phone.cars.catalogData'],'function','real phone client should expose explicit snapshot');
load(); assert.deepEqual(remote.at(-1),['server.phone.cars.load']); assert.equal(snapshot().state,'loading');assert.deepEqual(list(),[]);
init(JSON.stringify([
 [12,'bati2','A123',false,2,false,false,true,0,500,{category:'personal',status:'occupied',canLocate:true}],
 [13,'sanchez','B123',true,1,false,false,true,0,null,{category:'homeowner',status:'garage',canLocate:true}],
 ['rent','faggio','R123','2026-12-30T00:00:00Z',300,false,{category:'rent',status:'road',canLocate:true}]
]),false,false,JSON.stringify({garageCapacity:6,garageOccupied:2,scope:123}));
assert.equal(snapshot().state,'ready'); assert.equal(snapshot().capacity.garageCapacity,6);assert.equal(snapshot().capacity.garageOccupied,2);assert.equal(snapshot().scope,123);
assert.equal(snapshot().cars[0].category,'personal');assert.equal(snapshot().cars[0].status,'occupied');assert.equal(snapshot().cars[1].category,'homeowner');assert.equal(snapshot().cars[2].isRent,true);
assert.equal(list()[0].sqlId,12);assert.equal(list()[0].sell,500);
load();assert.equal(snapshot().state,'loading');assert.deepEqual(list(),[],'new load must clear previous character data');
init('{',true,true,'{}');assert.equal(snapshot().state,'error');assert.deepEqual(list(),[]);
init(JSON.stringify([[99,'asea','OLD',true,0,false,false,true,1,1000]]),true,true);assert.equal(snapshot().state,'ready');assert.equal(list()[0].number,'OLD');assert.equal(snapshot().capacity,null);
error();assert.equal(snapshot().state,'error');assert.deepEqual(list(),[]);
console.log('PASS actual Auto Plus bridge: ready/loading/error, real metadata, legacy house compatibility, no stale rows');
