import fs from 'node:fs';
import vm from 'node:vm';
import assert from 'node:assert/strict';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const source = fs.readFileSync(path.join(root,'src_client/polygons/index.js'),'utf8');
const zones = fs.readFileSync(path.join(root,'src_client/polygons/greenZone.js'),'utf8');
const zone = zones.split('mp.polygons.addGreenZone(5,')[1].split('], 35);')[0];
const verts = [...zone.matchAll(/new mp.Vector3\(([-.\d]+), ([-.\d]+), ([-.\d]+)\)/g)]
 .map(m => ({x:+m[1],y:+m[2],z:+m[3]-1.12}));
assert.equal(verts.length,19);
const context = {mp:{Vector3:class {constructor(x,y,z){Object.assign(this,{x,y,z});}}}};
vm.createContext(context);
const start = source.indexOf('const isPointInArea2D');
const end = source.indexOf('mp.polygons =');
vm.runInContext(source.slice(start,end)+'; globalThis.reference = (p,verts) => verts.every(v=>(p.z>=v.z && p.z<=v.z+35)||getAngleSumBetweenPositionAndVertices(p,verts)>=5.8)&&isPointInArea2D([p.x,p.y],verts.map(v=>[v.x,v.y]));',context);
const points=[];
for(const [x,y] of [[300,-580],[250,-580],[400,-550],[350,-640],[215,-560],[233,-587],[227,-594],[215,-569],[418,-538],[227,-610],[236,-592],[340,-630],[500,-700],[0,0]]) {
 for(const z of [0,27,42,45,60,78,100]) points.push({x,y,z,dimension:0});
}
for(const v of verts) points.push({...v,dimension:0},{...v,z:v.z+35,dimension:0});
points.push({x:300,y:-580,z:45,dimension:1});
const expected=points.map(p=>({...p,inside:p.dimension===0&&context.reference(p,verts)}));
const target=path.join(root,'tests/Regal.EmsHeal.Database.Tests/ems-heal-zone-fixtures.json');
if(process.argv.includes('--write')) fs.writeFileSync(target,JSON.stringify(expected,null,2)+'\n');
else assert.deepEqual(JSON.parse(fs.readFileSync(target,'utf8')),expected);
console.log(`${expected.length} client polygon reference cases generated/verified`);
