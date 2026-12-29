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
assert.deepEqual([...rentalArtModelKeys].sort(),configured);
const parsed = {window:{}};
vm.runInNewContext(fs.readFileSync(packRoot+"manifest.js","utf8"),parsed);
const files = new Set(parsed.window.regalCloudFiles);
const assets = {has: x => files.has(x)};
const metro = {
  faggio: ["Faggio Sport","pegassi","Pegassi","4c45bea56ddce61ee4971411836a222747cecef6060ce574d9e90c56483336a2"],
  sanchez:["Sanchez (livery)","maibatsu","Maibatsu","8951c14601d2e2ab71f507e6e47bed411bae43535524b2a397094eed2baa244b"],
  hexer:["Hexer","lcc","LCC","c0cca486c5ea9684dd5a9c1f86acabea902806570d243dc9c6bc5e0d38ccad78"],
  bati2:["Bati 801RR","pegassi","Pegassi","295e386b774180c529d211712c218d13e44948e022f99022210824909b51d7c6"],
  daemon2:["Daemon Custom","western-motorcycle","Western Motorcycle Company","80d92191f6622c8fdd135189605185fba7a3076a96ca531ddab20812b6fc7e60"],
  bagger:["Bagger","western-motorcycle","Western Motorcycle Company","63570da23dabaf08bbc99488368722946b07f6a6414958792c038ab55082b3b0"],
};
for (const [model,[name,brandKey,brandName,sha256]] of Object.entries(metro)){
  const art=getVehicleArt(model.toUpperCase(),assets);
  assert.deepEqual(art,{model,name,brandKey,brandName,photo:`cloud/inventoryItems/vehicle/${model}.png`,logo:`cloud/vehicleBrands/${brandKey}.png`});
  const pic=fs.readFileSync(packRoot+art.photo.slice(6));
  assert.equal(createHash("sha256").update(pic).digest("hex"),sha256);
  assert.equal(pic.readUInt32BE(16),640);
  assert.equal(pic.readUInt32BE(20),360);
  assert.equal(pic[25],6);
  const logo=fs.readFileSync(packRoot+art.logo.slice(6));
  assert.equal(logo.readUInt32BE(16),384);
  assert.equal(logo.readUInt32BE(20),384);
  assert.equal(logo[25],6);
}
assert.equal(getVehicleArt("faggio2",assets).name,"Faggio");
assert.equal(getVehicleArt("faggio2",assets).photo,null);
assert.equal(getVehicleArt("seabreeze",assets).brandKey,"western-company");
assert.equal(getVehicleArt("seabreeze",assets).logo,null);
assert.equal(getVehicleArt(" Asea ",assets).photo,"src/views/player/rentcar/assets/images/asea.png");
assert.ok(fs.existsSync(root+"/client_packages/interface/"+getVehicleArt("asea",assets).photo));
assert.equal(getVehicleArt("komoda",assets).photo,null);
assert.equal(getVehicleArt("custom_example",assets).logo,null);
assert.equal(getVehicleArt("custom_example",assets).photo,null);
assert.equal(getVehicleArt("custom_example",assets).brandName,null);
assert.equal(getVehicleArt("constructor",assets).brandName,null);
for (const bad of ["../faggio","https://example.invalid/file.png","faggio.png","faggio?1","a/b",null]) {
  assert.equal(getVehicleArt(bad,assets).model,null);
  assert.equal(getVehicleArt(bad,assets).photo,null);
}
for (const [model] of Object.entries(metro)){
  const offline=getVehicleArt(model,{has:()=>false});
  assert.equal(offline.logo,null);
  assert.equal(offline.photo,null);
}
console.log(configured.length+" rental model mappings and 6 exact model and manufacturer image pairs, 4 brand assets, exact bytes, case normalization, unknown/invalid/legacy fallback cases passed");
