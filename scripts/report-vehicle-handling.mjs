// Read-only coverage report. The live audit JSON stays in the owner's workspace;
// the stock table is only a snapshot, not proof of what is installed or drivable.
import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath,pathToFileURL} from 'node:url';
import {joaat} from '../src_client/vehicle/handlingProfiles.ts';
import {handlingCandidates} from '../src_client/vehicle/handlingCandidates.ts';
const ROAD=new Set([0,1,2,3,4,5,6,7,9,10,11,12,17,18,20]);
const normal=s=>typeof s==='string'&&/^[a-z0-9_]{1,64}$/i.test(s)?s.toLowerCase():null;
const status=p=>!p?'unprofiled':p.state==='active'?'active':'candidate';
const metrics=['MaxSpeed','MaxAcceleration','MaxBraking','MaxTraction'];
const numeric=v=>typeof v==='number'&&Number.isFinite(v)?v:null;
const reviewDlc=model=>/^(pol|sahp|umk|gov|barricade)/.test(model)?'service-or-special':/^(fxxkevo|g636x6|fudocycle|snowbike|ecto1)$/.test(model)?'service-or-special':'identity-required';

// Only inspect the exact tracked seed insert signatures. Never emit plates,
// positions, account records, prices, or arbitrary SQL payloads. Seed evidence
// indicates a source reference, not current assignments on the live server.
const seedDescriptors=[
  {file:'mainSql',header:'INSERT INTO `fractionvehicles` (`id`, `fraction`, `number`, `model`, `position`, `rotation`, `rank`, `defaultrank`, `colorprim`, `colorsec`, `components`, `isDimension`) VALUES',row:/^\(\d+,\s*\d+,\s*'(?:[^'\\]|\\.)*',\s*'([a-z0-9_]{1,64})'\s*,/i,role:'faction-seed'},
  {file:'configSql',header:'INSERT INTO `bus_products` (`name`, `price`, `otherPrice`, `percent`, `maxCount`, `type`, `itemId`, `toggled`) VALUES',row:/^\('([a-z0-9_]{1,64})'\s*,/i,role:'product-name-seed'},
  {file:'configSql',header:'INSERT INTO `bpawardspremium` (`id`, `type`, `itemId`, `count`, `data`, `gender`) VALUES',row:/^\(\d+,\s*\d+,\s*-?\d+,\s*\d+,\s*'([a-z0-9_]{1,64})'\s*,/i,role:'premium-reward-data-seed'}
];

export function collectHandlingRoleEvidence(sources={}){
    const rolesByName=new Map(),inspected=[];
    const add=(name,role)=>{const model=normal(name);if(!model)return;const roles=rolesByName.get(model)||new Set();roles.add(role);rolesByName.set(model,roles);};
    for(const descriptor of seedDescriptors){
        const source=sources[descriptor.file];if(typeof source!=='string')continue;
        let active=false,seen=false;
        for(const raw of source.split(/\r?\n/)){
            const line=raw.trim();
            if(line.startsWith('INSERT INTO ')){active=line===descriptor.header;seen ||= active;continue;}
            if(!active)continue;
            const match=descriptor.row.exec(line);if(match)add(match[1],descriptor.role);
            if(line.endsWith(';')||(!line.startsWith('(')&&line!=='') )active=false;
        }
        if(seen)inspected.push(descriptor.role);
    }
    if(typeof sources.rentcarSource==='string'){
        const pattern=/\bnew RentCarData\(\s*\d+\s*,\s*"([a-z0-9_]{1,64})"\s*,/gi;
        for(const match of sources.rentcarSource.matchAll(pattern))add(match[1],'rental-source');
        inspected.push('rental-source');
    }
    // Hash-only catalogue rows can join only on a unique exact source hash.
    // Generic display labels are never used as identity.
    const rolesByHash=new Map(),hashNames=new Map();
    for(const [model,roles] of rolesByName){
        const hash=joaat(model);
        if(hashNames.has(hash)&&hashNames.get(hash)!==model){rolesByHash.delete(hash);continue;}
        hashNames.set(hash,model);rolesByHash.set(hash,roles);
    }
    return {rolesByName,rolesByHash,inspected:inspected.sort()};
}
const noRoleEvidence=()=>collectHandlingRoleEvidence();
const evidenceRoles=roles=>[...(roles||[])].sort();
const requiresServiceRegression=roles=>roles.includes('faction-seed')||roles.includes('rental-source');
function calibrationPriority(profileState,roles,group){
    if(profileState==='active')return 'measure-active-profile';
    if(profileState==='candidate')return 'confirm-trim-and-measure';
    if(requiresServiceRegression(roles))return 'preserve-service-native';
    if(group==='service-or-special'||group==='service')return 'verify-special-native';
    if(group==='identity-required')return 'identify-model';
    return 'capture-native-baseline';
}
export function computeHandlingCoverage(audit,stock,profiles=handlingCandidates,evidence=noRoleEvidence()){
    if(!audit||!Array.isArray(audit.results))throw new Error('invalid audit results');
    if(!stock||typeof stock!=='object'||Array.isArray(stock))throw new Error('invalid stock snapshot');
    const byName=new Map(),byHash=new Map();
    for(const p of profiles){const name=normal(p.model);if(!name)throw new Error('invalid profile model');const hash=joaat(name);if(byName.has(name)||byHash.has(hash))throw new Error('duplicate profile model/hash');byName.set(name,p);byHash.set(hash,p);}
    const unique=new Map(),unreadable=[],covered=new Set();let definitions=0;
    for(const pack of audit.results){
        if(!pack||typeof pack.pack!=='string')throw new Error('invalid audit pack');
        if(pack.status!=='open'){unreadable.push(pack.pack);continue;}
        if(!Array.isArray(pack.models))continue;
        for(const row of pack.models){const model=normal(row.model);if(!model)throw new Error('invalid audit model');definitions++;const item=unique.get(model)||{model,hash:joaat(model),state:status(byName.get(model)),packs:[],handlingIds:[],reviewGroup:reviewDlc(model),definitions:0};item.definitions++;const handlingId=typeof row.handlingId==='string'&&/^[a-z0-9_]{1,64}$/i.test(row.handlingId)?row.handlingId.toUpperCase():null;if(handlingId&&!item.handlingIds.includes(handlingId))item.handlingIds.push(handlingId);if(!item.packs.includes(pack.pack))item.packs.push(pack.pack);unique.set(model,item);if(byName.has(model))covered.add(model);}
    }
    const models=[...unique.values()].sort((a,b)=>a.model.localeCompare(b.model));for(const row of models){
        row.packs.sort();row.handlingIds.sort();
        row.roleEvidence=evidenceRoles(evidence.rolesByName.get(row.model));
        row.requiresServiceRegression=requiresServiceRegression(row.roleEvidence);
        if(row.state==='unprofiled'&&row.requiresServiceRegression)row.reviewGroup='service-or-special';
        row.calibrationPriority=calibrationPriority(row.state,row.roleEvidence,row.reviewGroup);
    }
    const dlcCounts={definitions,unique:models.length,active:0,candidate:0,unprofiled:0,duplicates:0,unreadablePacks:unreadable.length};
    for(const row of models){dlcCounts[row.state]++;if(row.definitions>1)dlcCounts.duplicates++;}
    const stockCounts={records:0,road:0,active:0,candidate:0,unprofiled:0};const records=[];const classCounts={};
    for(const [id,row] of Object.entries(stock)){
        const hash=Number(id);if(!Number.isInteger(hash)||hash<0||hash>0xffffffff||!row||!Number.isInteger(row.VehicleClass))throw new Error('invalid stock row');stockCounts.records++;
        if(!ROAD.has(row.VehicleClass))continue;stockCounts.road++;
        const p=byHash.get(hash);stockCounts[status(p)]++;if(p)covered.add(normal(p.model));
        const displayName=typeof row.DisplayName==='string'?row.DisplayName:null;
        const reviewGroup=[18,17].includes(row.VehicleClass)?'service':[10,11,20].includes(row.VehicleClass)?'commercial':'civilian';
        const roleEvidence=evidenceRoles(evidence.rolesByHash.get(hash));
        records.push({hash,displayName,vehicleClass:row.VehicleClass,state:status(p),identity:'hash-only',reviewGroup,roleEvidence,requiresServiceRegression:requiresServiceRegression(roleEvidence),calibrationPriority:calibrationPriority(status(p),roleEvidence,reviewGroup),requiresNativeReadback:true,snapshotMetrics:Object.fromEntries(metrics.map(k=>[k,numeric(row[k])]))});
        classCounts[row.VehicleClass]=(classCounts[row.VehicleClass]||0)+1;
    }
    const unconfirmedProfiles=[...byName.keys()].filter(name=>!covered.has(name)).sort();
    return {roleEvidenceSource:{inspected:evidence.inspected,scope:'tracked-seed-and-source-not-current-live-assignment'},dlc:{counts:dlcCounts,models,unreadable:unreadable.sort()},stock:{counts:stockCounts,baseline:{source:'tracked-vehicleData-snapshot-not-handling-or-installed-inventory',records:records.sort((a,b)=>a.hash-b.hash),classCounts}},unconfirmedProfiles};
}
if(process.argv[1]&&pathToFileURL(path.resolve(process.argv[1])).href===import.meta.url){
    if(process.argv.length<3||process.argv.length>4){console.error('Usage: node scripts/report-vehicle-handling.mjs <local audit.json> [stock.json]');process.exitCode=2;}
    else{
        const audit=JSON.parse(fs.readFileSync(process.argv[2],'utf8'));
        const stock=JSON.parse(fs.readFileSync(process.argv[3]||fileURLToPath(new URL('../dotnet/vehicleData.json',import.meta.url)),'utf8'));
        const readSource=relative=>{try{return fs.readFileSync(new URL(relative,import.meta.url),'utf8');}catch(error){if(error.code==='ENOENT')return undefined;throw error;}};
        const evidence=collectHandlingRoleEvidence({mainSql:readSource('../database/main.sql'),configSql:readSource('../database/mainconfig.sql'),rentcarSource:readSource('../dotnet/resources/NeptuneEvo/Core/Rentcar.cs')});
        console.log(JSON.stringify(computeHandlingCoverage(audit,stock,handlingCandidates,evidence),null,2));
    }
}
