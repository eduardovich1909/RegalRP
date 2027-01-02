import assert from 'node:assert/strict';
import test from 'node:test';
import { analyzeHandlingRun } from '../src_client/vehicle/handlingMeasurement.ts';

const K=100/3.6;
function makeRun(seconds,speedAt,mode='acceleration'){
  return Array.from({length:seconds*10+1},(_,i)=>({tMs:i*100,speedMps:speedAt(i/10),vehicle:12,driver:true,onGround:true,throttle:mode==='braking'?0:1,brake:mode==='braking'?1:0,collision:false}));
}

test('measured zero-to-100 uses time interpolation, not a model value',()=>{
  const result=analyzeHandlingRun('acceleration',makeRun(6,t=>t/5.03*K));
  assert.equal(result.valid,true);
  assert.ok(Math.abs(result.zeroTo100Seconds-5.03)<1e-8);
  assert.ok(result.maxObservedKmh>100);
  assert.equal(result.observedPlateauKmh,null);
});
test('stock top-speed plateau is an observation, only after five seconds under steady throttle',()=>{
  const stable=analyzeHandlingRun('acceleration',makeRun(10,t=>Math.min(t/4,1)*200/3.6));
  assert.equal(stable.valid,true);
  assert.equal(stable.observedPlateauKmh,200);
  const rising=analyzeHandlingRun('acceleration',makeRun(10,t=>t*5));
  assert.equal(rising.observedPlateauKmh,null);
});
test('braking measures distance and time from 100 km/h to a near stop, using trapezoidal integration',()=>{
  const result=analyzeHandlingRun('braking',makeRun(4,t=>Math.max(0,K*(1-t/3)),'braking'));
  const stop=3*(1-.5/K);
  assert.equal(result.valid,true);
  assert.ok(Math.abs(result.brakeToStopSeconds-stop)<1e-8);
  assert.ok(Math.abs(result.brakeDistanceMetres-((K+.5)/2*stop))<1e-8);
  assert.equal(result.stopThresholdMps,.5);
  assert.equal(result.zeroTo100Seconds,null);
});
test('short, off-ground, changed-driver, collision, nonmonotone and timing-gap runs cannot produce valid metrics',()=>{
  const samples=makeRun(6,t=>t*K/5);
  const changes=[s=>s.splice(1),s=>s[20].onGround=false,s=>s[20].driver=false,s=>s[20].vehicle=13,s=>s[20].collision=true,s=>s[20].tMs=s[19].tMs,s=>s.splice(20,4),s=>s[20].speedMps=NaN,s=>s[20].throttle=.5,s=>s[20].brake=.5];
  for(const change of changes){const copy=samples.map(v=>({...v}));change(copy);const r=analyzeHandlingRun('acceleration',copy);assert.equal(r.valid,false);assert.equal(r.zeroTo100Seconds,null);assert.equal(r.maxObservedKmh,null);}
});
test('rolling start and incomplete braking cannot masquerade as standard 0–100 or 100–stop',()=>{
  assert.equal(analyzeHandlingRun('acceleration',makeRun(5,t=>t*K/5+5)).valid,false);
  const r=analyzeHandlingRun('braking',makeRun(2,t=>K-t,'braking'));
  assert.equal(r.valid,true);assert.equal(r.brakeToStopSeconds,null);assert.equal(r.brakeDistanceMetres,null);
  assert.equal(analyzeHandlingRun('braking',makeRun(3,t=>20-t,'braking')).valid,false);
});
