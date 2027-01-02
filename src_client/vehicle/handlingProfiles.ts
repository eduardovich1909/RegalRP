// Calibrated values use handling.meta units, not directly the native API.
// Profiles deliberately require explicit activation after in-game validation.
export type HandlingFields = Record<string, number>;
export interface HandlingProfile { model: string; state?: 'candidate'|'active'; fields: HandlingFields }
export interface VehicleLike {
    model: number; handle: number; remoteId?: number;
    getClass(): number;
    getHandling(key: string): number;
    setHandling(key: string, value: number): void;
}
type ResultStatus = 'unknown'|'not-ready'|'excluded'|'unsupported'|'applied'|'unchanged'|'rejected'|'rollback-failed';
interface Result { status: ResultStatus; reason?: string; }
interface Applied { model: number; handle: number; remoteId?: number; result: Result; }

const ranges: Readonly<Record<string, readonly [number,number]>> = Object.freeze({
    fMass:[500,5000], fInitialDragCoeff:[0.5,20],
    fDriveBiasFront:[0,1], nInitialDriveGears:[1,10],
    fInitialDriveForce:[0.05,0.8], fDriveInertia:[0.4,2.2],
    fInitialDriveMaxFlatVel:[70,500], fBrakeForce:[0.1,2.5],
    fBrakeBiasFront:[0.2,0.8], fSteeringLock:[20,55],
    fTractionCurveMax:[0.8,4], fTractionCurveMin:[0.6,4],
    fTractionCurveLateral:[10,35], fTractionBiasFront:[0.25,0.75],
    fSuspensionForce:[0.5,5], fSuspensionCompDamp:[0.5,5],
    fSuspensionReboundDamp:[0.5,5], fSuspensionBiasFront:[0.25,0.75],
    fAntiRollBarForce:[0,2.5], fAntiRollBarBiasFront:[0.2,0.8],
});
const own=(o:object,k:string):boolean=>Object.prototype.hasOwnProperty.call(o,k);
const road=(cls:number)=>Number.isInteger(cls)&&([0,1,2,3,4,5,6,7,9,10,11,12,17,18,20].includes(cls));
const finite=(v:unknown):v is number=>typeof v==='number'&&Number.isFinite(v);
const equal=(a:number,b:number)=>Math.abs(a-b)<=Math.max(0.0001,Math.abs(b)*0.00001);
export function joaat(model:string):number {
    let h=0;
    for(const ch of model.toLowerCase()){
        h=(h+ch.charCodeAt(0))>>>0; h=(h+(h<<10))>>>0; h=(h^(h>>>6))>>>0;
    }
    h=(h+(h<<3))>>>0; h=(h^(h>>>11))>>>0; h=(h+(h<<15))>>>0;
    return h;
}
export function nativeValue(key:string,value:number):number {
    // Official RAGE:MP wiki Vehicle::setHandling documents these conversions.
    if(key==='fInitialDriveMaxFlatVel')return value/3.6;
    if(['fBrakeBiasFront','fTractionBiasFront','fSuspensionBiasFront','fAntiRollBarBiasFront'].includes(key))return value*2;
    if(['fSteeringLock','fTractionCurveLateral'].includes(key))return value*Math.PI/180;
    if(['fSuspensionCompDamp','fSuspensionReboundDamp'].includes(key))return value/10;
    return value;
}
export function validateProfile(profile:HandlingProfile):void {
    if(!profile||typeof profile.model!=='string'||!/^[a-z0-9_]{1,64}$/i.test(profile.model)||!profile.fields||Array.isArray(profile.fields))throw new Error('invalid model profile');
    if(profile.state!==undefined&&profile.state!=='candidate'&&profile.state!=='active')throw new Error('invalid state');
    const entries=Object.entries(profile.fields);
    if(!entries.length)throw new Error('empty profile');
    for(const [key,value] of entries){
        if(!own(ranges,key)||!finite(value))throw new Error('unknown or nonfinite handling field: '+key);
        const [min,max]=ranges[key];
        if(value<min||value>max||key==='nInitialDriveGears'&&!Number.isInteger(value))throw new Error('out of range handling field: '+key);
    }
    const min=own(profile.fields,'fTractionCurveMin'),max=own(profile.fields,'fTractionCurveMax');
    if(min!==max||min&&profile.fields.fTractionCurveMin>profile.fields.fTractionCurveMax)throw new Error('invalid traction pair');
}
function orderedFields(target:HandlingFields,before:HandlingFields):string[]{
    const keys=Object.keys(target);
    if(!own(target,'fTractionCurveMin'))return keys;
    const min='fTractionCurveMin',max='fTractionCurveMax';
    // Avoid temporarily producing min > max even if repairing an invalid original pair.
    const traction=target[max]<before[min]?[min,max]:[max,min];
    return keys.filter(k=>k!==min&&k!==max).concat(traction);
}
export function createHandlingController(profiles:readonly HandlingProfile[]) {
    const registry=new Map<number,HandlingFields>(),seen=new Set<number>();
    for(const profile of profiles){
        validateProfile(profile);
        const hash=joaat(profile.model);
        if(seen.has(hash))throw new Error('duplicate handling model: '+profile.model);
        seen.add(hash);
        if(profile.state==='active')registry.set(hash,Object.freeze({...profile.fields}));
    }
    const applied=new WeakMap<VehicleLike,Applied>();
    function forget(vehicle:VehicleLike):void{applied.delete(vehicle);}
    function apply(vehicle:VehicleLike):Result{
        if(!vehicle||!finite(vehicle.model))return {status:'not-ready'};
        const model=vehicle.model>>>0;
        const profile=registry.get(model);
        if(!profile)return {status:'unknown'};
        if(!finite(vehicle.handle)||vehicle.handle<=0||!Number.isInteger(vehicle.handle))return {status:'not-ready'};
        let cls:number;
        try{cls=vehicle.getClass();}catch{return {status:'not-ready'};}
        if(!road(cls))return {status:'excluded'};
        if(typeof vehicle.getHandling!=='function'||typeof vehicle.setHandling!=='function')return {status:'unsupported'};
        const previous=applied.get(vehicle);
        if(previous&&previous.model===model&&previous.handle===vehicle.handle&&previous.remoteId===vehicle.remoteId)
            return previous.result.status==='applied'?{status:'unchanged'}:previous.result;
        const before:HandlingFields={},target:HandlingFields={};
        for(const [key,value] of Object.entries(profile)){
            let current:number;
            try{current=vehicle.getHandling(key);}catch{return {status:'unsupported',reason:key};}
            if(!finite(current))return {status:'unsupported',reason:key};
            before[key]=current; target[key]=nativeValue(key,value);
        }
        const touched:string[]=[];
        let result:Result;
        // Never set max entity speed, native mods, torque/power multiplier, or other models.
        try{
            for(const key of orderedFields(target,before)){
                if(equal(before[key],target[key]))continue;
                touched.push(key);
                vehicle.setHandling(key,target[key]);
                const actual=vehicle.getHandling(key);
                if(!finite(actual)||!equal(actual,target[key]))throw new Error('native readback mismatch: '+key);
            }
            result={status:'applied'};
        }catch(error){
            let failed=false;
            for(const key of touched.reverse()){
                try{
                    vehicle.setHandling(key,before[key]);
                    const actual=vehicle.getHandling(key);
                    if(!finite(actual)||!equal(actual,before[key]))failed=true;
                }catch{failed=true;}
            }
            result={status:failed?'rollback-failed':'rejected',reason:error instanceof Error?error.message:'native handling failure'};
        }
        applied.set(vehicle,{model,handle:vehicle.handle,remoteId:vehicle.remoteId,result});
        return result;
    }
    return {apply,forget};
}


interface HookAdapter {
    exists(vehicle:VehicleLike):boolean;
    schedule(callback:()=>void):void;
    report(result:Result,vehicle:VehicleLike):void;
}
export function createHandlingHooks(controller:ReturnType<typeof createHandlingController>,adapter:HookAdapter){
    const pending=new WeakMap<VehicleLike,object>();
    function streamIn(vehicle:VehicleLike):void{
        if(!vehicle||!adapter.exists(vehicle))return;
        const ticket={};pending.set(vehicle,ticket);
        const run=(attempt:number):void=>{
            if(pending.get(vehicle)!==ticket||!adapter.exists(vehicle))return;
            const result=controller.apply(vehicle);
            if(result.status==='not-ready'&&attempt<3){adapter.schedule(()=>run(attempt+1));return;}
            pending.delete(vehicle);
            if(result.status==='rejected'||result.status==='rollback-failed'||result.status==='unsupported')adapter.report(result,vehicle);
        };
        run(0);
    }
    function streamOut(vehicle:VehicleLike):void{if(vehicle){pending.delete(vehicle);controller.forget(vehicle);}}
    function enter(vehicle:VehicleLike,seat:number):void{if(seat===-1)streamIn(vehicle);}
    return {streamIn,streamOut,enter};
}
