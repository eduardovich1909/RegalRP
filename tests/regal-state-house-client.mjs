import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
const events={},calls=[];
vm.runInNewContext(fs.readFileSync('src_client/house/index.js','utf8'),{
  gm:{events:{add:(n,f)=>events[n]=f},discord:()=>{}},
  mp:{gui:{emmit:()=>{}},events:{call:(n,...a)=>events[n]?.(...a),callRemote:(...a)=>calls.push(a)}},
  global:{menuCheck:()=>false,menuOpen:()=>{},menuClose:()=>{}},translateText:s=>s
});
const token='0123456789abcdef0123456789abcdef',other='0123456789abcdef0123456789abcdee';
events['client.houseinfo.open']('{}',token);events['client.houseinfo.action']('buy');
assert.deepEqual(calls.splice(0),[['server.house.statebuy',token]]);
events['client.houseinfo.action']('buy');assert.deepEqual(calls.splice(0),[]);
events['client.houseinfo.open']('{}','');events['client.houseinfo.action']('buy');assert.deepEqual(calls.splice(0),[]);
events['client.houseinfo.open']('{}',token);events['client.houseinfo.action']('int');
assert.deepEqual(calls.splice(0),[['server.house.statebuy.cancel',token],['server.houseinfo.action','int']]);
events['client.houseinfo.open']('{}',token);events['client.houseinfo.close']();assert.deepEqual(calls.splice(0),[['server.house.statebuy.cancel',token]]);
events['client.houseinfo.open']('{}',token);events['client.houseinfo.open']('{}',other);events['client.houseinfo.action']('buy');
assert.deepEqual(calls.splice(0),[['server.house.statebuy.cancel',token],['server.house.statebuy',other]]);
console.log('Actual state house selection bridge: typed one-use purchase, cancellation, unchanged preview passed.');
