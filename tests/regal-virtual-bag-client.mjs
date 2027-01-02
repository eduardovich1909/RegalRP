import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
const events={},calls=[],gui=[];
const state={menuCheck:()=>false,menuOpen:()=>{},menuClose:()=>{},wait:async()=>{}};
vm.runInNewContext(fs.readFileSync(process.env.BAG_CLIENT_SOURCE||'src_client/player/simplemenu.js','utf8'),{
 gm:{events:{add:(name,cb)=>events[name]=cb},discord:()=>{}},
 mp:{gui:{emmit:(s)=>gui.push(s)},events:{callRemote:(...args)=>calls.push(args)}},
 global:state,translateText:text=>text
});
const token='0123456789abcdef0123456789abcdef';
await events['client.sm.openBlack']?.('[]',token);
assert.deepEqual(gui.splice(0),[],'old shop open is inert');
events['client.sm.click'](2);
assert.deepEqual(calls.splice(0),[],'no stale purchase');
await events['client.sm.openBagRedemption']('[]',token);
assert(gui.some(s=>s.includes('Приём игровых сумок')),'existing bag-only settlement view');
events['client.sm.click'](2);assert.deepEqual(calls.splice(0),[],'other indices are inert');
events['client.sm.click'](0);
assert.deepEqual(calls.splice(0),[['server.sm.black.redeem',token]],'cash bag remains exact typed token, not bare index');
events['client.sm.click'](0);assert.deepEqual(calls.splice(0),[],'duplicate click cannot reuse token');
await events['client.sm.openBagRedemption']('[]',token);
events['client.sm.click']('0');assert.deepEqual(calls.splice(0),[['server.sm.black.redeem',token]]);
await events['client.sm.openBagRedemption']('[]',token);
events['client.sm.exit']();assert.deepEqual(calls.splice(0),[['server.sm.black.redeem.cancel',token]]);
events['client.sm.click'](0);assert.deepEqual(calls.splice(0),[]);
gui.length=0;await events['client.sm.openBagRedemption']('[]','');
events['client.sm.click'](0);assert.deepEqual(calls.splice(0),[],'invalid token does not route any purchase');assert.deepEqual(gui,[]);
await events['client.sm.open']('fraction','icon','[]');events['client.sm.click'](0);assert.deepEqual(calls.splice(0),[['server.sm.fraction',0]]);
await events['client.sm.openShop']('[]');events['client.sm.click'](0);assert.deepEqual(calls.splice(0),[['server.sm.shop',0]]);
console.log('Retired black shop bridge; authenticated bag-only settlement and ordinary shops remain intact.');
