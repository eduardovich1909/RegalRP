import assert from 'node:assert/strict';
import {readFileSync as read} from 'node:fs';
import vm from 'node:vm';
import {stripTypeScriptTypes} from 'node:module';
import {registrationIssues} from '../src_cef/src/api/regal-registration.ts';
const native={global:{},mp:{events:{callRemote(){throw Error('unexpected validator exception')}}}};
vm.runInNewContext(stripTypeScriptTypes(read('src_client/utils/validator.ts','utf8')),native);
assert.match(read('src_client/index.js','utf8'),/require\('\.\/utils\/validator\.ts'\)/);
assert.match(read('src_cef/src/views/player/newauthentication/start/registration/index.svelte','utf8'),/api\/regal-registration\.ts/);
for (const login of ['', 'a', 'Ab_1','a'.repeat(32),'a'.repeat(33),'русский','hello world','foo-bar',null]) {
  assert.equal(registrationIssues(login,'x@y.test','1234567890','1234567890').login,native.global.isInvalidLogin(login));
}
for (const email of ['', 'x@y','x@y.test','x @y.test','a'.repeat(100)+'@b.co',null]) {
  assert.equal(registrationIssues('regal',email,'1234567890','1234567890').email,native.global.isInvalidEmail(email));
}
assert.deepEqual(registrationIssues('regal','x@y.test','1234567890','1234567890'),{login:false,email:false,password:false,repeat:false});
assert.equal(registrationIssues('regal','x@y.test','123456789','123456789').password,true);
assert.equal(registrationIssues('regal','x@y.test','a'.repeat(129),'a'.repeat(129)).password,true);
assert.equal(registrationIssues('regal','x@y.test','1234567890','1234567899').repeat,true);
for (const [name, invalidCharacters, capitalized] of [['Pavel',false,true],['McCry',false,true],['ABC',false,false],['pavel',false,false],['Павел',true,false],['A-1',true,true],['',false,true]]) {
  assert.equal(native.global.checkName(name),invalidCharacters, name);
  assert.equal(native.global.checkName2(name),capitalized,name);
}
const failures=[];const isolated={global:{},mp:{events:{callRemote:(...args)=>failures.push(args)}}};
vm.runInNewContext(stripTypeScriptTypes(read('src_client/utils/validator.ts','utf8')),isolated);
assert.equal(isolated.global.checkName2(null),false);
assert.deepEqual(failures[0].slice(0,3),['client_trycatch','utils/validator','checkName2']);
const base='src_cef/src/views/player/newauthentication/';
const css=read(base+'regal-figma-entry.css','utf8');
assert.match(css,/--figma-panel:rgba\(23,25,32,\.38\)/);
assert.match(css,/--figma-inset:rgba\(255,255,255,\.075\)/);
assert.match(css,/--figma-selected:rgba\(214,41,62,\.13\)/);
assert.doesNotMatch(css,/backdrop-filter\s*:/);
assert.match(css,/\.regal-figma-glass\s*\{/);
for(const file of ['start/authentication/index.svelte','start/registration/index.svelte','start/restore/index.svelte','start/welcome.svelte','chars/spawn/spawn.svelte']) assert.match(read(base+file,'utf8'),/regal-figma-glass/,file);
const reg=read(base+'start/registration/index.svelte','utf8');
assert.match(reg,/registrationIssues\(regusername,regemail,regpass1,regpass2\)/);
assert.match(reg,/if\(valid\)executeClient\("client:OnSignUpv2"/);
console.log('PASS layered glass source, native-parity registration fields, exact button binding');
