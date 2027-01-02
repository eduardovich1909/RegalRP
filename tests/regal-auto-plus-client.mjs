import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import vm from 'node:vm';
const handlers={}, rpcs={}, emitted=[], remote=[], timers=new Map();
let timerId=0;
const runTimer=()=>{const [id,task]=timers.entries().next().value;timers.delete(id);task.fn();};
const setTimeout=(fn,delay)=>{timers.set(++timerId,{fn,delay});return timerId;};
const clearTimeout=id=>timers.delete(id);
const actor={loggedin:true,isPhoneOpen:true,regalUiActor:123};
const context=vm.createContext({global:actor,setTimeout,clearTimeout,gm:{events:{add:(name,fn)=>handlers[name]=fn}},rpc:{register:(name,fn)=>rpcs[name]=fn},mp:{events:{call:()=>{},callRemote:(...args)=>remote.push(args)},gui:{emmit:(s)=>emitted.push(s)}},translateText:s=>s});
vm.runInContext(readFileSync(new URL('../src_client/phone/cars.js',import.meta.url),'utf8'),context);
const snapshot=()=>JSON.parse(rpcs['rpc.phone.cars.catalogData']());
const list=()=>JSON.parse(rpcs['rpc.phone.cars.getCarsList']());
const init=handlers['client.phone.cars.init'];
const houseList=()=>JSON.parse(rpcs['rpc.phone.cars.houseCarsList']());
const load=handlers['client.phone.cars.refresh'];
const error=handlers['client.phone.cars.error'];
assert.equal(typeof rpcs['rpc.phone.cars.catalogData'],'function','real phone client should expose explicit snapshot');
load(); const first=remote.at(-1)[1]; assert.equal(remote.at(-1)[0],'server.phone.cars.load'); assert.ok(Number.isInteger(first)&&first>0,'catalog load must carry a request ID'); assert.equal(snapshot().state,'loading');assert.deepEqual(list(),[]);
init(JSON.stringify([
 [12,'bati2','A123',false,2,false,false,true,0,500,{category:'personal',status:'occupied',canLocate:true}],
 [13,'sanchez','B123',true,1,false,false,true,0,null,{category:'homeowner',status:'garage',canLocate:true}],
 ['rent','faggio','R123','2026-12-30T00:00:00Z',300,false,{category:'rent',status:'road',canLocate:true}]
]),false,false,JSON.stringify({garageCapacity:6,garageOccupied:2,scope:123}),first);
assert.equal(snapshot().state,'ready'); assert.equal(snapshot().capacity.garageCapacity,6);assert.equal(snapshot().capacity.garageOccupied,2);assert.equal(snapshot().scope,123);
assert.equal(snapshot().cars[0].category,'personal');assert.equal(snapshot().cars[0].status,'occupied');assert.equal(snapshot().cars[1].category,'homeowner');assert.equal(snapshot().cars[2].isRent,true);
assert.equal(list()[0].sqlId,12);assert.equal(list()[0].sell,500);
assert.equal(typeof handlers['client.phone.cars.houseInit'],'function','house parking must have its own update channel');
handlers['client.phone.cars.houseInit'](JSON.stringify([[99,'asea','HOUSE',true,1,false,false,true,0,1000]]),true,true);
assert.equal(houseList()[0].number,'HOUSE');assert.equal(list()[0].number,'A123');
handlers['client.phone.cars.houseError']();
assert.deepEqual(houseList(),[]);assert.equal(snapshot().state,'ready');

load();const second=remote.at(-1)[1];assert.notEqual(first,second);assert.equal(snapshot().state,'ready');assert.equal(snapshot().refreshing,true);
init(JSON.stringify([[99,'asea','STALE',true,0,false,false,true,1,1000]]),true,true,JSON.stringify({scope:123}),first);error(first);
assert.equal(list()[0].number,'A123','late response cannot replace current snapshot');
init('{',true,true,'{}',second);assert.equal(snapshot().state,'error');assert.deepEqual(list(),[]);
load();const third=remote.at(-1)[1];init(JSON.stringify([[99,'asea','OLD',true,0,false,false,true,1,1000]]),true,true,JSON.stringify({scope:222}),third);assert.equal(snapshot().state,'error');assert.deepEqual(list(),[]);
actor.regalUiActor=333;
load();const fourth=remote.at(-1)[1];error(fourth);assert.equal(snapshot().state,'error');assert.deepEqual(list(),[]);
console.log('PASS actual Auto Plus metadata, actor scope and independent house channel');
const retry=handlers['client.phone.cars.retry'];
load();const fifth=remote.at(-1)[1];const beforeRetry=remote.length;
retry(fourth,100);assert.equal(timers.size,1,'only request timeout exists');
retry(fifth,250);assert.equal(timers.size,2);assert.equal(remote.length,beforeRetry);
retry(fifth,250);assert.equal(timers.size,2,'duplicate hint cannot schedule extra work');
const runRetry=()=>{const entry=[...timers.entries()].find(([id,t])=>t.delay<1000);assert.ok(entry);timers.delete(entry[0]);entry[1].fn();};
runRetry();assert.equal(remote.length,beforeRetry+1);assert.deepEqual(remote.at(-1),['server.phone.cars.load',fifth,333]);
retry(fifth,50);runRetry();retry(fifth,50);assert.equal(timers.size,0);assert.equal(snapshot().state,'error');
load();const sixth=remote.at(-1)[1];retry(sixth,250);load();assert.equal(remote.at(-1)[1],sixth,'coalesced requests');
handlers['toslots']();assert.equal(timers.size,0,'selection cancels pending retry and timeout');
init(JSON.stringify([]),true,true,JSON.stringify({scope:333}),sixth);assert.equal(snapshot().state,'error');
load();const seventh=remote.at(-1)[1];retry(seventh,250);init(JSON.stringify([[99,'asea','NEW',true,0,false,false,true,1,1000]]),true,true,JSON.stringify({scope:333}),seventh);
assert.equal(timers.size,0);assert.equal(snapshot().scope,333);
load();const eighth=remote.at(-1)[1];retry(eighth,-100);assert.equal(timers.size,0);assert.equal(snapshot().state,'error');
console.log('PASS scoped bounded retries, coalescing, stale and malformed responses');

load();const ninth=remote.at(-1)[1];
init(JSON.stringify([
 ['family','bmwm5','F123',71,{category:'family',status:'road',canLocate:true,canDeliver:true}],
 ['family','bmwm5','F123',71,{category:'family',status:'road',canLocate:true}],
 ['family','bati2','INVALID',0,{category:'family',status:'road',canLocate:true}],
 ['family','bati2','BADTAG',71,{category:'personal',status:'road',canLocate:true}],
 ['family','bati2','PARKED',71,{category:'family',status:'garage',canLocate:true}],
 [123,'bati2','KEY123',false,-1,false,false,true,0,500,{category:'key',status:'road',canLocate:true,canDeliver:true}],
 [124,'bati2','NOGPS',false,-1,false,false,true,0,500,{category:'key',status:'road'}],
 [125,'sanchez','HOUSE123',true,1,false,false,true,0,null,{category:'resident',status:'garage',canLocate:true}],
]),false,false,JSON.stringify({scope:333}),ninth);
assert.equal(snapshot().state,'ready');
assert.deepEqual(list().map(x=>x.number),['F123','PARKED','KEY123','NOGPS','HOUSE123']);
assert.equal(list()[0].organizationId,71);
assert.equal(list()[0].canDeliver,false);
assert.equal(list()[1].canLocate,false);
assert.equal(list()[2].category,'key');
assert.equal(list()[2].sell,null);
assert.equal(list()[2].canDeliver,false);
assert.equal(list()[3].canLocate,false);
assert.equal(list()[4].category,'resident');
const action=handlers['client.phone.cars.action'], detail=handlers['client.phone.cars.detail'];
let beforeFamily=remote.length;
action('family:70:F123','gps',snapshot().revision);action('family:71:PARKED','gps',snapshot().revision);
assert.equal(remote.length,beforeFamily,'no forged action without exact selected row');
detail('family:71:F123'); const familyRead=remote.at(-1)[1];
const familyRows=[['family','bmwm5','F123',71,{category:'family',status:'road',canLocate:true}]];
init(JSON.stringify(familyRows),false,false,JSON.stringify({scope:333}),familyRead);
beforeFamily=remote.length;action('family:71:F123','deliver',snapshot().revision);assert.equal(remote.length,beforeFamily);
action('family:71:F123','gps',snapshot().revision);const familyAction=remote.at(-1)[1];
init(JSON.stringify(familyRows),false,false,JSON.stringify({scope:333}),familyAction);
assert.deepEqual(remote.at(-1),['server.phone.cars.familyGps',71,'F123']);
handlers['client.phone.cars.houseInit'](JSON.stringify([['family','bmwm5','F123',71,{category:'family',status:'road',canLocate:true}],[123,'bati2','KEY123',false,-1,false,false,true,0,null,{category:'key'}],[125,'sanchez','HOUSE123',true,1,false,false,true,0,null,{category:'resident',status:'garage',canLocate:true}]]),false,true);
assert.deepEqual(houseList().map(x=>x.number),['HOUSE123']);
load();const beforeStaleFamily=remote.length;action('family:71:F123','gps',snapshot().revision);
assert.equal(remote.length,beforeStaleFamily,'loading clears stale family route');
console.log('PASS family/key projection identity, category separation, restricted family GPS and stale catalogue');
