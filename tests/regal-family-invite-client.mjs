import assert from 'node:assert/strict';import fs from 'node:fs';import vm from 'node:vm';
const events={},calls=[],noop=()=>{},g={menuOpened:false,menuOpen:noop,menuClose:noop};
vm.runInNewContext(fs.readFileSync('src_client/player/confirm.js','utf8'),{global:g,gm:{events:{add:(n,f)=>events[n]=f},discord:noop},mp:{gui:{emmit:noop,cursor:{}},events:{callRemote:(...args)=>calls.push(args),call:noop}},translateText:x=>x});
const first='FamilyInvite:0123456789abcdef0123456789abcdef',next='FamilyInvite:0123456789abcdef0123456789abcdee';
events.openDialog(first,'invite');events['client:OnDialogCallback'](true);events['client:OnDialogCallback'](true);
events.openDialog(next,'invite');events['client:OnDialogCallback'](false);events['client:OnDialogCallback'](true);
assert.deepEqual(calls,[['dialogCallback',first,true],['dialogCallback',next,false]]);
console.log('Actual dialog bridge forwards exact opaque family invite accept/decline and clears after each choice.');
