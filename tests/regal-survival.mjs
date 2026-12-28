import {test} from 'node:test';
import assert from 'node:assert/strict';
import {createRequire} from 'node:module';
const require=createRequire(import.meta.url);
test('survival HUD receives only integer server snapshots in 0..100; never calls remote',()=>{
 const handlers=new Map(), rendered=[];
 require('../src_client/player/survival-needs.js')({events:{add:(name,fn)=>handlers.set(name,fn)}},{gui:{emmit:s=>rendered.push(s)}});
 assert.equal(handlers.size,1);
 const update=handlers.get('client.survival.needs');
 for(const args of [[-1,100],[100,101],[NaN,0],[1.5,2],['0',1],[0]])update(...args);
 assert.deepEqual(rendered,[]);
 update(0,100);update(32,45);
 assert.deepEqual(rendered,['window.charStore.survivalNeeds(0,100)','window.charStore.survivalNeeds(32,45)']);
});
