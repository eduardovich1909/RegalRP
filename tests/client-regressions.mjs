import { platePrice, simPrice } from '../src_cef/src/views/donate/main/popup/premium-prices.mjs';
import assert from 'node:assert/strict';
import { createRequire, stripTypeScriptTypes } from 'node:module';
import vm from 'node:vm';
import fs from 'node:fs';
import { availableSpawnIds, stepSpawnId } from '../src_cef/src/views/player/newauthentication/chars/spawn/options.mjs';
const require=createRequire(import.meta.url);
vm.runInNewContext(stripTypeScriptTypes(fs.readFileSync(new URL('../src_client/utils/validator.ts',import.meta.url),'utf8')),{global,mp:{events:{callRemote(){throw Error('unexpected validator exception')}}}});
let n=0;
for(const v of ['regal_01','user0','abc']) {assert.equal(global.isInvalidLogin(v),false);n++;}
for(const v of ['', 'a!b',null,'A'.repeat(33)]) {assert.equal(global.isInvalidLogin(v),true);n++;}
for (const [v,expected] of [['name+tag@sub.example.invalid',false],['bad email@example.invalid',true],['a'.repeat(100)+'@example.invalid',true]]) {
 assert.equal(global.isInvalidEmail(v),expected);n++;
}
for(const [house,faction,org,expect] of [['-',0,0,[0]],['+',0,0,[0,2]],['-',1,0,[0,1]],['+',0,1,[0,2,1]],[undefined,0,0,[0]]]){
 let a=availableSpawnIds(house,faction,org);assert.deepEqual(a,expect);n++;
 for(let i=0;i<a.length;i++){assert.equal(stepSpawnId(a,a[i],1),a[(i+1)%a.length]);assert.equal(stepSpawnId(a,a[i],-1),a[(i+a.length-1)%a.length]);n+=2;}
}
const remember=require('../src_client/player/session-storage.ts');
let flushed=0;
const storage={data:{},flush:()=>flushed++};
const token='A'.repeat(43),calls=[];
const send=(event,value)=>calls.push([event,value]);
assert.equal(remember.resume(storage,'login',send),false);n++;
assert.equal(remember.store(storage,token),true);n++;
assert.equal(flushed,1);n++;
assert.equal(remember.resume(storage,-1,send),false);n++;
assert.equal(remember.resume(storage,'-99',send),false);n++;
assert.equal(remember.resume(storage,'login',send),true);n++;
assert.deepEqual(calls,[['server.session.resume',token]]);n++;
assert.equal(remember.store(storage,''),true);n++;
assert.equal(storage.data.regalRpRemember,undefined);n++;
storage.data.regalRpRemember='bad';
assert.equal(remember.resume(storage,'login',send),false);n++;
assert.equal(storage.data.regalRpRemember,undefined);n++;
assert.equal(remember.resume(null,'login',send),false);n++;
assert.equal(remember.store(null,token),false);n++;
const rejectedCalls=[];
assert.equal(remember.resume({data:{regalRpRemember:token},flush(){}},'login',()=>{throw Error('transport failed')}),false);n++;
assert.equal(remember.resume({data:{regalRpRemember:42},flush(){}},'login',(...args)=>rejectedCalls.push(args)),false);n++;
assert.deepEqual(rejectedCalls,[]);n++;
assert.equal(remember.store({data:{},flush(){throw Error('flush failed')}},token),false);n++;
const handlers = new Map(), remote=[], emitted=[];
const mocks = {
 gm:{events:{add:(name,fn)=>handlers.set(name,fn)}},rpc:{register:()=>{}},
 global:{renderName:{"2.5ms":"render"},isInvalidEmail:global.isInvalidEmail},
 mp:{events:{callRemote:(...a)=>remote.push(a),call:()=>{}},gui:{emmit:src=>emitted.push(src)}},
 setTimeout:()=>{},require:path=>path==='./authentication-scene'?require('../src_client/player/authentication-scene.js'):remember,translateText:x=>x
};
vm.runInNewContext(fs.readFileSync(new URL('../src_client/player/auth.js',import.meta.url),'utf8'),mocks);
handlers.get('restorepass')(1,'12345678','NewSecret12345');
assert.deepEqual(remote.pop(),['restorepass',1,'12345678','NewSecret12345']);n++;
handlers.get('client.registration.verify')('invalid');
assert.equal(remote.length,0);n++;
handlers.get('client.registration.verify')('12345678');
assert.deepEqual(remote.pop(),['server.registration.verify','12345678']);n++;
handlers.get('client.email.confirm')('mail@example.invalid','CurrentSecret123');
assert.deepEqual(remote.pop(),['server.email.confirm','mail@example.invalid','CurrentSecret123']);n++;
handlers.get('client.email.verify')('12345678');
assert.deepEqual(remote.pop(),['server.email.verify','12345678']);n++;
handlers.get('client.email.verify')('12');
assert.equal(remote.length,0);n++;
const emailWithQuote="o'hara@example.invalid";
handlers.get('client.accountStore.emailVerified')(emailWithQuote,true);
let updated;
vm.runInNewContext(emitted.pop(),{window:{accountStore:{emailVerified:(...args)=>updated=args}}});
assert.deepEqual(updated,[emailWithQuote,true]);n++;
mocks.global.binderFunctions={};
vm.runInNewContext(fs.readFileSync(new URL('../src_client/player/donatemenu.js',import.meta.url),'utf8'),mocks);
const roundId='a'.repeat(32);
handlers.get('client.sapper.view')();
assert.deepEqual(remote.pop(),['server.sapper.view']);n++;
handlers.get('client.sapper.bet')(100,roundId);
assert.deepEqual(remote.pop(),['server.sapper.bet',100,roundId]);n++;
handlers.get('client.sapper.pick')(roundId,0,2);
assert.deepEqual(remote.pop(),['server.sapper.pick',roundId,0,2]);n++;
handlers.get('client.sapper.cashout')(roundId);
assert.deepEqual(remote.pop(),['server.sapper.cashout',roundId]);n++;
assert.equal(handlers.has('client.sapper.end'),false);n++;
const resultJson=JSON.stringify({State:{Id:roundId,Revealed:[1]},Error:"test ' \""});
handlers.get('client.sapper.state')(resultJson);
let forwarded;
vm.runInNewContext(emitted.pop(),{window:{events:{callEvent:(...args)=>forwarded=args}}});
assert.deepEqual(forwarded,['cef.sapper.state',resultJson]);n++;
vm.runInNewContext(fs.readFileSync(new URL('../src_client/inventory/index.js',import.meta.url),'utf8'),mocks);
mocks.global.gamemenu=true;
const dealId='b'.repeat(32);
handlers.get('client.inventory.InitTradeData')("O'Hara",dealId);
vm.runInNewContext(emitted.pop(),{window:{events:{callEvent:(...args)=>forwarded=args}}});
assert.deepEqual(forwarded,['cef.inventory.InitTradeData',"O'Hara",dealId]);n++;
handlers.get('client.gamemenu.inventory.trade')(2,dealId);
assert.deepEqual(remote.pop(),['server.gamemenu.inventory.trade',2,dealId]);n++;
handlers.get('client.gamemenu.inventory.tradeMoney')(125,dealId);
assert.deepEqual(remote.pop(),['server.gamemenu.inventory.tradeMoney',125,dealId]);n++;
handlers.get('client.inventory.tradeMoney')('YourMoney',125,dealId);
vm.runInNewContext(emitted.pop(),{window:{events:{callEvent:(...args)=>forwarded=args}}});
assert.deepEqual(forwarded,['cef.inventory.tradeMoney','YourMoney',125,dealId]);n++;
handlers.get('client.inventory.TradeUpdate')(-2,dealId);
vm.runInNewContext(emitted.pop(),{window:{events:{callEvent:(...args)=>forwarded=args}}});
assert.deepEqual(forwarded,['cef.inventory.TradeUpdate',-2,dealId]);n++;
for(const [plate,price,currency] of [['A123B',500000,'$'],['A123A',5000,'RB'],['A121B',7000,'RB'],['A111B',10000,'RB'],['A111A',15000,'RB'],['CUSTOM',15000,'RB'],['A123BC',15000,'RB']]){
 assert.deepEqual(platePrice(plate).slice(0,2),[price,currency]);n++;
}
for(const [sim,price] of [[1,55000],[12,45000],[123,35000],[1234,25000],[12345,20000],[123456,15000],[1234567,10000],[12345678,7500],[123456789,5000],[0,0],[1.5,0]]){
 assert.equal(simPrice(sim)[0],price);n++;
}
// Focused CEF role-button keyboard activation: no repeated clicks or duplicate global shortcuts.
const {buttonKeyDown,buttonKeyUp}=await import('../src_cef/src/api/keyboard-access.mjs');
let clicks=0,prevented=0,stopped=0,disabled=false;
const target={click(){clicks++;},getAttribute(name){return name==='aria-disabled'&&disabled?'true':null;}};
const key=(value,extra={})=>({key:value,target,currentTarget:target,preventDefault(){prevented++;},stopPropagation(){stopped++;},...extra});
buttonKeyDown(key('Enter'));assert.equal(clicks,0);n++;buttonKeyUp(key('Enter'));assert.equal(clicks,1);n++;assert.equal(stopped,2);n++;
buttonKeyDown(key(' '));assert.equal(clicks,1);n++;buttonKeyUp(key(' '));assert.equal(clicks,2);n++;
buttonKeyDown(key('Enter',{repeat:true}));buttonKeyUp(key('Enter'));assert.equal(clicks,2);n++;
buttonKeyDown(key('Enter',{target:{}}));buttonKeyUp(key('Enter'));assert.equal(clicks,2);n++;
buttonKeyDown(key('Enter',{isComposing:true}));buttonKeyUp(key('Enter'));assert.equal(clicks,2);n++;
buttonKeyUp(key('ArrowDown'));assert.equal(clicks,2);n++;
buttonKeyUp(key('Enter'));assert.equal(clicks,2);n++;
buttonKeyDown(key('Enter'));disabled=true;buttonKeyUp(key('Enter'));assert.equal(clicks,2);n++;
buttonKeyDown(key('Enter'));buttonKeyUp(key('Enter'));assert.equal(clicks,2);n++;
assert.equal(prevented,stopped);n++;
console.log(n,'client validator, spawn, remembered-session, mail, Sapper, trade, premium pricing and keyboard activation checks passed');
