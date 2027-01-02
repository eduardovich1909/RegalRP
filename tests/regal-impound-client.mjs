import assert from 'node:assert/strict';
import fs from 'node:fs';import vm from 'node:vm';import {createRequire} from 'node:module';
const events={},calls=[],views=[],noop=()=>{};
const require=createRequire(new URL('../src_client/vehicle/ticket.js',import.meta.url));
vm.runInNewContext(fs.readFileSync('src_client/vehicle/ticket.js','utf8'),{require,gm:{events:{add:(n,f)=>events[n]=f},discord:noop},mp:{gui:{emmit:script=>views.push(script)},events:{callRemote:(...x)=>calls.push(x),add:noop,remove:noop},game:{vehicle:{getDisplayNameFromVehicleModel:()=> 'Coquette D10'}}},global:{menuCheck:()=>false,menuOpen:noop,menuClose:noop},translateText:x=>x});
const token='0123456789abcdef0123456789abcdef',next='0123456789abcdef0123456789abcdee';
const init=map=>events['client.ticket.myOpen']('[]',JSON.stringify(map));
const pay=id=>events['client.ticket.payment'](id);
init({});pay(1);assert.deepEqual(calls.splice(0),[]);
init({1:token,2:next});pay(3);pay(1);pay(1);assert.deepEqual(calls.splice(0),[['server.ticket.payment.confirm',1,token]]);
init({1:token});init({1:next});pay(1);assert.deepEqual(calls.splice(0),[['server.ticket.payment.confirm',1,next]]);
init({1:'bad'});pay(1);assert.deepEqual(calls,[]);
// Verify actual ticket projection while keeping payment identifiers unchanged.
function joaat(value){let h=0;for(const c of value){h=(h+c.charCodeAt(0))>>>0;h=(h+(h<<10))>>>0;h^=h>>>6;}h=(h+(h<<3))>>>0;h^=h>>>11;return(h+(h<<15))>>>0;}
let modelRows;
events['client.ticket.myOpen'](JSON.stringify([{Id:44,Model:'camry'},{Id:45,Model:String(joaat('camry'))},{Id:46,Model:String(joaat('coquette4'))}]),JSON.stringify({44:token}));
vm.runInNewContext(views.at(-1),{window:{router:{setView:(route,json)=>{assert.equal(route,'PlayerTickets');modelRows=JSON.parse(json);}}}});
assert.deepEqual(modelRows.map(x=>[x.Id,x.Model]),[[44,'Toyota Camry · RL'],[45,'Toyota Camry · RL'],[46,'Coquette D10']]);
pay(44);pay(44);assert.deepEqual(calls.splice(0),[['server.ticket.payment.confirm',44,token]]);
console.log('Impound actual ticket UI: single-use exact persisted ticket, missing/stale offers rejected, real model display preserves ID.');
