import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
const events = {}, calls=[];
const state={menuCheck:()=>false,menuOpen:()=>{},menuClose:()=>{},input:{set:(...a)=>calls.push(['input', ...a])}};
vm.runInNewContext(fs.readFileSync('src_client/fractions/stock.js','utf8'),{
 gm:{events:{add:(name,callback)=>events[name]=callback},discord:()=>{}},
 mp:{gui:{emmit:()=>{}},events:{callRemote:(...a)=>calls.push(a)}},
 global:state,translateText:s=>s
});
const token='0123456789abcdef0123456789abcdef';
events.openStock('{}','fraction',token);
events.stockTake(0);
assert.deepEqual(calls.splice(0),[['server.fracstock.money.draft',token,1]]);
events.stockTake(0); assert.deepEqual(calls.splice(0),[]);
events.openStock('{}','fraction','');
events.stockPut(0); assert.deepEqual(calls.splice(0),[]);
events.openStock('{}','fraction',token);
events.stockPut(0); assert.deepEqual(calls.splice(0),[['server.fracstock.money.draft',token,2]]);
events.openStock('{}','fraction',token);
events.stockExit(); assert.deepEqual(calls.splice(0),[['server.fracstock.money.cancel',token]]);
events.openStock('{}','fraction',token);
events.stockTake(1); assert.deepEqual(calls.splice(0),[['server.fracstock.resource.draft',token,3,1]]);
events.stockTake(1); assert.deepEqual(calls.splice(0),[]);
events.openStock('{}','fraction',token); events.stockPut(2);
assert.deepEqual(calls.splice(0),[['server.fracstock.resource.draft',token,2,2]]);
events.openStock('{}','fraction',token); events.stockPut(3);
assert.deepEqual(calls.splice(0),[['server.fracstock.resource.draft',token,1,2]]);
events.openStock('{}','fraction',''); events.stockTake(3); assert.deepEqual(calls.splice(0),[]);
events.openStock('{}','fraction',token); events.stockTake(4);
assert.deepEqual(calls.splice(0),[['server.fracstock.money.cancel',token],['openWeaponStock']]);
events.openStock('{}'); events.stockTake(1);
assert.deepEqual(calls.splice(0),[]); // no legacy untyped family resource
events.openStock('{}'); events.stockTake(0);
assert.deepEqual(calls.splice(0),[]); // no legacy untyped cash
events.openStock('{}'); events.stockPut(0);
assert.deepEqual(calls.splice(0),[]); // no legacy untyped cash
events.openStock('{}','organization',token); events.stockTake(0);
assert.deepEqual(calls.splice(0),[['server.orgstock.cash.draft',token,1]]);
events.stockTake(0); assert.deepEqual(calls.splice(0),[]);
events.openStock('{}','organization',token); events.stockPut(0);
assert.deepEqual(calls.splice(0),[['server.orgstock.cash.draft',token,2]]);
events.openStock('{}','organization',''); events.stockPut(0); assert.deepEqual(calls.splice(0),[]);
events.openStock('{}','organization',token); events.stockExit();
assert.deepEqual(calls.splice(0),[['server.orgstock.cash.cancel',token]]);
events.openStock('{}','organization',token); events.stockTake(1);
assert.deepEqual(calls.splice(0),[['server.orgstock.resource.draft',token,3,1]]);
events.stockTake(1); assert.deepEqual(calls.splice(0),[]);
events.openStock('{}','organization',token); events.stockPut(2);
assert.deepEqual(calls.splice(0),[['server.orgstock.resource.draft',token,2,2]]);
events.openStock('{}','organization',token); events.stockPut(3);
assert.deepEqual(calls.splice(0),[['server.orgstock.resource.draft',token,1,2]]);
events.openStock('{}','organization',''); events.stockTake(2); assert.deepEqual(calls.splice(0),[]);
events.openStock('{}','organization',token); events.stockTake(4);
assert.deepEqual(calls.splice(0),[['server.orgstock.cash.cancel',token],['openWeaponStock']]);
events.openStock('{}','organization',token); events.openStock('{}','fraction',token);
assert.deepEqual(calls.splice(0),[['server.orgstock.cash.cancel',token]]); events.stockTake(0);
assert.deepEqual(calls.splice(0),[['server.fracstock.money.draft',token,1]]);
console.log('Faction and organization stock client bridges: passed');
