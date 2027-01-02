import type { HandlingSample, HandlingMeasurement, MeasurementMode } from './handlingMeasurement';

// A bounded, local capture session. Observations must come from the driver,
// exact vehicle handle and actual controls. It never simulates input or changes
// handling, fuel, speed caps, native mods, economy, or server state.
export type ProbeStatus='waiting'|'running'|'complete'|'invalid'|'cancelled';
export interface ProbeResult {status:ProbeStatus;reason:string|null;measurement:HandlingMeasurement|null}
const K100=100/3.6, STOP=.5, WAIT_MS=10000, RUN_MS=120000, GAP_MS=250;
const result=(status:ProbeStatus,reason:string|null=null,measurement:HandlingMeasurement|null=null):ProbeResult=>({status,reason,measurement});
export function createHandlingProbe(mode:MeasurementMode,vehicle:number,armedAt:number,analyze:(mode:MeasurementMode,samples:readonly HandlingSample[])=>HandlingMeasurement){
    let state:ProbeResult=result('waiting');const samples:HandlingSample[]=[];
    function terminal(){return ['complete','invalid','cancelled'].includes(state.status);}
    function fail(reason:string):ProbeResult{state=result('invalid',reason);samples.length=0;return state;}
    function finish():ProbeResult{
        if(terminal())return state;
        if(samples.length<2)return fail('insufficient-samples');
        const measurement=analyze(mode,samples);
        samples.length=0;
        state=measurement.valid?result('complete',null,measurement):result('invalid',measurement.reason);
        return state;
    }
    function cancel():ProbeResult{if(!terminal()){samples.length=0;state=result('cancelled');}return state;}
    function observe(sample:HandlingSample):ProbeResult{
        if(terminal())return state;
        if(!sample||sample.vehicle!==vehicle||sample.driver!==true||sample.onGround!==true||sample.collision!==false||!Number.isFinite(sample.tMs)||!Number.isFinite(sample.speedMps)||sample.speedMps<0||!Number.isFinite(sample.throttle)||!Number.isFinite(sample.brake)||sample.throttle<0||sample.brake<0||sample.throttle>1||sample.brake>1)return fail('invalid-observation');
        if(sample.tMs<armedAt)return fail('invalid-time');
        const controlled=mode==='acceleration'?sample.throttle>=.95&&sample.brake<=.05:sample.brake>=.95&&sample.throttle<=.05;
        if(state.status==='waiting'){
            if(sample.tMs-armedAt>WAIT_MS)return fail('start-timeout');
            if(mode==='acceleration'&&sample.speedMps>STOP)return fail('rolling-start');
            if(!controlled)return state;
            if(mode==='braking'&&(sample.speedMps<K100||sample.speedMps>102/3.6))return fail('brake-start-speed');
            samples.push({...sample});state=result('running');return state;
        }
        const prev=samples[samples.length-1],dt=sample.tMs-prev.tMs;
        if(dt<=0||dt>GAP_MS)return fail('timing-gap');
        if(!controlled)return finish();
        if(sample.tMs-samples[0].tMs>RUN_MS)return finish();
        if(samples.length>=24000)return fail('sample-cap');
        samples.push({...sample});
        if(mode==='braking'&&sample.speedMps<=STOP)return finish();
        return state;
    }
    if(mode!=='acceleration'&&mode!=='braking'||!Number.isInteger(vehicle)||vehicle<=0||!Number.isFinite(armedAt))fail('invalid-session');
    return {observe,finish,cancel};
}
