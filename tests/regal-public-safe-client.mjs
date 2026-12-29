import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
const events={},calls=[];
vm.runInNewContext(fs.readFileSync(process.env.PUBLIC_SAFE_CLIENT_SOURCE||'src_client/player/dial.js','utf8'),{
 gm:{events:{add:(name,cb)=>events[name]=cb}},
 mp:{gui:{emmit:()=>{}},events:{callRemote:(...args)=>calls.push(args)}},
 global:{menuOpen:()=>{},menuClose:()=>{}}
});
const token='0123456789abcdef0123456789abcdef';
events.dial('open',180,false,token);
events.dial('call',true,180);
assert.deepEqual(calls.splice(0),[['server.safe.dial',token,180]],'public safe must submit exact token and actual UI angle');
events.dial('call',true,180);
assert.deepEqual(calls.splice(0),[],'duplicate public stage cannot become bare house callback');
events.dial('open',90,true,token);
events.dial('call',true,91);
assert.deepEqual(calls.splice(0),[['server.safe.dial',token,91]],'server decides correct angle, not client boolean');
events.dial('open',90,true,token);
events.dial('call',true,NaN);
assert.deepEqual(calls.splice(0),[],'invalid angle cannot fall back to bare challenge');
events.dial('open',90,false,token);
events.dial('close');
events.dial('call',true,90);
assert.deepEqual(calls.splice(0),[],'closed public UI cannot call bare house callback');
events.dial('open',90,false);
events.dial('call',true,90);
assert.deepEqual(calls.splice(0),[['dialPress',true]],'existing house callback remains unchanged');
console.log('Public safe typed actual dial bridge and separate house callback checks passed.');
