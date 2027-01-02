import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
const handlers = new Map(), remote = [], local = [], emitted = [];
const globals = {loggedin:true, renderName:{'1s':'tick'}, binderFunctions:{}};
vm.runInNewContext(fs.readFileSync(new URL('../src_client/player/donatemenu.js', import.meta.url), 'utf8'), {
  global:globals,
  gm:{events:{add:(name, fn)=>handlers.set(name, fn)}, discord:()=>{}},
  rpc:{register:()=>{}},
  mp:{events:{callRemote:(...args)=>remote.push(args), call:(...args)=>local.push(args)},gui:{emmit:v=>emitted.push(v)}},
  translateText:x=>x,
  setTimeout:()=>1,clearTimeout:()=>{},
});
assert.equal(typeof handlers.get('donbuy'), 'function');
globals.binderFunctions.o_donate();
assert.deepEqual(emitted, [], 'old F9 bind must remain retired');
const attempt = (...args) => {
  remote.length = 0; local.length = 0; emitted.length = 0;
  handlers.get('donbuy')(...args);
  assert.deepEqual(remote, [], 'old gift action must not call any server event');
  assert.deepEqual(emitted, [], 'old gift action must not report UI success or mutate balance');
  assert.deepEqual(local, [['notify', 1, 9, 'Премиальная валюта привязана к аккаунту. Передача другим игрокам недоступна.', 5000]]);
};
for (const legacyID of [999,'999']) {
  for (const [login,amount] of [['offline',25],['online',9999],['self',500],['invalid',0],[null,null],[undefined,undefined],['unknown',-1],['duplicate',50],['duplicate',50]]) attempt(legacyID,login,amount);
}
remote.length = 0; local.length = 0;
handlers.get('donbuy')(7,'slot', 1);
handlers.get('client.donate.change')(125);
handlers.get('client.donate.buy.premium')(4);
handlers.get('client.donate.buyVehNumber')('REGAL');
handlers.get('client.donate.buySim')('123456');
handlers.get('client.donate.reward')();
assert.deepEqual(remote, [['donate',7,'slot'],['server.donate.change',125],['server.donate.buy.premium',4],['server.donate.buyVehNumber','REGAL'],['server.donate.buySim','123456'],['server.donate.reward']]);
assert.deepEqual(local, [], 'unrelated purchases and currency conversion must not be retired');
console.log('PASS: native old RB gift binding rejects numeric/string IDs, malformed and repeated attempts, no remote or UI success; F9 remains retired, unrelated routes preserved.');
