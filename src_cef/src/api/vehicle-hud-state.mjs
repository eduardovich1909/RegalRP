// Canonical CEF read-only consumer for the current driver's atomic snapshot.
const number=(value,min=0)=>typeof value==="number"&&Number.isFinite(value)&&value>=min?value:null;
const bool=value=>value===true?true:value===false?false:null;
export const emptyVehicleHud=()=>({
    active:false,epoch:0,speed:null,maxSpeed:null,fuel:{liters:null,capacity:null,percent:null,applicable:null},
    gear:null,engine:null,rpm:null,revLimit:false,locked:null,rightIL:null,leftIL:null,lowBeam:null,highBeam:null,doorState:null,belt:null,beltSupported:null,cruise:null,tripKm:null
});
export function normalizeVehicleHud(raw){
    if(!raw||typeof raw.active!=="boolean"||!Number.isSafeInteger(raw.epoch)||raw.epoch<0)return null;
    const state=emptyVehicleHud();state.epoch=raw.epoch;
    if(!raw.active)return state;
    const applicable=bool(raw.fuel?.applicable);
    const liters=applicable===false?null:number(raw.fuel?.liters);
    const cap=applicable===false?null:number(raw.fuel?.capacity,1);
    const capacity=cap!==null&&cap<=500?cap:null;
    const rpm=raw.engine===true&&typeof raw.rpm==="number"&&Number.isFinite(raw.rpm)&&raw.rpm>=0&&raw.rpm<=1?raw.rpm:null;
    return {
        active:true,epoch:raw.epoch,speed:number(raw.speed),maxSpeed:number(raw.maxSpeed,1),
        fuel:{liters,capacity,percent:liters!==null&&capacity!==null?Math.min(100,liters/capacity*100):null,applicable},
        gear:Number.isInteger(raw.gear)&&raw.gear>=0&&raw.gear<=20?raw.gear:null,
        engine:bool(raw.engine),rpm,revLimit:rpm!==null&&rpm>=.99,locked:bool(raw.locked),rightIL:bool(raw.rightIL),leftIL:bool(raw.leftIL),
        lowBeam:bool(raw.lowBeam),highBeam:bool(raw.highBeam),doorState:["closed","open","broken"].includes(raw.doorState)?raw.doorState:null,
        belt:bool(raw.beltSupported)===false?null:bool(raw.belt),beltSupported:bool(raw.beltSupported),cruise:bool(raw.cruise),
        tripKm:number(raw.tripKm)
    };
}
export const hudBoolState=value=>value===true?"true":value===false?"false":"unknown";
export const fuelLabel=fuel=>fuel.applicable===false?"—":fuel.liters===null?"—":fuel.capacity===null?`${fuel.liters} л`:`${fuel.liters} / ${fuel.capacity} л`;
export const beamLabel=state=>state.highBeam===true?"Дальний":state.lowBeam===true?"Ближний":state.highBeam===false&&state.lowBeam===false?"Выкл.":"—";
