import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
const events={},calls=[],views=[];
const noop=()=>{}, table=new Proxy({},{get:()=>noop});
vm.runInNewContext(fs.readFileSync('src_client/table/org.js','utf8'),{
  gm:{events:{add:(n,f)=>events[n]=f}},rpc:{register:noop},table,
  mp:{gui:{emmit:x=>views.push(x)},events:{callRemote:(...a)=>calls.push(a)}},
  global:{binderFunctions:{GameMenuClose:noop}}
});
const token='0123456789abcdef0123456789abcdef',other='0123456789abcdef0123456789abcdee';
const init=t=>events['client.org.main.mainInit']('{}','{}','{}','{}','{}','{}','{}','{}',t);
const dissolve=()=>events['client.org.main.disolver']();
init(undefined);dissolve();init('invalid');dissolve();assert.deepEqual(calls.splice(0),[]);
init(token);dissolve();dissolve();assert.deepEqual(calls.splice(0),[['server.org.main.disolver.confirm',token]]);
init(token);init(other);dissolve();assert.deepEqual(calls.splice(0),[['server.org.main.disolver.confirm',other]]);
init(token);init('');dissolve();assert.deepEqual(calls.splice(0),[]);
assert.ok(views.some(x=>x.includes('table.mainInit')));
console.log('Actual family tablet bridge: exact typed, single-use, replaced and invalid dissolution offers passed.');
