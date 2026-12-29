import assert from 'node:assert/strict';import fs from 'node:fs';import vm from 'node:vm';
const events={},calls=[],noop=()=>{};
const c={gm:{events:{add:(n,f)=>events[n]=f},discord:noop},rpc:{register:noop},mp:{gui:{emmit:noop},events:{callRemote:(...x)=>calls.push(x),call:(n,...x)=>events[n]?.(...x)}},global:{getAreaName:()=>'',menuCheck:()=>false,menuOpen:noop,menuClose:noop},translateText:x=>x};
vm.createContext(c);vm.runInContext(fs.readFileSync('src_client/house/index.js','utf8'),c);vm.runInContext(fs.readFileSync('src_client/phone/property/house.js','utf8'),c);
const first='0123456789abcdef0123456789abcdef',next='0123456789abcdef0123456789abcdee';
events['client.furniture.open']('[]',first);events['client.furniture.buy']('Шкаф',0);events['client.furniture.buy']('Шкаф',0);assert.deepEqual(calls.splice(0),[['server.furniture.cash.confirm',first,'Шкаф']]);
events['client.furniture.cash.offer'](next);events['client.furniture.buy']('Стол',0);assert.deepEqual(calls.splice(0),[['server.furniture.cash.confirm',next,'Стол']]);
events['client.furniture.buy']('Стол',1);assert.deepEqual(calls.splice(0),[['server.furniture.buy','Стол',1]]); // untouched legacy craft until 80B
const init=offers=>events['client.phone.house.init']('[]','[]','{}','{}','{}','{}','[]','{}',null,JSON.stringify(offers));
init({0:first,1:next});events['client.phone.house.fUse'](1,0);events['client.phone.house.fUse'](0,0);assert.deepEqual(calls.splice(0),[['server.furniture.sell.confirm',next,1]]);
events['client.phone.house.fUse'](0,1);assert.deepEqual(calls.splice(0),[['server.house.furniture.use',0,1]]);
init({shop:first});events['client.phone.house.fBuy']('Шкаф');assert.deepEqual(calls.splice(0),[['server.furniture.cash.confirm',first,'Шкаф']]);
init({0:'bad'});events['client.phone.house.fUse'](0,0);assert.deepEqual(calls.splice(0),[]);
console.log('Actual furniture NPC/phone bridge: typed rotating cash token, exact unset sale token, no duplicate, old craft/edit preserved.');
