'use strict';
// Read-only inventory of user-supplied, unencrypted RPF7 archives.
// Never copies assets or decrypts protected archives.
const fs = require('node:fs');
const path = require('node:path');
const zlib = require('node:zlib');
const LIMIT = 8 * 1024 * 1024;
const FIELDS = ['fMass','fInitialDragCoeff','fDriveBiasFront','nInitialDriveGears','fInitialDriveForce','fDriveInertia','fInitialDriveMaxFlatVel','fBrakeForce','fTractionCurveMax','fTractionCurveMin','fSuspensionForce','fAntiRollBarForce'];
function readExact(read, offset, length, size) {
  if (!Number.isSafeInteger(offset) || !Number.isSafeInteger(length) || offset < 0 || length < 0 || offset + length > size || length > LIMIT) throw new Error('archive bounds');
  const bytes = read(offset, length);
  if (!Buffer.isBuffer(bytes) || bytes.length !== length) throw new Error('short archive read');
  return bytes;
}
function readMetadata(read, size) {
  const h = readExact(read, 0, 16, size);
  if (h.toString('ascii', 0, 4) !== '7FPR') throw new Error('unsupported archive');
  if (h.toString('ascii', 12, 16) !== 'OPEN') return {status:'unsupported-encryption', metas:{}};
  const count = h.readUInt32LE(4), namesLength = h.readUInt32LE(8);
  const bytes = readExact(read,16,count*16+namesLength,size), names = bytes.subarray(count*16);
  const metas = {};
  for(let i=0;i<count;i++){
    const e=bytes.subarray(i*16,i*16+16);
    const nameOffset=e.readUInt16LE(0), stop=names.indexOf(0,nameOffset);
    if(stop<0 || nameOffset>=names.length) throw new Error('invalid archive name');
    const name=names.toString('utf8',nameOffset,stop).toLowerCase();
    if(name!=='vehicles.meta' && name!=='handling.meta') continue;
    if(Object.hasOwn(metas,name)) throw new Error('duplicate metadata entry: '+name);
    const stored=e.readUIntLE(2,3), sector=e.readUIntLE(5,3), unpacked=e.readUInt32LE(8), encrypted=e.readUInt32LE(12);
    if(encrypted || sector>=0x800000) throw new Error('unsupported embedded metadata: '+name);
    if(unpacked>LIMIT) throw new Error('metadata exceeds size cap');
    const raw=readExact(read,sector*512,stored||unpacked,size);
    const xml=stored?zlib.inflateRawSync(raw,{maxOutputLength:LIMIT}):raw;
    if(xml.length!==unpacked) throw new Error('metadata length mismatch');
    metas[name]=xml.toString('utf8');
  }
  return {status:'open',metas};
}
function tag(xml, name) {
  const match=xml.match(new RegExp('<'+name+'\\s*>\\s*([^<]+?)\\s*</'+name+'>','i'));
  return match?match[1]:null;
}
function modelRows(xml='') {
  return Array.from(xml.matchAll(/<modelName>\s*([^<]+?)\s*<\/modelName>([\s\S]*?)(?=<modelName>|<\/InitDatas>|$)/gi), m=>({model:m[1].toLowerCase(),handlingId:tag(m[2],'handlingId')?.toLowerCase()??null}));
}
function handlingRows(xml='') {
  return Array.from(xml.matchAll(/<handlingName>\s*([^<]+?)\s*<\/handlingName>([\s\S]*?)(?=<handlingName>|<\/HandlingData>|$)/gi), m=>{
    const values={};
    for(const field of FIELDS) {
      const match=m[2].match(new RegExp('<'+field+'\\s+value\\s*=\\s*["\\\']([^"\\\']+)["\\\']','i'));
      if(match && match[1].trim()!=='' && Number.isFinite(Number(match[1]))) values[field]=Number(match[1]);
    }
    const warnings=[];
    if(values.fTractionCurveMin>values.fTractionCurveMax) warnings.push('traction-min-exceeds-max');
    if(values.fBrakeForce>2.5) warnings.push('brake-force-outlier');
    if(values.fMass<=0||values.fInitialDriveForce<=0) warnings.push('nonpositive-physics');
    return {handlingId:m[1].toLowerCase(),values,warnings};
  });
}
function inspect(packs){
  const models=new Map(),handling=new Map(),results=[];
  for(const name of fs.readdirSync(packs,{withFileTypes:true}).filter(x=>x.isDirectory()).map(x=>x.name).sort()){
    const file=path.join(packs,name,'dlc.rpf');
    if(!fs.existsSync(file))continue;
    let fd;
    try{
      fd=fs.openSync(file,'r');
      const read=(offset,length)=>{const b=Buffer.alloc(length);const got=fs.readSync(fd,b,0,length,offset);return b.subarray(0,got);};
      const {status,metas}=readMetadata(read,fs.fstatSync(fd).size);
      if(status!=='open'){results.push({pack:name,status});continue;}
      const rows=modelRows(metas['vehicles.meta']),profiles=handlingRows(metas['handling.meta']);
      if(!rows.length&&!profiles.length)continue;
      results.push({pack:name,status,models:rows,profiles});
      for(const row of rows){const a=models.get(row.model)||[];a.push(name);models.set(row.model,a);}
      for(const row of profiles){const a=handling.get(row.handlingId)||[];a.push(name);handling.set(row.handlingId,a);}
    }catch(error){results.push({pack:name,status:'error',error:error.message});}
    finally{if(fd!==undefined)fs.closeSync(fd);}
  }
  const duplicates=map=>Object.fromEntries([...map].filter(([,names])=>new Set(names).size>1));
  return {results,duplicates:{models:duplicates(models),handlingIds:duplicates(handling)}};
}
module.exports={readMetadata,modelRows,handlingRows,inspect};
if(require.main===module){
  if(process.argv.length!==3){console.error('Usage: node scripts/audit-vehicle-handling.cjs <dlcpacks directory>');process.exitCode=2;}
  else console.log(JSON.stringify(inspect(path.resolve(process.argv[2])),null,2));
}
