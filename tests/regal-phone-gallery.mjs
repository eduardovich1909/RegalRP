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
 const global={loggedin:true,isPhoneOpen:true};
 const s={global,phoneData:{},require,gm:{events:{add:(n,f)=>events.set(n,f)}},rpc:{register:(n,f)=>rpcs.set(n,f)},mp:{events:{callRemote:(...v)=>remote.push(v)},gui:{emmit:v=>emitted.push(v)}},setTimeout:f=>{timers.set(++sequence,f);return sequence},clearTimeout:id=>timers.delete(id)};
 vm.runInNewContext(read('src_client/phone/gallery.js'),s);
 const init=rows=>events.get('client.phone.initGallery')(JSON.stringify(rows));
 return {global,events,rpcs,remote,emitted,init,get:()=>JSON.parse(rpcs.get('rpc.phone.getGallery')()),remove:link=>rpcs.get('rpc.phone.deleteGallery')(link),timeout:()=>{for(const cb of [...timers.values()])cb()}};
}
test('native gallery reads are stable and never reverse the live cache or leak malformed image links',()=>{
 const r=runtime();r.init([row(alpha,'2026-12-30T12:00:00+03:00'),row(beta),null]);
 assert.deepEqual(r.get(),[row(beta),row(alpha,'2026-12-30T12:00:00+03:00')]);assert.deepEqual(r.get(),r.get());
 r.events.get('client.phone.pushGallery')(JSON.stringify(row(beta)));assert.equal(r.get().length,2);
 r.events.get('client.phone.addGallery')('https://evil.example/track.jpg');assert.equal(r.remote.length,0);
 r.events.get('client.phone.addGallery')('https://i.imgur.com/new.png');assert.deepEqual(r.remote,[['server.phone.addGallery','https://i.imgur.com/new.png']]);
});
test('native deletion waits for exact server confirmation, and ignores stale/wrong/failed responses',async()=>{
 const r=runtime();r.init([row(alpha),row(beta)]);
 const pending=r.remove(alpha);const [event,link,id]=r.remote.at(-1);assert.equal(event,'server.phone.dellGallery');assert.equal(link,alpha);assert.ok(Number.isInteger(id));
 assert.equal(r.get().length,2);r.events.get('client.phone.galleryDeleteAccepted')(id+1,alpha,true);assert.equal(r.get().length,2);
 r.events.get('client.phone.galleryDeleteAccepted')(id,beta,true);assert.equal(r.get().length,2);
 r.events.get('client.phone.galleryDeleteAccepted')(id,alpha,false);assert.equal(await pending,false);assert.equal(r.get().length,2);
 const second=r.remove(alpha),id2=r.remote.at(-1)[2];r.events.get('client.phone.galleryDeleteAccepted')(id2,alpha,true);assert.equal(await second,true);assert.deepEqual(r.get(),[row(beta)]);
 assert.equal(await r.remove(alpha),false);assert.equal(r.remote.length,2);
});
test('timeout leaves photo and later confirmed success reconciles; init invalidates previous owner requests',async()=>{
 const r=runtime();r.init([row(alpha)]);const p=r.remove(alpha),id=r.remote.at(-1)[2];r.timeout();assert.equal(await p,false);assert.equal(r.get().length,1);
 r.events.get('client.phone.galleryDeleteAccepted')(id,alpha,true);assert.equal(r.get().length,0);
 r.init([row(alpha)]);const next=r.remove(alpha),nextId=r.remote.at(-1)[2];r.init([row(alpha)]);assert.equal(await next,false);
 r.events.get('client.phone.galleryDeleteAccepted')(nextId,alpha,true);assert.equal(r.get().length,1);
 r.events.get('client:OnSelectCharacterv2')();assert.equal(r.get(),null);r.init([row(alpha)]);r.global.isPhoneOpen=false;assert.equal(r.get(),null);assert.equal(await r.remove(alpha),false);assert.equal(r.remote.length,2);
});
test('shared dates group by Moscow time with unknown dates separate; only trusted Imgur URLs display',()=>{
 const {orderedRows,groupRows,displayLink}=require('../../shared/phone-gallery.cjs');
 assert.equal(displayLink(alpha),alpha);for(const s of ['http://i.imgur.com/alpha.jpg','https://i.imgur.com.evil.example/a.jpg','https://i.imgur.com@evil.example/a.jpg','javascript:alert(1)','https://i.imgur.com/a.jpg?tracking=1','https://i.imgur.com/a.svg'])assert.equal(displayLink(s),null,s);
 const rows=orderedRows(JSON.stringify([row(alpha,'2026-12-30T21:05:00Z'),row(beta,'2026-12-31T01:00:00+03:00'),row('legacy-invalid','?'),row('https://i.imgur.com/old.jpg','2026-12-30T23:59:00+03:00')]));
 const groups=groupRows(rows);assert.deepEqual(groups.map(g=>g.day),['2026-12-31','2026-12-30','unknown']);assert.equal(groups[0].rows.length,2);assert.equal(groups[2].rows[0][0],'legacy-invalid');
});
