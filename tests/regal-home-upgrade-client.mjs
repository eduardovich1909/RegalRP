import assert from 'node:assert/strict';import fs from 'node:fs';import vm from 'node:vm';
const events={},calls=[],noop=()=>{};
vm.runInNewContext(fs.readFileSync('src_client/phone/property/house.js','utf8'),{gm:{events:{add:(n,f)=>events[n]=f},discord:noop},rpc:{register:noop},mp:{gui:{emmit:noop},events:{callRemote:(...x)=>calls.push(x),call:noop}},global:{getAreaName:()=>''},translateText:x=>x});
const med='0123456789abcdef0123456789abcdef',alarm='0123456789abcdef0123456789abcdee',next='0123456789abcdef0123456789abcded';
const init=(map,furniture={},id=7)=>events['client.phone.house.init']('[]','[]','{}',JSON.stringify({id,isOwner:true,scope:'scope7'}),'{"x":0,"y":0,"z":0}','{}','[]',JSON.stringify(map),null,JSON.stringify(furniture));
const buy=name=>events['client.phone.house.fBuy'](name);
const load=id=>events['client.phone.house.load'](id);
const close=()=>events['client.phone.house.close']();
init({1:med});buy('Домашняя аптечка');assert.deepEqual(calls.splice(0),[],'unsolicited init must not authorize purchase');
load(7);assert.deepEqual(calls.splice(0),[['server.phone.house.load',7]]);
init({1:med}, {}, 8);buy('Домашняя аптечка');assert.deepEqual(calls.splice(0),[],'wrong house snapshot cannot authorize');
init({1:med,2:alarm});buy('Домашняя аптечка');buy('Домашняя аптечка');buy('Сигнализация');assert.deepEqual(calls.splice(0),[['server.house.upgrade.confirm',1,med]]);
init({2:alarm});init({2:next});buy('Сигнализация');assert.deepEqual(calls.splice(0),[['server.house.upgrade.confirm',2,next]]);
init({1:'bad'});buy('Домашняя аптечка');buy('Сигнализация');assert.deepEqual(calls.splice(0),[]);
init({}, {shop:med});buy('Шкаф');assert.deepEqual(calls.splice(0),[['server.furniture.cash.confirm',med,'Шкаф']]);
init({1:med});close();buy('Домашняя аптечка');assert.deepEqual(calls.splice(0),[],'closing drops capability');
console.log('Owned home actual phone flags: requested house scope, distinct exact one-use actions, stale/missing token rejection, ordinary furniture unaffected.');

