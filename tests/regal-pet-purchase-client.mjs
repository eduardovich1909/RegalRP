import assert from 'node:assert/strict';import fs from 'node:fs';import vm from 'node:vm';
const events={},calls=[],noop=()=>{},g={menuCheck:()=>false,menuOpen:noop,menuClose:noop,wait:async()=>{},createCamera:noop,cameraManager:{stopCamera:noop},localplayer:{setRotation:noop},lastCheck:0};
class Vector3{constructor(x,y,z){Object.assign(this,{x,y,z})}}
vm.runInNewContext(fs.readFileSync('src_client/player/petshop.js','utf8'),{global:g,gm:{events:{add:(n,f)=>events[n]=f}},mp:{events:{callRemote:(...x)=>calls.push(x)},gui:{emmit:noop},peds:{new:()=>({destroy:noop})},Vector3}});
const token='0123456789abcdef0123456789abcdef',next='0123456789abcdef0123456789abcdee';
events.buyPet();assert.deepEqual(calls.splice(0),[]);
await events.openPetshop('["Husky","Cat"]','[1,2]','[100,100]',500,token);
events.petshop('model',1);g.lastCheck=0;events.buyPet();g.lastCheck=0;events.buyPet();
assert.deepEqual(calls.splice(0),[['server.petshop.purchase',token,'Cat']]);
await events.openPetshop('["Husky"]','[1]','[100]',500,next);g.lastCheck=0;events.closePetshop();g.lastCheck=0;events.closePetshop();
assert.deepEqual(calls.splice(0),[['server.petshop.cancel',next]]);
await events.openPetshop('["Husky"]','[1]','[100]',500,'bad');g.lastCheck=0;events.buyPet();assert.deepEqual(calls,[]);
console.log('Actual pet shop bridge: exact single-use purchase/cancel, absent or malformed offers inert.');
