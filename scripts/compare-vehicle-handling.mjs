// Local, read-only report: accepts copied structured client-console records.
// No server trust, no remote access, no silent changes to handling profiles.
import fs from 'node:fs';
import path from 'node:path';
import {pathToFileURL} from 'node:url';
import {joaat,nativeValue} from '../src_client/vehicle/handlingProfiles.ts';
import {handlingCandidates} from '../src_client/vehicle/handlingCandidates.ts';
import {HANDLING_BASELINE_KEYS} from '../src_client/vehicle/handlingBaseline.ts';

const MARKERS=Object.freeze({'[Handling measurement] ':'measurement','[Handling baseline] ':'baseline'});
const fieldNames=new Set(HANDLING_BASELINE_KEYS);
const object=x=>x!==null&&typeof x==='object'&&!Array.isArray(x);
const finite=x=>typeof x==='number'&&Number.isFinite(x);
const nullable=(x,min,max)=>x===null||finite(x)&&x>=min&&x<=max;
const diff=(a,b)=>{if(a===null||b===null)return null;const d=a-b;return finite(d)&&finite(d*1e6)?Math.round(d*1e6)/1e6:null;};
const hashValid=h=>Number.isInteger(h)&&h>=0&&h<=0xffffffff;
const refNumber=(r,key)=>finite(r?.[key])?r[key]:null;
const allowed=(obj,keys)=>object(obj)&&Object.keys(obj).every(k=>keys.includes(k));
const observationKeys=['valid','reason','zeroTo100Seconds','maxObservedKmh','observedPlateauKmh','brakeToStopSeconds','brakeDistanceMetres','stopThresholdMps'];

function validMeasurement(x){
    if(!allowed(x,['schema','modelHash','mode','measurement'])||!['acceleration','braking'].includes(x.mode))return false;
    const m=x.measurement;
    if(!allowed(m,observationKeys)||m.valid!==true||m.reason!==null||m.stopThresholdMps!==.5||
        !nullable(m.zeroTo100Seconds,.001,120)||!nullable(m.maxObservedKmh,0,720)||m.maxObservedKmh===null||
        !nullable(m.observedPlateauKmh,20,720)||!nullable(m.brakeToStopSeconds,.001,120)||!nullable(m.brakeDistanceMetres,0,24000))return false;
    if(m.observedPlateauKmh!==null&&m.observedPlateauKmh>m.maxObservedKmh+.1)return false;
    if(x.mode==='acceleration')return m.brakeToStopSeconds===null&&m.brakeDistanceMetres===null&&(m.zeroTo100Seconds===null||m.maxObservedKmh>=100);
    return m.zeroTo100Seconds===null&&m.observedPlateauKmh===null&&m.maxObservedKmh>=100&&(m.brakeToStopSeconds===null)===(m.brakeDistanceMetres===null);
}
function validBaseline(x){
    if(!allowed(x,['schema','modelHash','vehicleClass','units','fields'])||x.units!=='native-raw'||!Number.isInteger(x.vehicleClass)||x.vehicleClass<0||x.vehicleClass>31||!object(x.fields))return false;
    const entries=Object.entries(x.fields);
    return entries.length>0&&entries.length<=fieldNames.size&&entries.every(([key,pair])=>fieldNames.has(key)&&allowed(pair,['current','default'])&&Object.hasOwn(pair,'current')&&Object.hasOwn(pair,'default')&&(pair.current===null||finite(pair.current))&&(pair.default===null||finite(pair.default)));
}
function summarizeMeasurement(x,profile){
    const m=x.measurement,r=profile?.reference;
    const zero=refNumber(r,'zeroTo100Seconds'),top=refNumber(r,'maxKmh'),fullStop=refNumber(r,'brake100ToZeroMetres');
    return {mode:x.mode,performance:{
        acceleration:{observedSeconds:m.zeroTo100Seconds,referenceSeconds:zero,referenceRelation:r?.zeroTo100IsMaximum?'maximum':zero!==null?'nominal':null,differenceSeconds:diff(m.zeroTo100Seconds,zero)},
        speed:{observedPeakKmh:m.maxObservedKmh,observedFiveSecondPlateauKmh:m.observedPlateauKmh,referenceKmh:top,optionalReferenceKmh:refNumber(r,'optionalMaxKmh'),referenceRelation:r?.maxIsMinimum?'minimum':top!==null?'nominal':null,plateauDifferenceKmh:diff(m.observedPlateauKmh,top),terminalSpeedConfirmed:false},
        braking:{observedSeconds:m.brakeToStopSeconds,observedMetres:m.brakeDistanceMetres,referenceFullStopMetres:fullStop,stopThresholdMps:m.stopThresholdMps,directlyComparable:false}
    }};
}
function summarizeBaseline(x,profile){
    const fields={};
    for(const [name,pair] of Object.entries(x.fields)){
        const proposed=Object.hasOwn(profile?.fields??{},name)?nativeValue(name,profile.fields[name]):null;
        fields[name]={current:pair.current,default:pair.default,proposedNative:proposed,currentDifference:diff(pair.current,proposed)};
    }
    return {vehicleClass:x.vehicleClass,units:'native-raw',fields};
}
export function compileHandlingObservations(text,profiles=handlingCandidates){
    if(typeof text!=='string'||text.length>10*1024*1024)throw new Error('invalid or oversized observation input');
    const registry=new Map();
    for(const p of profiles){const hash=joaat(p.model);if(registry.has(hash))throw new Error('duplicate profile hash');registry.set(hash,p);}
    const records=[],rejected=[];let ignored=0;
    for(const [index,line] of text.split(/\r?\n/).entries()){
        const matches=Object.entries(MARKERS).filter(([marker])=>line.includes(marker));
        if(!matches.length){if(line.trim())ignored++;continue;}
        const fail=reason=>rejected.push({line:index+1,reason});
        if(records.length+rejected.length>=10000)throw new Error('too many observation records');
        if(matches.length!==1||line.length>8192){fail('invalid-marker-or-length');continue;}
        const [marker,kind]=matches[0];let record;
        try{record=JSON.parse(line.slice(line.indexOf(marker)+marker.length));}catch{fail('invalid-json');continue;}
        if(!object(record)||record.schema!==1||!hashValid(record.modelHash)||!(kind==='measurement'?validMeasurement(record):validBaseline(record))){fail('invalid-schema-or-observation');continue;}
        const profile=registry.get(record.modelHash);
        records.push({line:index+1,kind,modelHash:record.modelHash,model:profile?.model??null,profileState:profile?.state??'unprofiled',referenceTrim:profile?.reference?.trim??null,verification:'requires-controlled-game-review',...(kind==='measurement'?summarizeMeasurement(record,profile):summarizeBaseline(record,profile))});
    }
    return {schema:1,scope:'local-copied-console-not-authenticated-telemetry',conditions:'Model mesh, exact build, native modification state, level road and environment require manual verification. No pass/fail calibration claim or automatic write.',records,rejected,ignored};
}
if(process.argv[1]&&pathToFileURL(path.resolve(process.argv[1])).href===import.meta.url){
    try{
        if(process.argv.length!==3)throw new Error('Usage: node scripts/compare-vehicle-handling.mjs <console-records.txt>');
        const file=process.argv[2];if(fs.statSync(file).size>10*1024*1024)throw new Error('input exceeds 10 MiB');
        console.log(JSON.stringify(compileHandlingObservations(fs.readFileSync(file,'utf8')),null,2));
    }catch(error){console.error(error.message);process.exitCode=2;}
}
