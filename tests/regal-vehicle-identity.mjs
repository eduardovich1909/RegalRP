import assert from 'node:assert/strict';
import {vehicleIdentity,vehicleDisplayText,vehicleKeyFromHash} from '../src_cef/src/api/vehicle-identity.mjs';
import {getVehicleArt} from '../src_cef/src/api/vehicle-art.mjs';
import {showroomRows} from '../src_cef/src/api/showroom-display.mjs';
import {caseRewardVisual,caseRewardDisplayText} from '../src_cef/src/views/donate/main/elements/roulette/case-reward-art.mjs';
for(const [model,name] of [['Camry','Toyota Camry'],['BmwM5','BMW M5 F90'],['MbmAmggt',null],['AudiR8','Audi R8'],['Bugatti','Bugatti Chiron'],['Fxxkevo','Ferrari FXX K Evo']]){
 const identity=vehicleIdentity(model);
 assert.equal(identity.name,name);
 assert.equal(identity.isRL,Boolean(name));
 assert.equal(getVehicleArt(model).model,model.toLowerCase());
 assert.equal(getVehicleArt(model).isRL,Boolean(name));
}
for(const model of ['corsita','greenwood','quad1','vapidse','polbuffalog','mysterycar','lambo640','lambo770','lambo770p','datsun','porschegt4','bvit','T20','constructor','__proto__','Camry2']){
 assert.equal(vehicleIdentity(model).isRL,false,model);
 assert.equal(getVehicleArt(model).isRL,false,model);
}
assert.equal(vehicleIdentity('corsita').name,'Lampadati Corsita');
assert.equal(vehicleIdentity('greenwood').name,'Bravado Greenwood');
assert.equal(vehicleDisplayText(' cAmRy '),'Toyota Camry · RL');
assert.equal(vehicleDisplayText('camry2'),'camry2');
const raw={index:4,modelName:'CaMRY',price:500000,gosPrice:500000,personalPrice:500000,familyPrice:null};
const [row]=showroomRows([raw]);
assert.equal(row.modelName,'CaMRY');
assert.equal(row.index,4); assert.equal(row.personalPrice,500000); assert.equal(row.familyPrice,null);
assert.equal(row.art.name,'Toyota Camry');assert.equal(row.art.isRL,true);
for(const assets of [new Set(['inventoryItems/items/220.png']),new Set(['inventoryItems/vehicle/camry.png']),new Set()]){
 const reward={title:'Camry | 1 шт.',itemId:220,data:'Camry'};
 const art=caseRewardVisual(reward,assets);
 assert.equal(art.title,'Toyota Camry');assert.equal(art.isRL,true);
 assert.equal(caseRewardDisplayText(reward),'Toyota Camry · RL | 1 шт.');
}
assert.equal(caseRewardVisual({title:'Camry',itemId:1,data:'Camry'}).isRL,false);
assert.equal(caseRewardVisual({title:'Игровая валюта',itemId:220,data:'Camry'}).isRL,false);
assert.equal(caseRewardVisual({title:'Camry',itemId:220,data:'corsita'}).isRL,false);
assert.equal(vehicleKeyFromHash(0),null);
console.log('PASS exact normalized identities, false-positive rejection, hash guard, reward and showroom authority preserved');
