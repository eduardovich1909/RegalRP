"use strict";

// VehicleManager.VehicleTank and VehicleStreaming's exact fallback. A source
// contract test compares every value to server definitions so they can't drift.
const tanks=Object.freeze({
    "-1":100,0:120,1:150,2:200,3:100,4:130,5:150,6:100,7:150,8:100,9:200,
    10:150,11:150,12:150,13:1,14:300,15:400,16:500,17:130,18:200,19:150,20:150
});
const tankCapacity=cls=>Number.isInteger(cls)?tanks[cls]??110:null;
const read=fn=>{try{return fn();}catch{return undefined;}};
const finite=(value,min=0)=>typeof value==="number"&&Number.isFinite(value)&&value>=min?value:null;
const flag=value=>value===true||value===1?true:value===false||value===0?false:null;
const position=value=>value&&[value.x,value.y,value.z].every(Number.isFinite)?{x:value.x,y:value.y,z:value.z}:null;
const isRoadClass=cls=>Number.isInteger(cls)&&(cls>=0&&cls<=12||cls>=17&&cls<=20);
const beltSupported=cls=>Number.isInteger(cls)?![8,13,14,16,21].includes(cls):null;
function lights(vehicle){
    // https://wiki.rage.mp/wiki/Vehicle::getLightsState
    const observed=read(()=>vehicle.getLightsState(1,1));
    return {lowBeam:flag(observed?.lightsOn),highBeam:flag(observed?.highbeamsOn)};
}
function observedDoors(raw){
    // DoorState.Cs: Closed=0, Open=1, Broken=2. No state before the
    // server sends vDoor is treated as unknown, not as six fictional doors.
    try{
        const states=typeof raw==="string"?JSON.parse(raw):raw;
        if(!Array.isArray(states)||states.length!==6||!states.every(value=>value===0||value===1||value===2))return null;
        return states.includes(2)?"broken":states.includes(1)?"open":"closed";
    }catch{return null;}
}
function indicators(raw){
    if(typeof raw!=="string"||!/^[01]\|[01]$/.test(raw))return {rightIL:null,leftIL:null};
    const [right,left]=raw.split("|");return {rightIL:right==="1",leftIL:left==="1"};
}
class VehicleHudTelemetry {
    constructor(){this.vehicle=null;this.handle=null;this.remoteId=null;this.model=null;this.epoch=0;this.last=null;this.meters=0;}
    matches(vehicle){
        return !!vehicle&&this.vehicle===vehicle&&this.handle===vehicle.handle&&this.remoteId===vehicle.remoteId&&this.model===vehicle.model;
    }
    reset(){
        if(this.vehicle!==null)this.epoch++;
        this.vehicle=null;this.handle=null;this.remoteId=null;this.model=null;this.last=null;this.meters=0;
        return {active:false,epoch:this.epoch,tripKm:0};
    }
    observe(vehicle,now,options={}){
        if(!vehicle||options.driver!==true||!Number.isInteger(vehicle.handle)||vehicle.handle===0)return this.reset();
        if(!this.matches(vehicle)){
            this.reset();this.vehicle=vehicle;this.handle=vehicle.handle;this.remoteId=vehicle.remoteId;this.model=vehicle.model;this.epoch++;
        }
        const metersPerSecond=finite(read(()=>vehicle.getSpeed()));
        const pos=position(read(()=>vehicle.position));
        if(pos&&Number.isFinite(now)&&metersPerSecond!==null){
            const last=this.last;
            if(last&&now>last.time&&now-last.time<=1000){
                const distance=Math.hypot(pos.x-last.pos.x,pos.y-last.pos.y,pos.z-last.pos.z);
                // Entirely display-only: skip teleports, streaming jumps and
                // missed samples instead of reporting imaginary journey length.
                const budget=Math.max(metersPerSecond,last.speed)*((now-last.time)/1000)*1.6+1.5;
                if(distance<=budget)this.meters+=distance;
            }
            this.last={pos,time:now,speed:metersPerSecond};
        }else this.last=null;
        const cls=read(()=>vehicle.getClass());
        const rawFuel=finite(read(()=>vehicle.getVariable("PETROL")));
        const capacity=tankCapacity(cls);
        const applicable=capacity!==null&&cls!==13;
        const percent=applicable&&rawFuel!==null?Math.min(100,Math.max(0,rawFuel/capacity*100)):null;
        const nativeLock=read(()=>vehicle.getDoorLockStatus());
        const sharedLock=flag(read(()=>vehicle.getVariable("vLock")));
        const engine=flag(read(()=>vehicle.getIsEngineRunning()))??flag(read(()=>vehicle.getVariable("vEngine")));
        // RAGE:MP client API: https://wiki.rage.mp/wiki/Vehicle::rpm
        // Accept normalized readings only; unavailable/out-of-range must not flash.
        const rawRpm=read(()=>vehicle.rpm);
        const rpm=isRoadClass(cls)&&engine===true&&typeof rawRpm==="number"&&Number.isFinite(rawRpm)&&rawRpm>=0&&rawRpm<=1?rawRpm:null;
        const rawGear=read(()=>vehicle.gear);
        // Official API exposes a numeric gear, not a PRND transmission selector.
        const gear=isRoadClass(cls)&&Number.isInteger(rawGear)&&rawGear>=0&&rawGear<=20?rawGear:null;
        return {
            active:true,epoch:this.epoch,speed:metersPerSecond===null?null:Math.round(metersPerSecond*3.6),
            maxSpeed:finite(options.maxSpeed,1),fuel:{liters:applicable?rawFuel:null,capacity:applicable?capacity:null,percent,applicable},
            gear,engine,rpm,locked:sharedLock??(nativeLock===2?true:nativeLock===1?false:null),
            ...indicators(read(()=>vehicle.getVariable("vIL"))),...lights(vehicle),doorState:observedDoors(read(()=>vehicle.getVariable("vDoor"))),
            belt:beltSupported(cls)===true?flag(options.belt):null,beltSupported:beltSupported(cls),
            cruise:flag(options.cruise),tripKm:Math.round(this.meters*10)/10000
        };
    }
}
module.exports={VehicleHudTelemetry,tankCapacity};
