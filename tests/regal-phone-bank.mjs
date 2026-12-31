import assert from 'node:assert/strict';
import test from 'node:test';
import vm from 'node:vm';
import {readFileSync} from 'node:fs';
import {createRequire} from 'node:module';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
const src=fileURLToPath(new URL('../src_client/phone/bank.js',import.meta.url));
function harness(){
 const handlers={},remote=[],emitted=[],global={isPhoneOpen:true,loggedin:true};
 vm.runInNewContext(readFileSync(src,'utf8'),{global,require:createRequire(src),gm:{events:{add:(n,f)=>handlers[n]=f}},mp:{events:{callRemote:(...v)=>remote.push(v)},gui:{emmit:code=>emitted.push(code)}}},{filename:src});
 return{handlers,remote,emitted,global};
}
const token='a'.repeat(32),req='quote-ab123';
test('phone bank forwards only a valid quote request from active phone',()=>{
 const {handlers,remote,global}=harness();
 const quote=handlers['client.phone.bank.quote'];
 quote(req,880000002,5);quote(req,4386,5);quote(req,880000002,-1);quote(req,880000002,2.2);quote('bad$req',880000002,5);quote(req,880000002,2147483648);
 global.isPhoneOpen=false;quote(req,880000002,5);
 assert.equal(JSON.stringify(remote),JSON.stringify([['server.phone.bank.quote',req,880000002,5]]));
});
test('confirmation forwards only server token, not recipient/amount and rejects malformed data',()=>{
 const {handlers,remote}=harness();
 const confirm=handlers['client.phone.bank.confirm'];
 confirm(req,token,true);confirm(req,token,false);confirm(req,token,1);confirm(req,'bad',true);confirm(req,token,true,880000002,55);
 assert.equal(JSON.stringify(remote),JSON.stringify([['server.phone.bank.confirm',req,token,true],['server.phone.bank.confirm',req,token,false],['server.phone.bank.confirm',req,token,true]]));
});
test('quote response is typed and safely embedded; invalid/stale closed responses never emit',()=>{
 const {handlers,emitted,global}=harness();
 const response=handlers['client.phone.bank.quoteResult'];
 response(JSON.stringify({request:req,code:'ready',token,number:880000002,name:'<x> "A"',amount:5,fee:0,balance:10}));
 response(JSON.stringify({request:req,code:'ready',token,number:880000002,name:'A',amount:5,fee:1,balance:10}));
 response('not json');global.isPhoneOpen=false;response(JSON.stringify({request:req,code:'funds'}));
 assert.equal(emitted.length,1);assert.ok(!emitted[0].includes('<x>'));
 let result;vm.runInNewContext(emitted[0],{window:{listernEvent:(event,data)=>{assert.equal(event,'phoneBankQuote');result=data;}}});
 assert.equal(result.name,'<x> "A"');assert.equal(result.amount,5);
});
test('no fabricated success event or malformed token',()=>{
 const {handlers,emitted}=harness();
 const response=handlers['client.phone.bank.transferResult'];
 response(JSON.stringify({request:req,token,code:'unconfirmed'}));response(JSON.stringify({request:req,token:'bad',code:'committed'}));response(JSON.stringify({request:req,token,code:'bogus'}));
 assert.equal(emitted.length,1);assert.ok(emitted[0].includes('unconfirmed'));
});
