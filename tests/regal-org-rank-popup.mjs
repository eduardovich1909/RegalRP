import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import vm from 'node:vm';
import {test} from 'node:test';

function table(){
 const actions=[],requests=[];
 const source=readFileSync('src_cef/src/views/player/menu/elements/fractions/data.js','utf8')
   .replace(/^import .*?;\s*$/gm,'').replace(/export const /g,'const ')
   +'\nthis.api={setTableType,setView,setPopup,getPopupData,onUpdateRank};';
 const ctx=vm.createContext({writable:()=>({set(){}}),executeClientToGroup:(...a)=>actions.push(a),
   executeClientAsyncToGroup:name=>new Promise(resolve=>requests.push({name,resolve}))});
 vm.runInContext(source,ctx);return {...ctx.api,actions,requests};
}
const ranks=JSON.stringify([{id:1,name:'Member'}]);
const flush=()=>new Promise(resolve=>setImmediate(resolve));
test('out-of-order rank reads cannot replace the latest selected member or target',async()=>{
 const t=table();t.onUpdateRank('First','','','updatePlayerRank',11);t.onUpdateRank('Second','','','updatePlayerRank',22);
 t.requests[1].resolve(ranks);await flush();assert.equal(t.getPopupData().headerTitle,'Second');
 t.requests[0].resolve(ranks);await flush();assert.equal(t.getPopupData().headerTitle,'Second');
 t.getPopupData().callback(1);assert.deepEqual(t.actions.at(-1),['updatePlayerRank',22,1]);
});
test('opening a new rank selector retires an already-created callback',async()=>{
 const t=table();t.onUpdateRank('First','','','updatePlayerRank',11);t.requests[0].resolve(ranks);await flush();
 const old=t.getPopupData().callback;t.onUpdateRank('Second','','','updateVehicleRank','ABC');const before=t.actions.length;old(1);
 assert.equal(t.actions.length,before);t.requests[1].resolve(ranks);await flush();t.getPopupData().callback(1);assert.deepEqual(t.actions.at(-1),['updateVehicleRank','ABC',1]);
});
test('rank lookup abandoned on navigating to another subpage or opening a new confirmation',async()=>{
 const t=table();t.onUpdateRank('First','','','updatePlayerRank',11);t.setView('Parking');t.requests[0].resolve(ranks);await flush();assert.equal(t.getPopupData(),null);
 t.onUpdateRank('Second','','','updatePlayerRank',22);t.setPopup('Confirm',{headerTitle:'Other'});t.requests[1].resolve(ranks);await flush();assert.equal(t.getPopupData().headerTitle,'Other');
});
test('empty ranks never open an unusable selector; custom form callback stays supported',async()=>{
 const t=table();t.onUpdateRank('Empty','','','updatePlayerRank',11);t.requests[0].resolve('[]');await flush();assert.equal(t.getPopupData(),null);
 let selected;t.onUpdateRank('Form','','',null,null,r=>selected=r);t.setPopup();t.requests[1].resolve(ranks);await flush();t.getPopupData().callback(1);assert.equal(selected,1);
});
