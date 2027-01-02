import assert from 'node:assert/strict';
import fs from 'node:fs';
import {test} from 'node:test';
const source=fs.readFileSync('src_cef/src/views/business/clothes/index.svelte','utf8');
const readCatalog=(sex,kind)=>JSON.parse(fs.readFileSync('src_cef/src/json/clothes/clothes_'+sex+'_'+kind+'.json','utf8').replace(/^\uFEFF/,''));
const begin=source.indexOf('const OnInitConditions = () => {');
const end=source.indexOf('const length =',begin);
assert.ok(begin>=0&&end>begin,'extract real preview composition function');
const body=source.slice(begin,end);
function preview(row,dictionary,torsos={},torsosTexture=6){
 const calls=[];
 new Function('selectDictionary','selectMenu','executeClient','torsos','torsosTexture','clothesEmpty','gender',body+'\nOnInitConditions();')(row,{dictionary},(...args)=>calls.push(args),torsos,torsosTexture,[[0,0,0,15,0,0,0,0,15,0,0,15]],0);
 return calls;
}
const component=(calls,num)=>calls.filter(call=>call[0]==='client.clothes.setComponentVariation'&&call[1]===num);
const prop=(calls,num)=>calls.filter(call=>call[0]==='client.clothes.clearProp'&&call[1]===num);
for(const sex of ['Male','Female']){
 test(sex+' actual hats preserve hair unless catalog explicitly requires clearing it',()=>{
  let falseCount=0,trueCount=0;
  for(const row of Object.values(readCatalog(sex,'Hats'))){
   if(row.IsHair===false)falseCount++;if(row.IsHair===true)trueCount++;
   assert.equal(component(preview(row,'Hat'),2).length,row.IsHair===true?1:0,'hat '+row.Id);
  }
  assert.ok(falseCount>0&&trueCount>0);
 });
 test(sex+' actual masks independently respect true/false accessory visibility flags',()=>{
  const rows=Object.values(readCatalog(sex,'Masks'));
  for(const row of rows){
   const calls=preview(row,'Masks');
   assert.equal(component(calls,2).length,row.IsHair===true?1:0,'hair '+row.Id);
   assert.equal(prop(calls,0).length,row.IsHat===true?1:0,'hat '+row.Id);
   assert.equal(prop(calls,1).length,row.IsGlasses===true?1:0,'glasses '+row.Id);
   assert.equal(prop(calls,2).length,row.IsGlasses===true?1:0,'ear prop '+row.Id);
  }
 });
}
test('real male top without compatible gloves uses base torso texture zero',()=>{
 const row=readCatalog('Male','Tops')['48'];assert.ok(row&&Number.isInteger(row.Torso));
 assert.deepEqual(component(preview(row,'Tops',{},6),3),[['client.clothes.setComponentVariation',3,row.Torso,0,false]]);
});
test('matched glove torso drawable zero is legitimate and retains its texture',()=>{
 const row=readCatalog('Male','Tops')['48'];assert.ok(row);
 assert.deepEqual(component(preview(row,'Tops',{[row.Torso]:0},6),3),[['client.clothes.setComponentVariation',3,0,6,false]]);
});
test('matched nonzero torso preserves selected glove texture',()=>{
 const row=readCatalog('Male','Tops')['48'];
 assert.deepEqual(component(preview(row,'Tops',{[row.Torso]:23},6),3),[['client.clothes.setComponentVariation',3,23,6,false]]);
});
