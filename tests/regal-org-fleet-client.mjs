import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
const events={},calls=[],noop=()=>{};
const player={dimension:100,position:null,setIntoVehicle:noop},global={lastCheck:0,menuCheck:()=>false,menuClose:noop,menuOpen:noop,cameraManager:{stopCamera:noop},localplayer:player,wait:async()=>{},IsLoadEntity:async()=>{},createCamera:noop};
const vehicle={handle:1,setInvincible:noop,freezePosition:noop,setRotation:noop,setDirtLevel:noop,destroy:noop};
const mp={game:{joaat:x=>x,vehicle:{getVehicleModelMaxSpeed:()=>1,getVehicleModelAcceleration:()=>1,getVehicleModelMaxNumberOfPassengers:()=>1}},vehicles:{new:()=>vehicle},Vector3:class{},gui:{emmit:noop},events:{callRemote:(...x)=>calls.push(x)}};
vm.runInNewContext(fs.readFileSync('src_client/vehicle/autoshop.js','utf8'),{translateText:x=>x,gm:{events:{add:(n,f)=>events[n]=f},discord:noop},mp,global,localplayer:player});
const token='0123456789abcdef0123456789abcdef',other='0123456789abcdef0123456789abcdee';
const open=(route,t,personal)=>events.openAuto('["adder"]','[300]','[250]','[10]',route,route==='AutoroomGosDonateBuy',t,personal);
const buy=id=>{global.lastCheck=0;events.buyAuto(id);};
for(const route of ['carroomBuy','AutoroomGosBuy','AutoroomGosDonateBuy']){
 await open(route,token);buy(2);assert.deepEqual(calls.splice(0),[['server.carroom.organization.buy',token,'adder','Черный']]);
 buy(2);global.lastCheck=0;events.closeAuto();assert.deepEqual(calls.splice(0),[]);
 await open(route,other,token);buy(1);assert.deepEqual(calls.splice(0),[['server.carroom.personal.buy',token,'adder','Черный']]);
 buy(1);global.lastCheck=0;events.closeAuto();assert.deepEqual(calls.splice(0),[]);
 await open(route,token,'bad');buy(1);assert.deepEqual(calls.splice(0),[['carroomCancel']]);
}
await open('carroomBuy','invalid');buy(2);assert.deepEqual(calls.splice(0),[['carroomCancel']]);
await open('carroomBuy',token);await open('AutoroomGosBuy',other);buy(2);assert.deepEqual(calls.splice(0),[['server.carroom.organization.buy',other,'adder','Черный']]);
console.log('Actual three showroom bridges: typed one-use family offer, invalid/replaced token, all personal routes use separate exact one-use token passed.');
