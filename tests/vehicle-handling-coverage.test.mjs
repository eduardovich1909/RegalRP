import assert from 'node:assert/strict';
import test from 'node:test';
import {computeHandlingCoverage} from '../scripts/report-vehicle-handling.mjs';
import {joaat} from '../src_client/vehicle/handlingProfiles.ts';

const profiles=[{model:'bmwm5',state:'active'},{model:'mbc63',state:'candidate'},{model:'camry',state:'candidate'},{model:'adder',state:'candidate'}];
const audit={results:[{pack:'bmw',status:'open',models:[{model:'BMWM5'}]},{pack:'dup',status:'open',models:[{model:'bmwm5'},{model:'camry'},{model:'other'}]},{pack:'encrypted',status:'unsupported-encryption'},{pack:'bad',status:'error'}]};
const stock={[joaat('adder')]:{DisplayName:'ADDER',VehicleClass:7},[joaat('frogger')]:{DisplayName:'FROGGER',VehicleClass:15},[joaat('blista')]:{DisplayName:'BLISTA',VehicleClass:0}};
test('coverage separates unique open DLC from duplicates and unreadable archives and stock snapshot',()=>{
  const r=computeHandlingCoverage(audit,stock,profiles);assert.deepEqual(r.dlc.counts,{definitions:4,unique:3,active:1,candidate:1,unprofiled:1,duplicates:1,unreadablePacks:2});
  assert.deepEqual(r.dlc.models.find(x=>x.model==='bmwm5').packs,['bmw','dup']);assert.deepEqual(r.dlc.unreadable,['bad','encrypted']);
  assert.deepEqual(r.stock.counts,{records:3,road:2,active:0,candidate:1,unprofiled:1});
  assert.deepEqual(r.unconfirmedProfiles,['mbc63']);
});
test('incomplete or corrupt audits do not falsely count profiles or stock rows as verified',()=>{
  assert.throws(()=>computeHandlingCoverage({},stock,profiles),/audit/);
  assert.throws(()=>computeHandlingCoverage(audit,[],profiles),/stock/);
  assert.throws(()=>computeHandlingCoverage(audit,stock,[...profiles,{model:'BMWM5',state:'candidate'}]),/duplicate/);
});

test('baseline inventory preserves per-hash identity, separate display labels and native-data gaps',()=>{
  const snapshot={
    [joaat('blista')]:{DisplayName:'DUPLICATE',VehicleClass:0,MaxSpeed:34,MaxAcceleration:.16,MaxBraking:.6,MaxTraction:1.9},
    [joaat('blista2')]:{DisplayName:'DUPLICATE',VehicleClass:0,MaxSpeed:39,MaxAcceleration:.21,MaxBraking:.7,MaxTraction:2.1},
    [joaat('police')]:{DisplayName:'POLICE',VehicleClass:18,MaxSpeed:42,MaxAcceleration:.25,MaxBraking:.9,MaxTraction:2.2},
    [joaat('frogger')]:{DisplayName:'FROGGER',VehicleClass:15,MaxSpeed:47},
    [joaat('adder')]:{DisplayName:'ADDER',VehicleClass:7,MaxSpeed:NaN}
  };
  const next=computeHandlingCoverage({results:[{pack:'pd',status:'open',models:[{model:'polbuffaloc',handlingId:'POLBUFFALO'}]},{pack:'unknown',status:'open',models:[{model:'mysterycar'}]}]},snapshot,[]);
  assert.equal(next.stock.baseline.records.length,4);
  const a=next.stock.baseline.records.find(r=>r.hash===joaat('blista'));
  const b=next.stock.baseline.records.find(r=>r.hash===joaat('blista2'));
  assert.equal(a.displayName,b.displayName);assert.notEqual(a.hash,b.hash);
  assert.notEqual(a.snapshotMetrics.MaxSpeed,b.snapshotMetrics.MaxSpeed);
  assert.equal(a.identity,'hash-only');assert.equal(a.requiresNativeReadback,true);
  assert.equal(next.stock.baseline.records.find(r=>r.displayName==='POLICE').reviewGroup,'service');
  assert.equal(next.stock.baseline.records.find(r=>r.displayName==='ADDER').snapshotMetrics.MaxSpeed,null);
  assert.deepEqual(next.dlc.models.find(r=>r.model==='polbuffaloc').handlingIds,['POLBUFFALO']);
  assert.equal(next.dlc.models.find(r=>r.model==='polbuffaloc').reviewGroup,'service-or-special');
  assert.equal(next.dlc.models.find(r=>r.model==='mysterycar').reviewGroup,'identity-required');
});

test('tracked seed evidence separates exact faction and product records from model-name guesses',async()=>{
  const {collectHandlingRoleEvidence}=await import('../scripts/report-vehicle-handling.mjs');
  const roles=collectHandlingRoleEvidence({
    mainSql:"INSERT INTO `fractionvehicles` (`id`, `fraction`, `number`, `model`, `position`, `rotation`, `rank`, `defaultrank`, `colorprim`, `colorsec`, `components`, `isDimension`) VALUES\n(1, 8, 'private-plate', 'Vapidse', '{private}', '', 0, 0, 0, 0, '', 0),\n(2, 8, 'other', 'vapidse', '', '', 0, 0, 0, 0, '', 0);\nINSERT INTO `other` (`name`) VALUES\n('mysterycar');",
    configSql:"INSERT INTO `bus_products` (`name`, `price`, `otherPrice`, `percent`, `maxCount`, `type`, `itemId`, `toggled`) VALUES\n('FXXKEVO', 100, 0, 0, 1, -3, 0, 1),\n('vapidse', 100, 0, 0, 1, -3, 0, 1);\nINSERT INTO `bpawardspremium` (`id`, `type`, `itemId`, `count`, `data`, `gender`) VALUES\n(131, 0, 220, 1, 'ecto1', 0);",
    rentcarSource:'new RentCarData(106, "vapidse", 10, new List<RentCarId>() { RentCarId.JobPostman }, JobsId.Postman),'
  });
  const a={results:[{pack:'examples',status:'open',models:['vapidse','fxxkevo','ecto1','polnotseeded','mysterycar'].map(model=>({model}))}]};
  const r=computeHandlingCoverage(a,{[joaat('vapidse')]:{DisplayName:'UNKNOWN',VehicleClass:12}},[],roles);
  const by=Object.fromEntries(r.dlc.models.map(x=>[x.model,x]));
  assert.deepEqual(by.vapidse.roleEvidence,['faction-seed','product-name-seed','rental-source']);
  assert.equal(by.vapidse.reviewGroup,'service-or-special');
  assert.equal(by.vapidse.calibrationPriority,'preserve-service-native');
  assert.deepEqual(by.fxxkevo.roleEvidence,['product-name-seed']);
  assert.deepEqual(by.ecto1.roleEvidence,['premium-reward-data-seed']);
  assert.deepEqual(by.polnotseeded.roleEvidence,[]);
  assert.equal(by.polnotseeded.calibrationPriority,'verify-special-native');
  assert.deepEqual(by.mysterycar.roleEvidence,[]);
  assert.equal(by.mysterycar.calibrationPriority,'identify-model');
  assert.deepEqual(r.stock.baseline.records[0].roleEvidence,by.vapidse.roleEvidence);
  assert.equal(r.stock.baseline.records[0].calibrationPriority,'preserve-service-native');
  assert.ok(!JSON.stringify(r).includes('private-plate'));
  assert.ok(!JSON.stringify(r).includes('{private}'));
  assert.ok(!JSON.stringify(r).includes('100, 0, 0'));
});

test('active profiles still require measurements even when their model appears in faction seeds',async()=>{
  const {collectHandlingRoleEvidence}=await import('../scripts/report-vehicle-handling.mjs');
  const evidence=collectHandlingRoleEvidence({rentcarSource:'new RentCarData(1, "bmwm5", 10, anything), new RentCarData(2, "camry", 10, anything)'});
  const result=computeHandlingCoverage({results:[{pack:'bmw',status:'open',models:[{model:'bmwm5'},{model:'camry'}]}]}, {}, profiles,evidence);
  assert.equal(result.dlc.models.find(x=>x.model==='bmwm5').calibrationPriority,'measure-active-profile');
  assert.equal(result.dlc.models.find(x=>x.model==='camry').calibrationPriority,'confirm-trim-and-measure');
  assert.ok(result.dlc.models.every(x=>x.requiresServiceRegression));
});
