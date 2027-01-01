import assert from 'node:assert/strict';
import fs from 'node:fs';import vm from 'node:vm';
const handlers=new Map(),rpcs=new Map(),calls=[],remote=[],scripts=[];
class Vector3{constructor(x,y,z){Object.assign(this,{x,y,z});}}
const local={position:new Vector3(0,0,0)};let timer=null;
const sandbox={
 setTimeout:fn=>{timer=fn;return 1;},clearTimeout:()=>{timer=null;},
 gm:{events:{add:(n,f)=>handlers.set(n,f)}},rpc:{register:(n,f)=>rpcs.set(n,f)},Natives:{},
 global:{vdist2:(a,b)=>Math.hypot(a.x-b.x,a.y-b.y)},mp:{Vector3,players:{local},gui:{emmit:x=>scripts.push(x)},events:{call:(...a)=>calls.push(a),callRemote:(...a)=>remote.push(a)}}
};
vm.runInNewContext(fs.readFileSync('src_client/phone/gps/index.js','utf8'),sandbox);
const receive=handlers.get('client.phone.gps.init'),init=(json,token=remote.at(-1)?.[1])=>receive(json,token),catalog=()=>JSON.parse(rpcs.get('rpc.phone.gps.catalog')());
const route=(revision,key)=>JSON.parse(rpcs.get('rpc.phone.gps.setRoute')({revision,key}));
handlers.get('ready')();
init(JSON.stringify([
 ['Важное','recent',[['Автошкола',[10,20]],['Пусто',[]],['Broken',[null,20]],['Malformed',['1',2]]]],
 ['Бизнесы','247',[['Магазин',[[100,0,1],[20,0,2]]],['Nearest',[[200,0],[5,0]]]]],
 ['Парковка','recent',[['Площадка',[30,40]]]]
]));
let current=catalog();
assert.equal(current.state,'ready');assert.deepEqual(current.position,{x:0,y:0,z:0});
assert.equal(current.rows.length,5,'malformed and empty points omitted');
const school=current.rows.find(x=>x.name==='Автошкола');assert.equal(school.dist,22);
const store2=current.rows.find(x=>x.name==='Магазин #2');assert.equal(store2.dist,20);
const nearest=current.rows.find(x=>x.name==='Nearest');assert.deepEqual(nearest.pos,{x:5,y:0,z:0});
assert.deepEqual(calls,[],'selection/read never sets a waypoint');
assert.equal(route(current.revision,'bogus').ok,false);
assert.equal(route(current.revision-1,school.key).ok,false);
assert.equal(route(current.revision,store2.key).ok,true);assert.deepEqual(calls.splice(0),[['createWaypoint',20,0]]);
local.position=new Vector3(190,0,0);
const changed=catalog().rows.find(x=>x.name==='Nearest');
assert.notEqual(changed.key,nearest.key,'a refreshed nearest choice must not retarget a stale key');
assert.equal(route(current.revision,nearest.key).ok,false);
local.position=new Vector3(0,0,0);

const list=JSON.parse(rpcs.get('rpc.phone.gps.getList')(1));assert.equal(list.content[0].isSub,true);
assert.equal(JSON.parse(rpcs.get('rpc.phone.gps.getSubList')({index:1,id:0})).content.length,2);
assert.equal(JSON.parse(rpcs.get('rpc.phone.gps.getItem')({index:1,id:1})).name,'Магазин #2');
assert.deepEqual(JSON.parse(rpcs.get('rpc.phone.gps.getItem')({index:1,id:-1})),{});
assert.deepEqual(JSON.parse(rpcs.get('rpc.phone.gps.getItem')({index:1,id:999})),{});

assert.equal(JSON.parse(rpcs.get('rpc.phone.gps.getItem')({index:0,id:0})).name,'Автошкола','stale subcategory not used in another category');
assert.deepEqual(JSON.parse(rpcs.get('rpc.phone.gps.getList')(999)).content,[]);
assert.deepEqual(JSON.parse(rpcs.get('rpc.phone.gps.getSubList')({index:1,id:999})).content,[]);
const oldRevision=current.revision;
handlers.get('client.phone.gps.refresh')();init(JSON.stringify([['Новые места','recent',[['Другое',[1,2]]]]]));
current=catalog();assert(current.revision>oldRevision);
assert.equal(route(oldRevision,school.key).ok,false);
handlers.get('gps.name')('Автошкола');assert(!calls.some(x=>x[0]==='createWaypoint'),'old name map cleared');
calls.splice(0);
handlers.get('client.phone.gps.refresh')();
assert.equal(catalog().state,'ready');assert(remote.length);
const request=remote.at(-1)[1];
init(JSON.stringify([['Old','recent',[['Ghost',[100,100]]]]]),request-1);assert.equal(catalog().state,'ready');
init(JSON.stringify([['Новые места','recent',[['Другое',[1,2]]]]]),request);assert.equal(catalog().state,'ready');
local.position={x:NaN,y:0,z:0};current=catalog();assert.equal(current.position,null);assert.equal(current.rows[0].dist,null);
handlers.get('client.phone.gps.refresh')();init('bad JSON');assert.equal(catalog().state,'error');assert.equal(catalog().rows.length,0);
console.log('PASS phone GPS exact catalogue, nearest/subpoints, stale revision, refresh, invalid indexes and no pre-selection waypoint');
// Auto Plus empty-state rental navigation must use a fresh registered
// runtime rental, not a stale catalogue from an earlier login.
local.position=new Vector3(0,0,0);
handlers.get('client.phone.gps.refresh')();init(JSON.stringify([['Ближайшие места','recent',[['Ближайшая аренда транспорта',[[100,100]]]]]]));
calls.splice(0);remote.splice(0);
handlers.get('gps.name')('Ближайшая аренда транспорта');
assert(!calls.some(x=>x[0]==='createWaypoint'));assert(remote.length);
const rentalRequest=remote.at(-1)[1];
init(JSON.stringify([['Ближайшие места','recent',[['Ближайшая аренда транспорта',[[25,30]]]]]]),rentalRequest);
assert.deepEqual(calls.splice(0),[['createWaypoint',25,30]]);
handlers.get('gps.name')('Ближайшая аренда транспорта');
const disabledRequest=remote.at(-1)[1];init('[]',disabledRequest);
assert(!calls.some(x=>x[0]==='createWaypoint'),'disabled rental must not route to old site');
handlers.get('gps.name')('Ближайшая аренда транспорта');const lostRequest=remote.at(-1)[1];
timer();assert.equal(catalog().state,'error');assert(!calls.some(x=>x[0]==='createWaypoint'));
init(JSON.stringify([['Ближайшие места','recent',[['Ближайшая аренда транспорта',[[25,30]]]]]]),lostRequest);
assert.equal(catalog().state,'error');assert(!calls.some(x=>x[0]==='createWaypoint'),'late refresh never sets a waypoint');
console.log('PASS Auto Plus nearest rental resolves only refreshed actual catalogue; timeout and late response safe');
