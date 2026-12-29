import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
const events={},calls=[],noop=()=>{};
vm.runInNewContext(fs.readFileSync('src_client/table/org.js','utf8'),{
 gm:{events:{add:(n,f)=>events[n]=f}},rpc:{register:noop},table:{getVehicles:x=>JSON.parse(x)},
 mp:{gui:{emmit:noop},events:{callRemote:(...x)=>calls.push(x)}},
 global:{antiFlood:()=>true,binderFunctions:{GameMenuClose:noop}}
});
const plate='OGV001A',token='0123456789abcdef0123456789abcdef',next='0123456789abcdef0123456789abcdee';
const menu=x=>events['client.org.main.vehicles'](false,'[]',false,JSON.stringify(x));
const ev=x=>events['client.org.main.evacuation'](x);
menu({[plate]:token});ev('OTHER');ev(plate);ev(plate);
assert.deepEqual(calls.splice(0),[['server.org.main.evacuation.confirm',plate,token]]);
menu({[plate]:token});menu({[plate]:next});ev(plate);
assert.deepEqual(calls.splice(0),[['server.org.main.evacuation.confirm',plate,next]]);
menu({[plate]:'bad'});ev(plate);assert.deepEqual(calls,[]);
console.log('Organization evacuation tablet: exact plate, single-use menu token and stale refresh passed.');
