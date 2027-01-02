import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
import {createRequire} from 'node:module';
const read=p=>fs.readFileSync(new URL('../'+p,import.meta.url),'utf8');
const require=createRequire(new URL('../src_client/phone/gallery.js',import.meta.url));
const alpha='https://i.imgur.com/alpha.jpg',beta='https://i.imgur.com/beta.png';
const row=(link,time='2026-12-31T23:10:00+03:00')=>[link,time];
function runtime(){
 const events=new Map(),rpcs=new Map(),remote=[],emitted=[],timers=new Map();let sequence=0;
 const global={loggedin:true,isPhoneOpen:true,regalUiActor:77};
 const s={global,phoneData:{},require,gm:{events:{add:(n,f)=>events.set(n,f)}},rpc:{register:(n,f)=>rpcs.set(n,f)},mp:{events:{callRemote:(...v)=>remote.push(v)},gui:{emmit:v=>emitted.push(v)}},setTimeout:f=>{timers.set(++sequence,f);return sequence},clearTimeout:id=>timers.delete(id)};
 vm.runInNewContext(read('src_client/phone/gallery.js'),s);
 let scope='a'.repeat(32);
 const prewarm=()=>events.get('client.regal.ui.prewarm')(global.regalUiActor);
 const init=(rows,actor=global.regalUiActor,token=scope)=>{prewarm();const req=remote.at(-1);assert.equal(req[0],'server.phone.gallery.load');events.get('client.phone.initGallery')(req[2],actor,token,JSON.stringify(rows));scope=token;};
 return {global,events,rpcs,remote,emitted,init,prewarm,get scope(){return scope},get:()=>JSON.parse(rpcs.get('rpc.phone.getGallery')()),remove:link=>rpcs.get('rpc.phone.deleteGallery')({link,actor:global.regalUiActor}),timeout:()=>{for(const cb of [...timers.values()])cb()}};
}
test('native gallery reads are stable and never reverse the live cache or leak malformed image links',()=>{
 const r=runtime();r.init([row(alpha,'2026-12-30T12:00:00+03:00'),row(beta),null]);
 assert.deepEqual(r.get(),[row(beta),row(alpha,'2026-12-30T12:00:00+03:00')]);assert.deepEqual(r.get(),r.get());
 r.events.get('client.phone.pushGallery')(77,r.scope,JSON.stringify(row(beta)));assert.equal(r.get().length,2);
 r.events.get('client.phone.addGallery')('https://evil.example/track.jpg',77);assert.equal(r.remote.length,1);
 r.events.get('client.phone.addGallery')('https://i.imgur.com/new.png',77);assert.deepEqual(r.remote.at(-1),['server.phone.addGallery','https://i.imgur.com/new.png',77,r.scope]);
});
test('native deletion waits for exact server confirmation, and ignores stale/wrong/failed responses',async()=>{
 const r=runtime();r.init([row(alpha),row(beta)]);
 const pending=r.remove(alpha);const [event,link,id]=r.remote.at(-1);assert.equal(event,'server.phone.dellGallery');assert.equal(link,alpha);assert.ok(Number.isInteger(id));
 assert.equal(r.get().length,2);r.events.get('client.phone.galleryDeleteAccepted')(id+1,alpha,true,77,r.scope);assert.equal(r.get().length,2);
 r.events.get('client.phone.galleryDeleteAccepted')(id,beta,true,77,r.scope);assert.equal(r.get().length,2);
 r.events.get('client.phone.galleryDeleteAccepted')(id,alpha,true,77,'f'.repeat(32));assert.equal(r.get().length,2);
 r.events.get('client.phone.galleryDeleteAccepted')(id,alpha,false,77,r.scope);assert.equal(await pending,false);assert.equal(r.get().length,2);
 const second=r.remove(alpha),id2=r.remote.at(-1)[2];r.events.get('client.phone.galleryDeleteAccepted')(id2,alpha,true,77,r.scope);assert.equal(await second,true);assert.deepEqual(r.get(),[row(beta)]);
 assert.equal(await r.remove(alpha),false);assert.equal(r.remote.filter(x=>x[0]==='server.phone.dellGallery').length,2);
});
test('timeout leaves photo and later confirmed success reconciles; init invalidates previous owner requests',async()=>{
 const r=runtime();r.init([row(alpha)]);const p=r.remove(alpha),id=r.remote.at(-1)[2];r.timeout();assert.equal(await p,false);assert.equal(r.get().length,1);
 r.events.get('client.phone.galleryDeleteAccepted')(id,alpha,true,77,r.scope);assert.equal(r.get().length,0);
 r.events.get('client.character.selection.accepted')(77);r.init([row(alpha)]);const next=r.remove(alpha),nextId=r.remote.at(-1)[2];r.events.get('client.character.selection.accepted')(77);r.init([row(alpha)],77,'b'.repeat(32));assert.equal(await next,false);
 r.events.get('client.phone.galleryDeleteAccepted')(nextId,alpha,true,77,'a'.repeat(32));assert.equal(r.get().length,1);
 r.events.get('client:OnSelectCharacterv2')();assert.equal(r.get(),null);r.init([row(alpha)]);r.global.isPhoneOpen=false;assert.equal(r.get(),null);assert.equal(await r.remove(alpha),false);assert.equal(r.remote.filter(x=>x[0]==='server.phone.dellGallery').length,2);
});
test('shared dates group by Moscow time with unknown dates separate; only trusted Imgur URLs display',()=>{
 const {orderedRows,groupRows,displayLink}=require('../../shared/phone-gallery.cjs');
 assert.equal(displayLink(alpha),alpha);for(const s of ['http://i.imgur.com/alpha.jpg','https://i.imgur.com.evil.example/a.jpg','https://i.imgur.com@evil.example/a.jpg','javascript:alert(1)','https://i.imgur.com/a.jpg?tracking=1','https://i.imgur.com/a.svg'])assert.equal(displayLink(s),null,s);
 const rows=orderedRows(JSON.stringify([row(alpha,'2026-12-30T21:05:00Z'),row(beta,'2026-12-31T01:00:00+03:00'),row('legacy-invalid','?'),row('https://i.imgur.com/old.jpg','2026-12-30T23:59:00+03:00')]));
 const groups=groupRows(rows);assert.deepEqual(groups.map(g=>g.day),['2026-12-31','2026-12-30','unknown']);assert.equal(groups[0].rows.length,2);assert.equal(groups[2].rows[0][0],'legacy-invalid');
});

test('spawn metadata awaits exact actor/request; actual phone open publishes scoped rows, no gallery RPC or extra backend request',()=>{
 const r=runtime();r.global.isPhoneOpen=false;r.init([row(alpha)]);assert.equal(r.get(),null);
 assert.ok(!r.emitted.some(x=>x.includes(alpha)), 'hidden phone must not expose metadata');
 r.global.isPhoneOpen=true;r.events.get('client.phone.gallery.open')();assert.deepEqual(r.get(),[row(alpha)]);
 assert.ok(r.emitted.some(x=>x.includes('regalPhoneGallery.replace')&&x.includes(alpha)));assert.equal(r.remote.length,1);
 r.events.get('client.phone.gallery.close')();assert.ok(r.emitted.at(-1).includes('regalPhoneGallery.clear'));
 r.events.get('client.character.selection.accepted')(77);r.prewarm();const stale=r.remote.at(-1)[2];
 r.events.get('toslots')();r.global.regalUiActor=88;r.prewarm();const current=r.remote.at(-1)[2];
 r.events.get('client.phone.initGallery')(stale,77,'a'.repeat(32),JSON.stringify([row(alpha)]));assert.equal(r.get(),null);
 r.events.get('client.phone.initGallery')(current,88,'c'.repeat(32),JSON.stringify([row(beta)]));assert.deepEqual(r.get(),[row(beta)]);
 r.events.get('client.phone.pushGallery')(77,'a'.repeat(32),JSON.stringify(row(alpha)));assert.deepEqual(r.get(),[row(beta)]);
 r.events.get('client.phone.pushGallery')(88,'b'.repeat(32),JSON.stringify(row(alpha)));assert.deepEqual(r.get(),[row(beta)]);
 r.events.get('client.phone.addGallery')('https://i.imgur.com/new.png',77);assert.equal(r.remote.at(-1)[0],'server.phone.gallery.load');
});
