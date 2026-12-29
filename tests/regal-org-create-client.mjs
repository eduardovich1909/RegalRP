import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
const events={},calls=[],views=[];
vm.runInNewContext(fs.readFileSync('src_client/table/orgCreate.js','utf8'),{
  gm:{events:{add:(n,f)=>events[n]=f}},mp:{gui:{emmit:x=>views.push(x)},events:{callRemote:(...a)=>calls.push(a)}},
  global:{menuCheck:()=>false,menuOpen:()=>{},menuClose:()=>{},antiFlood:()=>true}
});
const token='0123456789abcdef0123456789abcdef',other='0123456789abcdef0123456789abcdee';
events['client.org.create.init'](250000,'');events['client.org.create.buy'](true,'Test');assert.deepEqual(calls.splice(0),[]);
events['client.org.create.init'](250000,token);assert.ok(views.some(v=>v.includes('FractionsCreate')&&v.includes('250000')));
events['client.org.create.buy'](true,'Test Family');assert.deepEqual(calls.splice(0),[['server.org.create.confirm',token,true,'Test Family']]);
events['client.org.create.buy'](false,'Other');assert.deepEqual(calls.splice(0),[]);
events['client.org.create.retry'](other);events['client.org.create.buy'](false,'Other');assert.deepEqual(calls.splice(0),[['server.org.create.confirm',other,false,'Other']]);
events['client.org.create.close']();assert.deepEqual(calls.splice(0),[]);
events['client.org.create.init'](250000,token);events['client.org.create.close']();assert.deepEqual(calls.splice(0),[['server.org.create.cancel',token]]);
events['client.org.create.init'](250000,token);events['client.org.create.init'](300000,other);assert.ok(views.some(v=>v.includes('300000')));events['client.org.create.buy'](true,'Fresh');assert.deepEqual(calls.splice(0),[['server.org.create.confirm',other,true,'Fresh']]);
console.log('Actual family creation bridge: typed NPC offer, one use, retry, cancellation and refreshed configured price passed.');
