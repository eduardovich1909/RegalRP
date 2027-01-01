import assert from 'node:assert/strict';
import test from 'node:test';
import fs from 'node:fs';
import vm from 'node:vm';
const events=new Map(),remote=[],cef=[];
let open=false;
const context={global:{menuCheck:()=>open,menuOpen:()=>{open=true;},menuClose:()=>{open=false;}},
    gm:{events:{add:(name,fn)=>events.set(name,fn)},discord:()=>{}},
    mp:{events:{callRemote:(...args)=>remote.push(args)},gui:{emmit:s=>cef.push(s)}},
    translateText:x=>x};
vm.runInNewContext(fs.readFileSync(new URL('../src_client/vehicle/petrol.js',import.meta.url),'utf8'),context,{timeout:1000});
const a='a'.repeat(32),b='b'.repeat(32),c='c'.repeat(32);
const payload = (extra={})=>JSON.stringify({bizId:18,x:-70.15,y:-1760.31,z:28.41,address:'Davis Avenue',model:'coquette4',hash:1,fuel:18,maxFuel:60,unitPrice:12,stock:100,cash:1000,governmentLiters:0,...extra});
test('bare or malformed fuel menu cannot create a purchase',()=>{
    events.get('openPetrol')();events.get('petrol')(25);assert.equal(open,false);assert.equal(remote.length,0);
});
test('exact quote carries quantity once, duplicate callback ignored',()=>{
    events.get('openPetrol')(a,payload());assert.equal(open,true);assert.match(cef.at(-1),new RegExp(a));assert.match(cef.at(-1),/stationFuelDisplay/);assert.match(cef.at(-1),/coquette4/);
    events.get('petrol')(a,0);events.get('petrol')(a,1.5);assert.equal(remote.length,0);
    events.get('petrol')(a,25);events.get('petrol')(a,25);assert.deepEqual(remote,[['petrol.buy',a,25]]);assert.equal(open,false);
});
test('stale previous CEF action cannot close or spend a replacement quote',()=>{
    events.get('openPetrol')(b,payload());events.get('petrol')(a,25);events.get('closePetrol')(a);
    assert.equal(open,true);assert.equal(remote.length,1);
    events.get('petrol.full')(b);assert.deepEqual(remote.at(-1),['petrol.buy',b,9999]);assert.equal(open,false);
});
test('government button is not usable from a non-government quote',()=>{
    events.get('openPetrol')(c,payload());const n=remote.length;events.get('petrol.gov')(c);assert.equal(remote.length,n);assert.equal(open,true);events.get('closePetrol')(c);
});
test('government button remains distinguishable from ordinary quote',()=>{
    events.get('openPetrol')(c,payload({governmentLiters:12}));events.get('petrol.gov')(c);assert.deepEqual(remote.at(-1),['petrol.buy',c,99999]);
});
test('explicit cancel revokes only the visible station quote',()=>{
    events.get('openPetrol')(a,payload());events.get('closePetrol')(b);assert.equal(open,true);
    events.get('closePetrol')(a);assert.equal(open,false);assert.deepEqual(remote.at(-1),['petrol.cancel',a]);
    const n=remote.length;events.get('petrol')(a,1);assert.equal(remote.length,n);
});

test('rejects quote without usable snapshot, and quantities beyond stock and cash',()=>{
    events.get('openPetrol')(a);assert.equal(open,false);
    events.get('openPetrol')(a,payload({unitPrice:0}));assert.equal(open,false);
    events.get('openPetrol')(a,payload({stock:7,cash:36}));assert.equal(open,true);
    const n=remote.length;events.get('petrol')(a,4);events.get('petrol.full')(a);
    assert.equal(remote.length,n);assert.equal(open,true);
    events.get('petrol')(a,3);assert.deepEqual(remote.at(-1),['petrol.buy',a,3]);assert.equal(open,false);
});
