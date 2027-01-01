import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
import phoneIntegrity from '../shared/phone-integrity.cjs';
const read=p=>fs.readFileSync(new URL('../'+p,import.meta.url),'utf8');
const fixture=n=>JSON.stringify([['Важное','recent',[[n,[10,20]]]]]);
function client() {
 const handlers=new Map(), rpcs=new Map(), remote=[],scripts=[],calls=[];
 let now=1000;const global={loggedin:false,binderFunctions:{},localplayer:{},menuCheck:()=>ctx.menuOpened===true,menuOpen:()=>ctx.menuOpened=true,menuClose:()=>ctx.menuOpened=false};
 const ctx={global,gm:{events:{add:(name,fn)=>{const a=handlers.get(name)||[];a.push(fn);handlers.set(name,a);}}},rpc:{register:(name,fn)=>rpcs.set(name,fn)},Natives:{},require:n=>n==='../../shared/phone-integrity.cjs'?phoneIntegrity:undefined,translateText:x=>x,
 Date:{now:()=>now},setTimeout:()=>1,clearTimeout:()=>{},mp:{players:{local:{position:{x:0,y:0,z:0}}},gui:{emmit:s=>scripts.push(s)},events:{call:(n,...a)=>{calls.push([n,...a]);emit(n,...a)},callRemote:(...a)=>remote.push(a)},game:{controls:{isDisabledControlJustReleased:()=>false}}}};
 Object.assign(ctx,global);ctx.global=ctx;
 function emit(n,...a){for(const fn of handlers.get(n)||[])fn(...a)}
 vm.runInNewContext('(function(){'+read('src_client/phone/gps/index.js')+ '\n})()',ctx);
 vm.runInNewContext('(function(){'+read('src_client/phone/index.js')+ '\n})()',ctx);
 const enter=()=>{ctx.loggedin=true;emit('ready')};
 const open=()=>ctx.binderFunctions.openNavigation();
 const response=(json,token=remote.at(-1)?.[1])=>emit('client.phone.gps.init',json,token);
 const show=()=>scripts.find(s=>s.startsWith('window.regalNavigation.setOpen(true'));
 return {global:ctx,remote,scripts,calls,emit,enter,open,response,show,advance:(ms)=>now+=ms,catalog:()=>JSON.parse(rpcs.get('rpc.phone.gps.catalog')()),route:selection=>JSON.parse(rpcs.get('rpc.navigation.setRoute')(selection))};
}
test('real spawn prefetched; F3 opens atomically with a native ready snapshot and no extra network request',()=>{
 const c=client();c.enter();assert.deepEqual(c.remote,[['server.phone.gps.refresh',1]]);
 c.response(fixture('Автошкола'));
 c.open();assert.equal(c.remote.length,1);
 assert.match(c.show(),/setOpen\(true, 1, .*Автошкола/);assert.match(c.show(),/"state":"ready"/);
});
test('cold opening waits outside the panel; slot reset cancels pending request and previous rows; ready starts a new refresh',()=>{
 const c=client();c.enter();c.open();assert.equal(c.show(),undefined);
 c.emit('toslots');c.response(fixture('Old'),1);assert.equal(c.catalog().rows.length,0);assert.equal(c.show(),undefined);
 c.enter();assert.equal(c.remote.at(-1)[1],2);c.open();c.response(fixture('New'),2);c.emit('render');assert.match(c.show(),/New/);assert.doesNotMatch(c.show(),/Old/);
});
test('native refresh after TTL rejects old routes and publishes a fresh revision',()=>{
 const c=client();c.enter();c.response(fixture('Old'));
 c.open();const old=c.catalog();c.advance(16000);c.emit('render');assert.equal(c.remote.length,2);
 assert.equal(c.route({session:1,revision:old.revision,key:old.rows[0].key}).ok,false);
 c.response(fixture('New'));assert.equal(c.catalog().rows[0].name,'New');
 assert.notEqual(c.catalog().revision,old.revision);
});
test('post-spawn signal ordering: no duplicate request when ready succeeded or still valid',()=>{
 const c=client();c.global.regalUiActor=77;
 c.enter();c.emit('client.regal.ui.prewarm',77);assert.equal(c.remote.length,1);
 c.response(fixture('Ready'),1);c.emit('client.regal.ui.prewarm',77);assert.equal(c.remote.length,1);
});
test('post-spawn signal immediately recovers from rejected early ready request, exactly once',()=>{
 const c=client();c.global.regalUiActor=77;
 c.enter();c.emit('client.phone.gps.error',1);assert.equal(c.catalog().state,'error');
 c.emit('client.regal.ui.prewarm',77);assert.equal(c.remote.length,2);
 c.emit('client.phone.gps.error',2);c.emit('client.regal.ui.prewarm',77);assert.equal(c.remote.length,2);
});
test('post-spawn signal arriving before early error retries once; wrong actor or slot reset cannot activate it',()=>{
 const c=client();c.global.regalUiActor=77;c.enter();
 c.emit('client.regal.ui.prewarm',999);c.emit('client.phone.gps.error',1);assert.equal(c.remote.length,1);
 c.emit('client.regal.ui.prewarm',77);assert.equal(c.remote.length,2);
 c.emit('toslots');c.emit('client.regal.ui.prewarm',77);assert.equal(c.remote.length,2);
 c.global.regalUiActor=88;c.enter();c.emit('client.regal.ui.prewarm',88);c.emit('client.phone.gps.error',3);
 assert.equal(c.remote.length,4);c.response(fixture('New'),4);c.open();assert.match(c.show(),/New/);
});
test('server posts shared actor prewarm only after first IsSpawned commit, native actor bound by stats and reset on slots',()=>{
 const main=read('dotnet/resources/NeptuneEvo/Main.cs');
 assert.match(main,/characterData\.IsSpawned = true;\s*Character\.PassiveProgressRuntime\.BeginSpawn\(player\);\s*Character\.SurvivalRuntime\.BeginSpawn\(player\);\s*if\s*\(firstSpawn\)\s*Trigger\.ClientEvent\(player, "client\.regal\.ui\.prewarm", characterData\.UUID\);/);
 const hud=read('src_client/player/hud.js');
 assert.match(hud,/global\.regalUiActor = characterData\.UUID/);
 assert.match(hud,/gm\.events\.add\('toslots'[\s\S]{0,200}global\.regalUiActor = null/);
});
