import fs from "node:fs";
import path from "node:path";
import {createHash} from "node:crypto";
import {fileURLToPath} from "node:url";
import vm from "node:vm";
import assert from "node:assert/strict";
const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),"..");
const read=p=>fs.readFileSync(path.join(root,p),"utf8");
const manifest=JSON.parse(read("tests/inventory-icon-catalog.json"));
const dir="client_packages/interface/cloud/";
const packagedFiles=vm.createContext({window:{}});
vm.runInContext(read(dir+"manifest.js"),packagedFiles);
const files=new Set(packagedFiles.window.regalCloudFiles);
const source=read("src_cef/src/json/itemsInfo.js");
const itemIdsText=source.match(/export const ItemId = (\{[\s\S]*?\n\})/)[1];
const ItemId=vm.runInNewContext("("+itemIdsText+")");
const originalSource=read("src_cef/src/views/player/menu/elements/inventory/getPng.js");
const platinumPath="src_cef/src/views/assets/brand/currency/platinum-coin.png";
assert(originalSource.includes("import platinumCoin from '@/views/assets/brand/currency/platinum-coin.png';"));
const platinumBlob=fs.readFileSync(path.join(root,platinumPath));
assert.equal(platinumBlob.subarray(0,8).toString("hex"),"89504e470d0a1a0a");
assert.equal(platinumBlob[25],6,"Platinum art must remain RGBA");
const platinumCoin="bundled-platinum-coin.png";
const resolveSource=originalSource
  .replace("import platinumCoin from '@/views/assets/brand/currency/platinum-coin.png';", "")
  .replace(/import[^\n]*json\/itemsInfo.js[^\n]*/,"")
  .replace(/export const/g,"const")+"\nthis.getPng=getPng; this.getPngToItemId=getPngToItemId;";
const ctx=vm.createContext({platinumCoin,ItemId,ItemType:{Clothes:1},document:{cloud:"cloud/"},window:{regalAssets:{has:p=>files.has(p)}}});
vm.runInContext(resolveSource,ctx);
const premium=ctx.getPngToItemId({Type:3,Name:"RedBucks",Png:"old.png"});
assert.equal(premium.name,"Regal Coins");
assert.equal(premium.png,platinumCoin);
assert.equal(ctx.getPngToItemId({Type:2,Name:"",Png:"old.png"}).name,"Игровая валюта");
const approved=Object.entries(manifest.approved);
const skipped=Object.entries(manifest.skipped);
assert.equal(approved.length,250);
assert.equal(skipped.length,70);
const names=new Set();
let count=0;
for(const [id,entry] of approved){
 const n=Number(id);const p="inventoryItems/items/"+id+".png";
 assert.equal(ItemId[entry.key],n,"approved item key "+entry.key);
 assert(files.has(p),"package manifest missing "+p);
 const blob=fs.readFileSync(path.join(root,dir,p));
 assert.equal(createHash("sha256").update(blob).digest("hex"),entry.sha256,"approved image bytes changed: "+id);
 assert(!names.has(entry.sha256),"duplicate approved hash "+id);names.add(entry.sha256);
 assert.equal(blob.subarray(0,8).toString("hex"),"89504e470d0a1a0a","PNG signature");
 assert.equal(blob.readUInt32BE(16),512,"PNG width");
 assert.equal(blob.readUInt32BE(20),512,"PNG height");
 assert.equal(blob[25],6,"PNG must remain RGBA");
 const item={ItemId:n,Data:n===220?"nonexistentmodel":"1_0_true"};
 assert.equal(ctx.getPng(item,{functionType:n<0?1:0}),"cloud/"+p,"approved fallback not selected for "+id);
 count++;
}
for(const [id,key] of skipped){
 const p="inventoryItems/items/"+id+".png";
 assert.equal(ItemId[key],Number(id));
 assert.equal(files.has(p),false,"skipped ID must not be added");
 assert.equal(fs.existsSync(path.join(root,dir,p)),false,"unexpected skipped icon");
 assert.equal(ctx.getPng({ItemId:Number(id),Data:""},{functionType:2}),"cloud/"+p,"retain previous missing path for neutral fallback");
 count++;
}
assert.equal(ItemId.Debug,manifest.debug);
assert.equal(files.has("inventoryItems/items/0.png"),false);
assert.equal(Object.keys(ItemId).length,321);
assert.equal(ctx.getPng({ItemId:-5,Data:""},{functionType:1}),"cloud/inventoryItems/items/-5.png");
assert.equal(ctx.getPng({ItemId:220,Data:""},{functionType:0}),"cloud/inventoryItems/items/220.png");
const clothingSpecific="inventoryItems/clothes/male/bags/40_0.png";
const carSpecific="inventoryItems/vehicle/sultan.png";
files.add(clothingSpecific);files.add(carSpecific);
assert.equal(ctx.getPng({ItemId:-5,Data:"40_0_true"},{functionType:1}),"cloud/"+clothingSpecific);
assert.equal(ctx.getPng({ItemId:220,Data:"Sultan"},{functionType:0}),"cloud/"+carSpecific);
assert.equal(ctx.getPng({ItemId:999998,Data:""},{functionType:0}),"cloud/inventoryItems/items/999998.png");
console.log(count+" inventory catalog positions verified (250 approved SHA256, 70 unchanged missing); category/model fallback and exact variants passed");
