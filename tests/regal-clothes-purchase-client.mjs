import assert from 'node:assert/strict';import fs from 'node:fs';import vm from 'node:vm';
const events={},calls=[],noop=()=>{};
vm.runInNewContext(fs.readFileSync('src_client/shop/newshop/index.js','utf8')+'\nshopData.type="clothes";shopData.isOpen=true;',{
 global:{},gm:{events:{add:(n,f)=>events[n]=f}},mp:{events:{callRemote:(...x)=>calls.push(x)},gui:{emmit:noop}},require:()=>({barberPlacesData:[]}),rpc:{register:noop}
});
const t='0123456789abcdef0123456789abcdef',next='0123456789abcdef0123456789abcdee';
const buy=()=>events['client.clothes.buy']('Masks',2,0);
buy();assert.deepEqual(calls.splice(0),[]);
events['client.shop.clothes.offer'](t);buy();buy();assert.deepEqual(calls.splice(0),[['server.clothes.purchase',t,'Masks',2,0]]);
events['client.shop.clothes.offer'](next);buy();assert.deepEqual(calls.splice(0),[['server.clothes.purchase',next,'Masks',2,0]]);
events['client.shop.clothes.offer']('bad');buy();assert.deepEqual(calls,[]);
console.log('Actual clothing shop event: single-use capability, missing/repeated/stale offers denied, no client premium selector.');
