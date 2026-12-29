import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
const events={},calls=[];
const state={menuCheck:()=>false,menuOpen:()=>{},menuClose:()=>{},wait:async()=>{}};
vm.runInNewContext(fs.readFileSync(process.env.BAG_CLIENT_SOURCE||'src_client/player/simplemenu.js','utf8'),{
 gm:{events:{add:(name,cb)=>events[name]=cb},discord:()=>{}},
 mp:{gui:{emmit:()=>{}},events:{callRemote:(...args)=>calls.push(args)}},
 global:state,translateText:text=>text
});
const token='0123456789abcdef0123456789abcdef';
await events['client.sm.openBlack']('[]',token);
events['client.sm.click'](0);
assert.deepEqual(calls.splice(0),[['server.sm.black.redeem',token]],'cash bag must use exact typed market token, not bare index');
events['client.sm.click'](0);assert.deepEqual(calls.splice(0),[],'duplicate click cannot reuse token');
await events['client.sm.openBlack']('[]',token);
events['client.sm.click'](2);assert.deepEqual(calls.splice(0),[['server.sm.black',2]],'other market actions unchanged');
events['client.sm.click']("0");assert.deepEqual(calls.splice(0),[['server.sm.black.redeem',token]],'string zero uses typed route too');
await events['client.sm.openBlack']('[]',token);
events['client.sm.exit']();assert.deepEqual(calls.splice(0),[['server.sm.black.redeem.cancel',token]]);
events['client.sm.click'](0);assert.deepEqual(calls.splice(0),[]);
await events['client.sm.openBlack']('[]','');
events['client.sm.click'](0);assert.deepEqual(calls.splice(0),[],'no source/token does not send a bare redemption');
await events['client.sm.open']('fraction','icon','[]');
events['client.sm.click'](0);assert.deepEqual(calls.splice(0),[['server.sm.fraction',0]]);
await events['client.sm.openShop']('[]');events['client.sm.click'](0);assert.deepEqual(calls.splice(0),[['server.sm.shop',0]]);
console.log('Virtual cash bag actual menu bridge checks passed.');
