import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
const read=p=>fs.readFileSync(new URL('../'+p,import.meta.url),'utf8');
const token='1234567890abcdef1234567890abcdef';
function setup(){
 const handlers=new Map(),remote=[],calls=[];
 const sandbox={global:{menuCheck:()=>false,menuOpen:()=>{},menuClose:()=>{}},
  gm:{events:{add:(n,f)=>handlers.set(n,f)},discord:()=>{}},translateText:x=>x,
  mp:{events:{call:(n,...a)=>handlers.get(n)?.(...a),callRemote:(...a)=>remote.push(a)},gui:{emmit:x=>calls.push(x)}}};
 vm.runInNewContext(read('src_client/house/rieltagency.js'),sandbox);
 return {handlers,remote,calls,sandbox};
}
test('realty purchase uses matching menu token once and does not send close before buy',()=>{
 const {handlers,remote}=setup();
 handlers.get('client.rieltagency.open')(500,'[]',0,'[]',0,token);
 handlers.get('client.rieltagency.buy')(101,0);handlers.get('client.rieltagency.buy')(101,0);
 assert.deepEqual(remote,[['server.rieltagency.buy',101,0,token]]);
});
test('explicit close consumes exact token, invalid opening never activates purchase',()=>{
 const {handlers,remote}=setup();
 handlers.get('client.rieltagency.open')(500,'[]',0,'[]',0,token);
 handlers.get('client.rieltagency.close')();handlers.get('client.rieltagency.buy')(101,0);
 assert.deepEqual(remote,[['server.rieltagency.close',token]]);
 handlers.get('client.rieltagency.open')(500,'[]',0,'[]',0,'invalid');
 handlers.get('client.rieltagency.buy')(101,0);
 assert.equal(remote.length,1);
});
test('server uses exact live access and durable debit before marker, no old wallet path',()=>{
 const s=read('dotnet/resources/NeptuneEvo/Houses/Rieltagency/Repository.cs');
 const buy=s.slice(s.indexOf('public static void OnBuy('));
 for(const marker of ['TryConsume','CommitShopSale','RealtorInfoStore.Pay','CanAccess','ReferenceEquals','MatchesListing']) assert.ok(buy.includes(marker),marker);
 assert.ok(buy.indexOf('CommitShopSale') < buy.indexOf('"client.rieltagency.addBlip"'));
 assert.doesNotMatch(buy,/Wallet\.Change\(/);
 assert.match(read('dotnet/resources/NeptuneEvo/Houses/Rieltagency/Events.cs'),/OnBuyInfo\(ExtPlayer player, int id, int type, string token\)/);
});

test('catalog additions from an older menu are discarded',()=>{
 const {handlers,calls}=setup();
 handlers.get('client.rieltagency.open')(500,'[]',0,'[]',0,token);
 const initial=calls.length;handlers.get('client.rieltagency.addRange')('[]','[]','ffffffffffffffffffffffffffffffff');
 assert.equal(calls.length,initial);handlers.get('client.rieltagency.addRange')('[]','[]',token);assert.equal(calls.length,initial+2);
});
