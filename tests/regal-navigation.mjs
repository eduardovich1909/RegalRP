import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
import phoneIntegrity from '../shared/phone-integrity.cjs';
const read = p => fs.readFileSync(new URL('../' + p, import.meta.url), 'utf8');

function phone() {
  const handlers = new Map(), emitted = [], remote = [];
  let now = 1000;
  const sandbox = {
    require: path => path==='../../shared/phone-integrity.cjs' ? phoneIntegrity : undefined, translateText: x => x, binderFunctions: {}, loggedin: true,
    localplayer: {}, menuCheck: () => sandbox.isPhoneOpen,
    menuOpen: () => {}, menuClose: () => {},
    gm: { events: { add: (n, cb) => handlers.set(n, cb) } },
    rpc: { register: () => {} },
    mp: { events: { call: (n, ...a) => handlers.get(n)?.(...a), callRemote: (...a) => remote.push(a) },
      gui: { emmit: x => emitted.push(x) }, game: { mobile: { createMobilePhone: () => {}, setMobilePhoneScale: () => {} } } },
    Date: { now: () => now }
  };
  sandbox.global = sandbox;
  vm.runInNewContext(read('src_client/phone/index.js'), sandbox);
  return { sandbox, handlers, emitted, remote, advance: () => now += 600 };
}
test('F3 opens GPS while ordinary phone emits its default route and respects gameplay restrictions', () => {
  const { sandbox:s, handlers, emitted, remote, advance } = phone();
  assert.equal(typeof s.binderFunctions.openNavigation, 'function');
  s.chatActive = true; s.binderFunctions.openNavigation();
  assert.equal(emitted.length, 0);
  s.chatActive = false; s.binderFunctions.openNavigation();
  assert.equal(emitted.pop(), 'window.hudStore.isHudNewPhone (true, "maps")');
  assert.equal(s.isPhoneOpen, true);
  assert.deepEqual(remote.pop(), ['server.phone.open']);
  advance(); handlers.get('client.phone.close')();
  advance(); s.binderFunctions.openPlayerMenu();
  assert.equal(emitted.pop(), 'window.hudStore.isHudNewPhone (true, "mainmenu")');
});
test('existing binder indices remain stable; F3 is appended and CEF receives initial route', () => {
  const binding = read('src_client/player/bind.js');
  assert.match(binding, /\{\/\/62\s+title:.*?GPS.*?\n\s*keyCode: global.Keys.VK_F3,\s*keyCodeDefault: global.Keys.VK_F3,\s*function: "openNavigation"/s);
  assert.match(read('src_cef/src/views/player/hudevo/index.svelte'), /<Phone \{phoneNotification\} initialPage=\{phoneInitialPage\}/);
  const phoneView = read('src_cef/src/views/player/hudevo/phonenew/index.svelte');
  assert.match(phoneView, /currentPage\.set\(initialPage === "maps" \? "maps" : "lockscreen"\)/);
  assert.match(phoneView, /\{#if \$currentPage === "lockscreen"\}\s*<LockScreen \/>/);
  const lock = read('src_cef/src/views/player/hudevo/phonenew/components/lockscreen.svelte');
  assert.match(lock, /const unlock=\(\)=>currentPage\.set\('mainmenu'\);/);
  assert.match(lock, /<button[^>]*class="regal-lock-unlock"[^>]*onclick=\{unlock\}/);
});
test('server catalog exposes school under important category using actual NPC coordinates', () => {
  const server = read('dotnet/resources/NeptuneEvo/Players/Phone/Gps/Repository.cs');
  assert.match(server, /importantCategory.Name = "Важное"/);
  assert.match(server, /importantCategory.Items.Add\(new GpsItem\("Автошкола", DrivingSchool.Position.X, DrivingSchool.Position.Y\)\)/);
  assert.match(read('dotnet/resources/NeptuneEvo/Core/DrivingSchool.cs'), /public static Vector3 Position => enterSchool/);
  assert.doesNotMatch(server, /new GpsItem\("Получение лицензии"/);
});
test('GPS catalog to category to actual waypoint resolves the school', () => {
  const handlers = new Map(), rpcs = new Map(), calls = [];
  class Vector3 { constructor(x,y,z) { Object.assign(this,{x,y,z}); } }
  const sandbox = { gm:{events:{add:(n,f)=>handlers.set(n,f)}},rpc:{register:(n,f)=>rpcs.set(n,f)},Natives:{},
    global:{vdist2:(a,b)=>Math.hypot(a.x-b.x,a.y-b.y)},mp:{Vector3,players:{local:{position:new Vector3(0,0,0)}},events:{call:(...a)=>calls.push(a)}} };
  vm.runInNewContext(read('src_client/phone/gps/index.js'),sandbox);
  handlers.get('client.phone.gps.init')(JSON.stringify([['Важное','recent',[['Автошкола',[435.8382,-984.11847]]]]]));
  assert.equal(JSON.parse(rpcs.get('rpc.phone.gps.getRoutes')())[0].name,'Важное');
  assert.equal(JSON.parse(rpcs.get('rpc.phone.gps.getList')(0)).content[0].name,'Автошкола');
  const item = JSON.parse(rpcs.get('rpc.phone.gps.getItem')({index:0,id:0}));
  assert.deepEqual(item.pos,{x:435.8382,y:-984.11847,z:0});
  handlers.get('gps.name')('Автошкола');
  assert.deepEqual(calls,[['createWaypoint',435.8382,-984.11847]]);
});
test('driving exam owns separate marker/blip and stale clear does not touch new exam or GPS', () => {
    const handlers = new Map(), markers = [], blips = [], calls = [];
    class Vector3 {constructor(x,y,z){Object.assign(this,{x,y,z});}}
    const global = {gps:{destroy:()=>calls.push('shared GPS destroyed')}};
    function make(collection) {
        const value={destroyed:false,route:null, destroy(){this.destroyed=true;},setRoute(value){this.route=value;},setRouteColour(){}};
        collection.push(value);return value;
    }
    const sandbox={global,gm:{events:{add:(n,f)=>handlers.set(n,f)}},rpc:{register:()=>{}},Natives:{},
        mp:{Vector3, markers:{new:()=>make(markers)},blips:{new:()=>make(blips)},events:{callRemote:(...args)=>calls.push(args)},game:{invoke:()=>calls.push('native waypoint cleared')}}};
    vm.runInNewContext(read('src_client/phone/gps/index.js'),sandbox);
    const route=handlers.get('client.drivingSchool.route'),clear=handlers.get('client.drivingSchool.clear');
    route('first',1,2,3);
    assert.equal(markers.length,1);assert.equal(blips[0].route,true);
    route('second',4,5,6);
    assert.equal(markers[0].destroyed,true);assert.equal(blips[0].destroyed,true);
    clear('first');
    assert.equal(markers[1].destroyed,false);
    clear('second');
    assert.equal(markers[1].destroyed,true);assert.equal(blips[1].route,false);assert.equal(blips[1].destroyed,true);
    assert.deepEqual(calls,[]);
});
