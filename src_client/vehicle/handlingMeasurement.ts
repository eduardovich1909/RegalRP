// Pure, local measurement reduction. It accepts actual native observations;
// it never writes vehicle physics, trusts model catalogue speeds, or sends data.
export type MeasurementMode = 'acceleration'|'braking';
export interface HandlingSample {
    tMs:number; speedMps:number; vehicle:number;
    driver:boolean; onGround:boolean; collision:boolean;
    throttle:number; brake:number;
}
export interface HandlingMeasurement {
    valid:boolean; reason:string|null;
    zeroTo100Seconds:number|null; maxObservedKmh:number|null;
    observedPlateauKmh:number|null; brakeToStopSeconds:number|null;
    brakeDistanceMetres:number|null; stopThresholdMps:number;
}
const K100=100/3.6, STOP=.5, MAX_GAP=250, MAX_RUN=120000;
const empty=(reason:string|null=null):HandlingMeasurement=>({valid:reason===null,reason,zeroTo100Seconds:null,maxObservedKmh:null,observedPlateauKmh:null,brakeToStopSeconds:null,brakeDistanceMetres:null,stopThresholdMps:STOP});
const crossing=(a:HandlingSample,b:HandlingSample,speed:number)=>a.tMs+(b.tMs-a.tMs)*(speed-a.speedMps)/(b.speedMps-a.speedMps);
export function analyzeHandlingRun(mode:MeasurementMode,samples:readonly HandlingSample[]):HandlingMeasurement {
    if(mode!=='acceleration'&&mode!=='braking')return empty('invalid-mode');
    if(!Array.isArray(samples)||samples.length<2||samples.length>24000)return empty('sample-count');
    const first=samples[0];
    let peak=0;
    for(let i=0;i<samples.length;i++){
        const s=samples[i];
        if(!s||!Number.isFinite(s.tMs)||!Number.isFinite(s.speedMps)||s.speedMps<0||s.speedMps>200||!Number.isInteger(s.vehicle)||s.vehicle!==first.vehicle||s.driver!==true||s.onGround!==true||s.collision!==false)return empty('invalid-observation');
        if(!Number.isFinite(s.throttle)||!Number.isFinite(s.brake)||s.throttle<0||s.throttle>1||s.brake<0||s.brake>1)return empty('invalid-input');
        if(mode==='acceleration'&&(s.throttle<.95||s.brake>.05)||mode==='braking'&&(s.brake<.95||s.throttle>.05))return empty('not-controlled');
        if(i>0){const dt=s.tMs-samples[i-1].tMs;if(dt<=0||dt>MAX_GAP)return empty('timing-gap');}
        if(s.tMs-first.tMs>MAX_RUN)return empty('run-too-long');
        peak=Math.max(peak,s.speedMps);
    }
    if(mode==='acceleration'&&first.speedMps>STOP)return empty('rolling-start');
    if(mode==='braking'&&(first.speedMps<K100||first.speedMps>102/3.6))return empty('brake-start-speed');
    const result=empty();
    result.maxObservedKmh=Math.round(peak*36)/10;
    if(mode==='acceleration'){
        for(let i=1;i<samples.length;i++)if(samples[i-1].speedMps<K100&&samples[i].speedMps>=K100){
            result.zeroTo100Seconds=(crossing(samples[i-1],samples[i],K100)-first.tMs)/1000;break;
        }
        const last=samples[samples.length-1], cutoff=last.tMs-5000;
        if(cutoff>=first.tMs){
            let start=0;while(start+1<samples.length&&samples[start+1].tMs<=cutoff)start++;
            const speeds=samples.slice(start).map(s=>s.speedMps*3.6);
            let min=Infinity,max=0,total=0;for(const speed of speeds){min=Math.min(min,speed);max=Math.max(max,speed);total+=speed;}
            // Plateau is only the observed final five-second window, not a
            // claim of terminal speed (slope, environment and native mods matter).
            if(min>=20&&max-min<=2)result.observedPlateauKmh=Math.round(total/speeds.length*10)/10;
        }
        return result;
    }
    let startTime:number|null=first.speedMps===K100?first.tMs:null;
    let distance=0;
    for(let i=1;i<samples.length;i++){
        const a=samples[i-1],b=samples[i];
        let t0=a.tMs,v0=a.speedMps,t1=b.tMs,v1=b.speedMps;
        if(startTime===null){
            if(a.speedMps>=K100&&b.speedMps<=K100){startTime=crossing(a,b,K100);t0=startTime;v0=K100;}
            else continue;
        }
        if(v0<=STOP)break;
        if(v1<=STOP){t1=crossing(a,b,STOP);v1=STOP;}
        distance+=(v0+v1)/2*(t1-t0)/1000;
        if(v1===STOP){result.brakeToStopSeconds=(t1-startTime)/1000;result.brakeDistanceMetres=distance;break;}
    }
    return result;
}
