import assert from 'node:assert/strict';
import test from 'node:test';
import {createWallpaperSession} from '../src_cef/src/api/phone-wallpaper.mjs';
const options=['wall1','wall2','wall3','wall4'];
function fixture(){
 let actor=1;const reads=[],writes=[],shown=[];
 const session=createWallpaperSession(options,{read:()=>new Promise((resolve,reject)=>reads.push({resolve,reject})),write:value=>writes.push(value),publish:value=>shown.push(value),currentActor:()=>actor});
 const activate=next=>{actor=next;return session.setActor(next);};
 return {session,activate,reads,writes,shown};
}
test('one resolved read across routes; deliberate save invalidates stale requests',async()=>{
 const o=fixture(),pending=o.activate(1);assert.equal(o.reads.length,1);
 assert.equal(o.session.ensure(),pending);o.reads[0].resolve('wall3');await pending;
 await o.session.ensure();assert.equal(o.reads.length,1);assert.equal(o.shown.at(-1),'wall3');
 assert.equal(o.session.commit('wall3',1),false);
 assert.equal(o.session.commit('wall2',1),true);assert.deepEqual(o.writes,['wall2']);
 await o.session.ensure();assert.equal(o.reads.length,1);assert.equal(o.shown.at(-1),'wall2');
 const fresh=o.activate(2);assert.equal(o.shown.at(-1),'wall1');assert.equal(o.reads.length,2);
 assert.equal(o.session.commit('wall4',2),true);o.reads[1].resolve('wall3');await fresh;
 assert.equal(o.shown.at(-1),'wall4');assert.deepEqual(o.writes,['wall2','wall4']);
});
test('actor switch rejects late responses and drafts; close clears pending state',async()=>{
 const o=fixture(),old=o.activate(1),fresh=o.activate(2);
 assert.equal(o.session.commit('wall4',1),false);
 assert.equal(o.session.commit('external',2),false);
 o.reads[1].resolve('wall2');await fresh;o.reads[0].resolve('wall3');await old;
 assert.equal(o.shown.at(-1),'wall2');assert.deepEqual(o.writes,[]);
 const pending=o.activate(3);o.session.close();const count=o.shown.length;
 o.reads[2].resolve('wall4');await pending;assert.equal(o.shown.length,count);
 await o.session.ensure();assert.equal(o.reads.length,3);
 // Existing parent/child teardown order still permits an explicitly selected
 // preference to save on close when it is owned by the same character.
 assert.equal(o.session.commit('wall2',3),true);assert.deepEqual(o.writes,['wall2']);
 assert.equal(o.session.commit('wall2',3),false);assert.equal(o.shown.length,count);
});
test('transport failure retries next view, default or invalid resolved value does not',async()=>{
 const o=fixture(),first=o.activate(1);o.reads[0].reject(new Error('offline'));await first;
 const second=o.session.ensure();assert.equal(o.reads.length,2);
 o.reads[1].resolve('external');await second;assert.equal(o.shown.at(-1),'wall1');
 await o.session.ensure();assert.equal(o.reads.length,2);
});
