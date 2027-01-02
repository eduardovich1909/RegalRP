import assert from "node:assert/strict";
import fs from "node:fs";
import path from "node:path";
import vm from "node:vm";
import {createHash} from "node:crypto";
import {fileURLToPath} from "node:url";
import {getVehicleArt,rentalArtModelKeys} from "../src_cef/src/api/vehicle-art.mjs";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)),"..");
const packRoot = root+"/client_packages/interface/cloud/";
const configured = [...new Set([...fs.readFileSync(root+"/dotnet/resources/NeptuneEvo/Core/Rentcar.cs","utf8").matchAll(/new RentCarData\(\d+, "([^"]+)"/g)].map(x=>x[1].toLowerCase()))].sort();
const audit=JSON.parse(fs.readFileSync(root+"/tests/rental-vehicle-art-manifest.json","utf8"));
assert.deepEqual([...rentalArtModelKeys].sort(),configured);
assert.deepEqual(audit.models.map(x=>x.model).sort(),configured);
assert.equal(audit.models.length,102);
assert.equal(Object.keys(audit.logos).length,32);
const parsed={window:{}};
vm.runInNewContext(fs.readFileSync(packRoot+"manifest.js","utf8"),parsed);
const files=new Set(parsed.window.regalCloudFiles);
const assets={has:x=>files.has(x)};
const photoHashes=new Set(),logoHashes=new Set(),missing=[],knownBrandModels=[];
let photoCount=0;
function png(path,meta) {
  assert(files.has(path),path+" is NOT in package manifest");
  const pic=fs.readFileSync(packRoot+path);
  assert.equal(pic.length,meta.bytes,path+" size");
  const digest=createHash("sha256").update(pic).digest("hex");
  assert.equal(digest,meta.sha256,path+" content changed");
  if(meta.sourceGitSha) {
    assert.equal(createHash("sha1").update(`blob ${pic.length}\0`).update(pic).digest("hex"),meta.sourceGitSha,path+" source Git hash");
  }
  assert.equal(pic.subarray(0,8).toString("hex"),"89504e470d0a1a0a",path+" PNG signature");
  assert.equal(pic.readUInt32BE(16),meta.width,path+" PNG width");
  assert.equal(pic.readUInt32BE(20),meta.height,path+" PNG height");
  assert.equal(pic[25],6,path+" must be RGBA");
  return digest;
}
for(const [key,meta] of Object.entries(audit.logos)){
  const digest=png(`vehicleBrands/${key}.png`,meta);
  assert(!logoHashes.has(digest),"duplicate logo image "+key);logoHashes.add(digest);
}
for(const row of audit.models){
  const art=getVehicleArt(row.model.toUpperCase(),assets);
  const expectedPhoto=row.status==="available"?`cloud/inventoryItems/vehicle/${row.model}.png`:null;
  const expectedLogo=row.brandKey?`cloud/vehicleBrands/${row.brandKey}.png`:null;
  assert.deepEqual(art,{model:row.model,name:row.name,isRL:row.model==="bmwm5",brandKey:row.brandKey,brandName:row.brandName,photo:expectedPhoto,logo:expectedLogo},"model metadata "+row.model);
  if(expectedPhoto){
    const digest=png(expectedPhoto.slice(6),row);
    assert(!photoHashes.has(digest),"duplicate model image "+row.model);photoHashes.add(digest);photoCount++;
  } else {
    missing.push(row.model);
    assert.equal(fs.existsSync(packRoot+"inventoryItems/vehicle/"+row.model+".png"),false,"no imaginary custom photo "+row.model);
  }
  if(row.brandKey){knownBrandModels.push(row.model);assert(audit.logos[row.brandKey],"missing expected brand "+row.brandKey);}
}
assert.equal(photoCount,100);
assert.deepEqual(missing.sort(),["bmwm5","vapidse"]);
assert.equal(knownBrandModels.length,78);
assert.equal(getVehicleArt("bmwm5",assets).name,"BMW M5 F90");
assert.equal(getVehicleArt("bmwm5",assets).brandName,"BMW");
assert.equal(getVehicleArt("bmwm5",assets).logo,null);
assert.equal(getVehicleArt("vapidse",assets).photo,null);
assert.equal(getVehicleArt("faggio2",assets).name,"Faggio");
assert.notEqual(getVehicleArt("faggio2",assets).photo,getVehicleArt("faggio",assets).photo);
assert.equal(getVehicleArt("seabreeze",assets).brandKey,"western-company");
assert.notEqual(getVehicleArt("seabreeze",assets).logo,getVehicleArt("bagger",assets).logo);
assert.equal(getVehicleArt(" Asea ",assets).photo,"cloud/inventoryItems/vehicle/asea.png");
// Auto Plus and older installations use the same exact path resolver.
const offline={has:()=>false};
for (const model of ["asea","primo","retinue","sugoi","surge","washington"]){
  const art=getVehicleArt(model,offline);
  assert.equal(art.photo,`src/views/player/rentcar/assets/images/${model}.png`);
  assert.ok(fs.existsSync(root+"/client_packages/interface/"+art.photo));
}
assert.equal(getVehicleArt("komoda",assets).photo,null); // duplicated legacy Sugoi is not exact
assert.equal(getVehicleArt("custom_example",assets).logo,null);
assert.equal(getVehicleArt("custom_example",assets).photo,null);
assert.equal(getVehicleArt("custom_example",{has:p=>p==="inventoryItems/vehicle/custom_example.png"}).photo,"cloud/inventoryItems/vehicle/custom_example.png");
assert.equal(getVehicleArt("custom_example",assets).brandName,null);
assert.equal(getVehicleArt("constructor",assets).brandName,null);
for (const bad of ["../faggio","https://example.invalid/file.png","faggio.png","faggio?1","a/b",null]) {
  assert.equal(getVehicleArt(bad,assets).model,null);assert.equal(getVehicleArt(bad,assets).photo,null);
}
// Owner vehicle, not part of the 102 configured rental model keys.
const t20=getVehicleArt("T20",assets);
assert.equal(t20.name,"T20");
assert.equal(t20.photo,"cloud/inventoryItems/vehicle/t20.png");
assert.equal(png("inventoryItems/vehicle/t20.png",{sourceGitSha:"492070ebc8da80b288efd728a043ac7e60a4ee3f",sha256:"34288ba0297e52fced92c792a25aa121a02bad8ffdcb910c11f33c33340977aa",bytes:174399,width:640,height:360}),"34288ba0297e52fced92c792a25aa121a02bad8ffdcb910c11f33c33340977aa");
assert.equal(getVehicleArt("T20",offline).photo,null);
assert.equal(getVehicleArt("faggio",offline).photo,null);
assert.equal(getVehicleArt("faggio",offline).logo,null);
console.log("102 exact rental model mappings; 100 transparent PNG bytes and source Git hashes, 32 transparent brand logos, 78 manufacturer assignments, 2 unresolved customs, exact legacy/unknown bounds passed");
