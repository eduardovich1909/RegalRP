import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
const events={},calls=[],views=[],noop=()=>{};
vm.runInNewContext(fs.readFileSync('src_client/table/org.js','utf8'),{
 gm:{events:{add:(n,f)=>events[n]=f}},rpc:{register:noop},table:new Proxy({},{get:()=>noop}),
 mp:{gui:{emmit:x=>views.push(x)},events:{callRemote:(...x)=>calls.push(x)}},
 global:{antiFlood:()=>true,binderFunctions:{GameMenuClose:noop}}
});
const stock='0123456789abcdef0123456789abcdef',office='0123456789abcdef0123456789abcdee',next='0123456789abcdef0123456789abcded';
const init=(st,of,action)=>events['client.org.main.setUpgrate']('[]',st,of,action);
const buy=type=>events['client.org.main.buyUpgrate'](type);
init(stock,office,2);buy('upgrades');buy('upgrades');buy('upgrade');assert.deepEqual(calls.splice(0),[['server.org.main.upgrade.confirm',1,stock]]);
init('',office,2);buy('upgrade');buy('upgrade');assert.deepEqual(calls.splice(0),[['server.org.main.upgrade.confirm',2,office]]);
init(stock,office,2);init('',next,3);buy('upgrade');assert.deepEqual(calls.splice(0),[['server.org.main.upgrade.confirm',3,next]]);
init('bad','bad',0);buy('upgrade');buy('upgrades');assert.deepEqual(calls.splice(0),[]);
buy('updtype');buy('Armor');assert.deepEqual(calls.splice(0),[['server.org.main.buyUpgrate','updtype'],['server.org.main.buyUpgrate','Armor']]);
assert.ok(views.some(v=>v.includes('table.upgrate')));
console.log('Family upgrade actual tablet bridge: single-use warehouse/cash office/RB office, stale/invalid token and untouched type/scheme routing passed.');
