import assert from 'node:assert/strict';
import {readFileSync,existsSync} from 'node:fs';
import {caseCoverArt} from '../src_cef/src/views/donate/main/elements/roulette/case-cover-art.mjs';
const server=readFileSync('dotnet/resources/NeptuneEvo/Chars/Repository.cs','utf8');
const matches=[...server.matchAll(/new RouletteCaseData\(ItemId\.Case(\d+),\s*"([^"]+)",\s*\d+,\s*new List<RouletteItemData>\(\),\s*"(keys_\d+)"/g)];
assert.equal(matches.length,22);
const identities=new Set();
for(const [,id,name,key] of matches){
 const art=caseCoverArt(key);
 assert.equal(art.caseId,Number(id),name);
 assert.ok(art.theme&&art.layers.length>=2, name);
 assert.ok(!identities.has(art.theme),'each cover has a unique theme identity');
 identities.add(art.theme);
 for(const layer of art.layers){
  assert.match(layer.path,/^(?:inventoryItems\/(items\/-?\d+|vehicle\/[a-z0-9_]+)|store\/(?:big-redbucks|money))\.png$/);
  assert.ok(existsSync(layer.path.startsWith('store/')?'src_cef/src/views/donate/main/assets/images/'+layer.path.slice(6):'client_packages/interface/cloud/'+layer.path),layer.path);
  assert.ok(!/\/items\/(25[0-9]|26[0-2])\.png$/.test(layer.path),'never use generic chest art');
 }
}
const table=readFileSync('database/mainconfig.sql','utf8').split('INSERT INTO `roulette` (')[1].split('/*!40000 ALTER TABLE `roulette` ENABLE KEYS */')[0];
for(const [,id,,key] of matches){
 for(const layer of caseCoverArt(key).layers){
  const model=layer.path.match(/inventoryItems\/vehicle\/([a-z0-9_]+)\.png/);
  if(model){
   const rows=table.split('\n').filter(line=>new RegExp('^\\s*\\(\\d+, '+id+', ').test(line));
   assert.ok(rows.some(line=>line.toLowerCase().includes(`'${model[1]}'`)),`misrepresented vehicle ${model[1]} in case ${id}`);
  }
 }
}
for(const key of ['keys_7','keys_12','keys_14']){
 assert.ok(caseCoverArt(key).layers.some(x=>x.path==='inventoryItems/items/220.png'),'missing exact car photos represented by authentic vehicle voucher');
 assert.ok(caseCoverArt(key).layers.every(x=>!x.path.includes('/vehicle/')),'do not imply substitute model is actual reward');
}
assert.equal(caseCoverArt('https://evil.example/x'),null);
assert.equal(caseCoverArt('keys_999'),null);
console.log('PASS all 22 case identities and genuine validated local asset layers; no generic chest or substitute cars');
