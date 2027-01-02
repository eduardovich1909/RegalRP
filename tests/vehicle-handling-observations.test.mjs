import test from 'node:test';
import assert from 'node:assert/strict';
import {compileHandlingObservations} from '../scripts/compare-vehicle-handling.mjs';
import {joaat} from '../src_client/vehicle/handlingProfiles.ts';

const profiles=[
 {model:'bmwm5',state:'active',fields:{fMass:1865,fInitialDriveMaxFlatVel:250},reference:{trim:'M5',massBasis:'DIN',maxKmh:250,optionalMaxKmh:305,zeroTo100Seconds:3.3}},
 {model:'p1',state:'candidate',fields:{fMass:1490,fInitialDriveMaxFlatVel:350},reference:{trim:'P1',massBasis:'DIN',maxKmh:350,zeroTo100Seconds:2.8,brake100ToZeroMetres:30}},
 {model:'monza',state:'candidate',fields:{fInitialDriveMaxFlatVel:300},reference:{trim:'Monza',massBasis:'not available',maxKmh:300,maxIsMinimum:true}}
];
const base={valid:true,reason:null,zeroTo100Seconds:null,maxObservedKmh:240,observedPlateauKmh:null,brakeToStopSeconds:null,brakeDistanceMetres:null,stopThresholdMps:.5};
const sample=(model,mode,m={})=>({schema:1,modelHash:joaat(model),mode,measurement:{...base,...m}});
const line=(data,prefix='measurement')=>'[Handling '+prefix+'] '+JSON.stringify(data);
test('same hash only: acceleration compares to reference, peak alone never pretends terminal speed',()=>{
 const r=compileHandlingObservations([line(sample('bmwm5','acceleration',{zeroTo100Seconds:4,maxObservedKmh:242})),line(sample('monza','acceleration',{maxObservedKmh:310,observedPlateauKmh:309})),line(sample('mysterycar','acceleration'))].join('\n'),profiles);
 assert.equal(r.records.length,3);assert.equal(r.records[0].model,'bmwm5');assert.equal(r.records[0].performance.acceleration.differenceSeconds,.7);
 assert.equal(r.records[0].performance.speed.referenceKmh,250);assert.equal(r.records[0].performance.speed.plateauDifferenceKmh,null);
 assert.equal(r.records[0].performance.speed.optionalReferenceKmh,305);
 assert.equal(r.records[1].performance.speed.referenceRelation,'minimum');assert.equal(r.records[1].performance.speed.plateauDifferenceKmh,9);
 assert.equal(r.records[2].model,null);assert.equal(r.records[2].performance.speed.referenceKmh,null);
 assert.equal(r.records[0].verification,'requires-controlled-game-review');
});
test('braking near-stop remains distinct from manufacturer full-stop figures',()=>{
 let r=compileHandlingObservations(line(sample('p1','braking',{maxObservedKmh:101,brakeToStopSeconds:2.2,brakeDistanceMetres:29})),profiles);
 assert.equal(r.records[0].performance.braking.observedMetres,29);assert.equal(r.records[0].performance.braking.referenceFullStopMetres,30);
 assert.equal(r.records[0].performance.braking.stopThresholdMps,.5);assert.equal(r.records[0].performance.braking.directlyComparable,false);
});
test('raw baseline compares only profile keys without declaring candidates active',()=>{
 const r=compileHandlingObservations(line({schema:1,modelHash:joaat('p1'),vehicleClass:7,units:'native-raw',fields:{fMass:{current:1500,default:1450},fInitialDriveMaxFlatVel:{current:95,default:null},fBrakeForce:{current:1,default:2}}},'baseline'),profiles);
 const o=r.records[0];assert.equal(o.profileState,'candidate');assert.equal(o.fields.fMass.proposedNative,1490);assert.equal(o.fields.fMass.current,1500);assert.equal(o.fields.fMass.currentDifference,10);
 assert.equal(o.fields.fInitialDriveMaxFlatVel.proposedNative,350/3.6);assert.equal(o.fields.fBrakeForce.proposedNative,null);
});
test('invalid inputs rejected by line number only, no identifiers or unknown fields copied',()=>{
 const r=compileHandlingObservations(['unrelated confidential log',line(sample('bmwm5','acceleration',{zeroTo100Seconds:-2})),line(sample('p1','acceleration',{maxObservedKmh:100,observedPlateauKmh:120})),line({...sample('p1','braking'),modelHash:-1}),line(sample('p1','braking',{brakeToStopSeconds:2,brakeDistanceMetres:null})),line({...sample('p1','acceleration'),measurement:{...base,valid:false,reason:'secret'}}),'[Handling baseline] invalid JSON secret',line({schema:1,modelHash:joaat('p1'),vehicleClass:7,units:'native-raw',fields:{secret:{current:1,default:1}}},'baseline')].join('\n'),profiles);
 assert.equal(r.records.length,0);assert.equal(r.rejected.length,7);assert.equal(r.ignored,1);assert.ok(!JSON.stringify(r).includes('secret'));assert.equal(r.rejected[0].line,2);
});
