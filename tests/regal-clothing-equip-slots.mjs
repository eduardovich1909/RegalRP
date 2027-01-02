import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
// Execute actual CEF mapping and slot selector (no independent fake catalog).
const path='src_cef/src/views/player/menu/elements/inventory/';
const defs=fs.readFileSync(path+'functions.js','utf8');
const i=defs.indexOf('export const clothesId = '),j=defs.indexOf('];',i)+2;
const a=defs.indexOf('export const clothes = '),b=defs.indexOf('\n}\n',a)+2;
const view=fs.readFileSync(path+'inventory.svelte','utf8');
const start=view.indexOf('    const setClothes = '),end=view.indexOf('\n    const isMove = ',start);
const ctx=vm.createContext({});
vm.runInContext(defs.slice(i,j).replace('export ','')+';'+defs.slice(a,b).replace('export ','')+';'+view.slice(start,end)+';globalThis.resolve=(id)=>setClothes(id);globalThis.slots=clothesId.map(key=>clothes[key].itemId);',ctx);
const expected=[-12,-1,-2,-13,-7,-11,-8,-9,-5,-4,-15,-14,-3,-6,-10];
assert.deepEqual(Array.from(ctx.slots),expected,'all 15 accessory slots match authoritative server mapping including decals');
for (const [slot,id] of expected.entries()) assert.equal(ctx.resolve(id).slotId,slot,`clothing ${id} maps to its server slot`);
assert.equal(ctx.resolve(12).slotId,8);
assert.equal(ctx.resolve(15).slotId,8);
assert.equal(ctx.resolve(220),-2);
console.log('PASS actual clothing mapping, 15 server slots and legacy special bags');
