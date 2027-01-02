import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import vm from 'node:vm';
import {test} from 'node:test';

// Run the actual grouped CEF bridge, substituting only the Svelte lifecycle,
// timer queue and RAGE transport (the platform boundary).
function bridge(){
 const cleanups=[],timers=[],events=[],requests=[];
 const source=readFileSync('src_cef/src/api/rage.js','utf8')
   .replace(/^import .*?;\s*$/gm,'').replace(/export let /g,'let ')
   +'\nthis.api={setGroup,executeClientToGroup,executeClientAsyncToGroup};';
 const context=vm.createContext({window:{mp:{trigger:(...a)=>events.push(a)}},
   onDestroy:f=>cleanups.push(f),setTimeout:f=>timers.push(f),
   rpc:{callClient:(...a)=>new Promise(resolve=>requests.push({args:a,resolve}))}});
 vm.runInContext(source,context);
 return {...context.api,events,requests,destroy:i=>cleanups[i](),flush:()=>{while(timers.length)timers.shift()();}};
}
test('closing an old organization view cannot clear the newly opened faction route',()=>{
 const b=bridge();b.setGroup('.org.main.');b.destroy(0);b.setGroup('.frac.main.');b.flush();
 b.executeClientToGroup('mainLoad');assert.deepEqual(b.events.at(-1),['client.frac.main.mainLoad']);
});
test('closing an old instance cannot clear a reopened instance of the same view',()=>{
 const b=bridge();b.setGroup('.org.main.');b.destroy(0);b.setGroup('.org.main.');b.flush();
 b.executeClientToGroup('mainLoad');assert.deepEqual(b.events.at(-1),['client.org.main.mainLoad']);
});
test('nested battle pass group restores the still-open parent on close',()=>{
 const b=bridge();b.setGroup('.battlepass.');b.setGroup('.battlepass.');b.destroy(1);b.flush();
 b.executeClientToGroup('takeAll');assert.deepEqual(b.events.at(-1),['client.battlepass.takeAll']);
 b.destroy(0);b.flush();b.executeClientToGroup('takeAll');assert.equal(b.events.length,1);
});
test('delayed family rank response cannot open a popup in the faction view',async()=>{
 const b=bridge();b.setGroup('.org.main.');const result=b.executeClientAsyncToGroup('getRanks');
 assert.deepEqual(b.requests[0].args,['rpc.org.main.getRanks']);
 b.destroy(0);b.setGroup('.frac.main.');b.requests[0].resolve('[{"id":1}]');assert.equal(await result,null);
 const fresh=b.executeClientAsyncToGroup('getRanks');b.requests[1].resolve('[{"id":2}]');assert.equal(await fresh,'[{"id":2}]');
});
test('same name reopen invalidates old RPC and a closed group never emits unqualified events',async()=>{
 const b=bridge();b.setGroup('.org.main.');const old=b.executeClientAsyncToGroup('getRanks');b.destroy(0);
 b.setGroup('.org.main.');b.requests[0].resolve('old');assert.equal(await old,null);
 b.destroy(1);b.flush();b.executeClientToGroup('invitePlayer',2);assert.equal(b.events.length,0);
 assert.equal(await b.executeClientAsyncToGroup('getRanks'),null);assert.equal(b.requests.length,1);
});

test('synchronous save on destroy retains original route until cleanup',()=>{
 const b=bridge();b.setGroup('.org.main.');b.destroy(0);b.executeClientToGroup('updateRanksId','{}');
 assert.deepEqual(b.events.at(-1),['client.org.main.updateRanksId','{}']);b.flush();
 b.executeClientToGroup('updateRanksId','{}');assert.equal(b.events.length,1);
});
test('a same-name successor mounted before outgoing teardown invalidates the old read',async()=>{
 const b=bridge();b.setGroup('.org.main.');const old=b.executeClientAsyncToGroup('getRanks');
 b.setGroup('.org.main.');b.requests[0].resolve('old');assert.equal(await old,null);
 b.destroy(0);b.flush();const fresh=b.executeClientAsyncToGroup('getRanks');b.requests[1].resolve('new');assert.equal(await fresh,'new');
});
test('parent reply is still accepted after its nested group has closed',async()=>{
 const b=bridge();b.setGroup('.battlepass.');const parent=b.executeClientAsyncToGroup('getAwardsCount');
 b.setGroup('.battlepass.');b.destroy(1);b.flush();b.requests[0].resolve(132);assert.equal(await parent,132);
});
