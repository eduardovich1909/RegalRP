// Bounded observation only. Return raw API readback, not handling.meta units,
// measured speed, or an instruction to apply these values.
export const HANDLING_BASELINE_KEYS=Object.freeze(['fMass','fInitialDragCoeff','fDriveBiasFront','nInitialDriveGears','fInitialDriveForce','fDriveInertia','fInitialDriveMaxFlatVel','fBrakeForce','fBrakeBiasFront','fSteeringLock','fTractionCurveMax','fTractionCurveMin','fTractionCurveLateral','fTractionBiasFront','fSuspensionForce','fSuspensionCompDamp','fSuspensionReboundDamp','fSuspensionBiasFront','fAntiRollBarForce','fAntiRollBarBiasFront']);
interface BaselineVehicle {
    model:number;handle:number;remoteId?:number;
    getClass():number;
    getHandling?(key:string):number;
    getDefaultHandling?(key:string):number;
}
const finite=(v:unknown):v is number=>typeof v==='number'&&Number.isFinite(v);
type FieldPair={current:number|null,default:number|null};
export function captureHandlingBaseline(vehicle:BaselineVehicle){
    if(!vehicle||!Number.isInteger(vehicle.model)||!Number.isInteger(vehicle.handle)||vehicle.handle<=0)return null;
    const {model,handle,remoteId}=vehicle;
    let vehicleClass:number;
    try{vehicleClass=vehicle.getClass();}catch{return null;}
    if(!Number.isInteger(vehicleClass)||vehicleClass<0||vehicleClass>31)return null;
    const fields:Record<string,FieldPair>={};
    const safeRead=(getter:BaselineVehicle['getHandling'],key:string):number|null=>{
        try{const value=getter?.call(vehicle,key);return finite(value)?value:null;}catch{return null;}
    };
    for(const key of HANDLING_BASELINE_KEYS){
        fields[key]={current:safeRead(vehicle.getHandling,key),default:safeRead(vehicle.getDefaultHandling,key)};
        if(vehicle.handle!==handle||vehicle.remoteId!==remoteId||vehicle.model!==model)return null;
    }
    return {schema:1,modelHash:model>>>0,vehicleClass,units:'native-raw',fields};
}
