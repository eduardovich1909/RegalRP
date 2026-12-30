import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import vm from 'node:vm';
const handlers={}, rpcs={}, emitted=[], remote=[], timers=new Map();
let timerId=0;
const runTimer=()=>{const [id,task]=timers.entries().next().value;timers.delete(id);task.fn();};
const setTimeout=(fn,delay)=>{timers.set(++timerId,{fn,delay});return timerId;};
const clearTimeout=id=>timers.delete(id);
const context=vm.createContext({setTimeout,clearTimeout,gm:{events:{add:(name,fn)=>handlers[name]=fn}},rpc:{register:(name,fn)=>rpcs[name]=fn},mp:{events:{callRemote:(...args)=>remote.push(args)},gui:{emmit:(s)=>emitted.push(s)}},translateText:s=>s});
vm.runInContext(readFileSync(new URL('../src_client/phone/cars.js',import.meta.url),'utf8'),context);
const snapshot=()=>JSON.parse(rpcs['rpc.phone.cars.catalogData']());
const list=()=>JSON.parse(rpcs['rpc.phone.cars.getCarsList']());
const init=handlers['client.phone.cars.init'];
const houseList=()=>JSON.parse(rpcs['rpc.phone.cars.houseCarsList']());
const load=handlers['client.phone.cars.load'];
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

load();const second=remote.at(-1)[1];assert.notEqual(first,second);assert.equal(snapshot().state,'loading');assert.deepEqual(list(),[],'new load must clear previous character data');
init(JSON.stringify([[99,'asea','STALE',true,0,false,false,true,1,1000]]),true,true,JSON.stringify({scope:123}),first);
error(first);
assert.equal(snapshot().state,'loading','late response or error must not replace current request');assert.deepEqual(list(),[]);

init('{',true,true,'{}',second);assert.equal(snapshot().state,'error');assert.deepEqual(list(),[]);
load();const third=remote.at(-1)[1];init(JSON.stringify([[99,'asea','OLD',true,0,false,false,true,1,1000]]),true,true,JSON.stringify({scope:222}),third);assert.equal(snapshot().state,'ready');assert.equal(list()[0].number,'OLD');assert.equal(snapshot().capacity,null);
load();const fourth=remote.at(-1)[1];error(fourth);assert.equal(snapshot().state,'error');assert.deepEqual(list(),[]);
console.log('PASS actual Auto Plus bridge: ready/loading/error, real metadata, legacy house compatibility, no stale rows');

const retry=handlers['client.phone.cars.retry'];
assert.equal(typeof retry,'function','a legitimate quick refresh needs a retry, not an error');
load();const fifth=remote.at(-1)[1];
const beforeRetry=remote.length;
retry(fourth,100);assert.equal(timers.size,0,'ignore stale retry');
retry(fifth,250);assert.equal(snapshot().state,'loading');assert.equal(timers.size,1);assert.equal(remote.length,beforeRetry);
retry(fifth,250);assert.equal(timers.size,1,'duplicate hint cannot schedule extra work');
assert.ok(timers.values().next().value.delay>=250);
runTimer();assert.equal(remote.length,beforeRetry+1);assert.deepEqual(remote.at(-1),['server.phone.cars.load',fifth]);
retry(fifth,50);assert.equal(timers.size,1);runTimer();
retry(fifth,50);assert.equal(timers.size,0);assert.equal(snapshot().state,'error','bounded retries cannot spin forever');
load();const sixth=remote.at(-1)[1];retry(sixth,250);assert.equal(timers.size,1);
load();const seventh=remote.at(-1)[1];assert.equal(timers.size,0,'new refresh cancels superseded timer');
retry(sixth,250);assert.equal(timers.size,0,'old retry cannot update new request');
retry(seventh,250);init(JSON.stringify([[99,'asea','NEW',true,0,false,false,true,1,1000]]),true,true,JSON.stringify({scope:333}),seventh);
assert.equal(timers.size,0,'successful response cancels pending retry');assert.equal(snapshot().scope,333);
load();const eighth=remote.at(-1)[1];retry(eighth,-100);assert.equal(timers.size,0);assert.equal(snapshot().state,'error','malformed retry fails closed');
console.log('PASS scoped rate-limit retries: duplicate/stale/invalid hints, bounded retries and cancellation');
