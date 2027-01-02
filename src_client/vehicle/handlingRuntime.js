'use strict';
const {createHandlingController,createHandlingHooks}=require('./handlingProfiles.ts');
const {handlingCandidates}=require('./handlingCandidates.ts');

// No handlers or native writes are installed before a profile is explicitly
// promoted from candidate. The owner can opt into preliminary profiles;
// the live native readback and rollback still gates each vehicle.
if(handlingCandidates.some(profile=>profile.state==='active')){
    const controller=createHandlingController(handlingCandidates);
    const reported=new WeakMap();
    const isVehicle=entity=>!!entity&&entity.type==='vehicle';
    const hooks=createHandlingHooks(controller,{
        exists:entity=>isVehicle(entity)&&mp.vehicles.exists(entity),
        schedule:callback=>setTimeout(callback,150),
        report:(result,entity)=>{
            if(reported.get(entity)===entity.handle)return;
            reported.set(entity,entity.handle);
            mp.console.logWarning('[REGAL Handling] '+(entity.model>>>0)+' '+result.status+' '+(result.reason||''));
        }
    });
    mp.events.add('entityStreamIn',entity=>{if(isVehicle(entity))hooks.streamIn(entity);});
    mp.events.add('entityStreamOut',entity=>{if(isVehicle(entity)){reported.delete(entity);hooks.streamOut(entity);}});
    mp.events.add('playerEnterVehicle',(entity,seat)=>{if(isVehicle(entity))hooks.enter(entity,seat);});
}
