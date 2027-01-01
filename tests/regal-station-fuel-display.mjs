import assert from 'node:assert/strict';
import test from 'node:test';
import { normalizeFuelQuote, fuelSelection, fuelStationBrand } from '../src_cef/src/api/station-fuel-display.mjs';
const seed={bizId:18,x:-70.15056,y:-1760.3136,z:28.41404,address:'Davis Avenue',model:'coquette4',displayName:'Coquette D10',fuel:18,maxFuel:60,unitPrice:12,stock:100,cash:1000,governmentLiters:0};
test('quote is bounded by tank, stock, cash, and integer price; no invented fields',()=>{
 const q=normalizeFuelQuote(seed);
 assert.ok(q);assert.equal(q.maxBuy,42);assert.equal(q.canFull,true);
 assert.deepEqual(fuelSelection(q,25),{amount:25,total:300,after:43});
 const shortStock=normalizeFuelQuote({...seed,stock:7});assert.equal(shortStock.maxBuy,7);assert.equal(shortStock.canFull,false);
 assert.equal(normalizeFuelQuote({...seed,cash:37}).maxBuy,3);
 assert.equal(normalizeFuelQuote({...seed,cash:0}).maxBuy,0);
 assert.equal(normalizeFuelQuote({...seed,unitPrice:2147483647,cash:10000000000}).maxBuy,1);
 for(const p of [{maxFuel:501},{fuel:60},{fuel:-1},{stock:0},{unitPrice:0},{unitPrice:'12'},{governmentLiters:43},{governmentLiters:1.2},{x:NaN}])assert.equal(normalizeFuelQuote({...seed,...p}),null);
 assert.equal(fuelSelection(q,'25'),null);assert.equal(fuelSelection(q,43),null);
});
test('brand must match verified station coordinates, not only business id',()=>{
 assert.equal(fuelStationBrand(seed).name,'LTD Gasoline');
 assert.equal(fuelStationBrand({...seed,x:3000,y:3000}).name,'АЗС');
 assert.equal(fuelStationBrand({...seed,bizId:9999}).name,'LTD Gasoline');
 assert.equal(fuelStationBrand({x:0,y:0}).key,null);
});
test('government option independent of personal cash; eligibility is actual server quote',()=>{
 const q=normalizeFuelQuote({...seed,cash:0,governmentLiters:12});
 assert.equal(q.governmentLiters,12);assert.equal(q.maxBuy,0);
});
