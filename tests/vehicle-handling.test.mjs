import assert from 'node:assert/strict';
import test from 'node:test';
import { createHandlingController, joaat, nativeValue, validateProfile } from '../src_client/vehicle/handlingProfiles.ts';

const sample = {model:'bmwm5',state:'active', fields:{fMass:1865,fInitialDriveForce:.34,fInitialDriveMaxFlatVel:250,fTractionCurveMax:2.45,fTractionCurveMin:2.2}};
function car(model=joaat('bmwm5'), handle=17) {
  const values = {fMass:1855,fInitialDriveForce:.24,fInitialDriveMaxFlatVel:65,fTractionCurveMax:2.95,fTractionCurveMin:2.85};
  const calls = [];
  return {model,handle,remoteId:41,values,calls,getClass:()=>6,
    getHandling(key){return values[key];},
    setHandling(key,value){calls.push([key,value]);values[key]=value;},
    setMaxSpeed(){throw new Error('must not change speed cap');},
    setMod(){throw new Error('must not touch mods');},
    setEnginePowerMultiplier(){throw new Error('must not touch power multiplier');}
  };
}

test('model hash is case insensitive, unsigned and matches a known GTA model',()=>{
  assert.equal(joaat('ADDER'),joaat('adder'));
  assert.equal(joaat('adder'),3078201489);
  const c=createHandlingController([sample]);
  const v=car(joaat('bmwm5')|0);
  assert.equal(c.apply(v).status,'applied');
});
test('native unit conversions follow RAGE documentation',()=>{
  assert.equal(nativeValue('fInitialDriveMaxFlatVel',250),250/3.6);
  assert.equal(nativeValue('fBrakeBiasFront',.6),1.2);
  assert.ok(Math.abs(nativeValue('fSteeringLock',35)-35*Math.PI/180)<1e-8);
  assert.equal(nativeValue('fSuspensionCompDamp',2),.2);
  assert.equal(nativeValue('fMass',1865),1865);
});
test('unknown model, invalid handle, excluded classes and unsupported native getter remain untouched',()=>{
  const c=createHandlingController([sample]);
  const other=car(joaat('camry')), noHandle=car(joaat('bmwm5'),0);
  const excluded=car();excluded.getClass=()=>15;
  const unsupported=car();delete unsupported.getHandling;
  assert.equal(c.apply(other).status,'unknown');
  assert.equal(c.apply(noHandle).status,'not-ready');
  assert.equal(c.apply(excluded).status,'excluded');
  assert.equal(c.apply(unsupported).status,'unsupported');
  for(const v of [other,noHandle,excluded,unsupported])assert.equal(v.calls.length,0);
});
test('invalid fields, duplicate hashes, invalid ranges, or inconsistent traction pair are refused',()=>{
  for (const fields of [{fMass:Infinity},{fMass:-10},{fBrakeForce:10},{fDriveBiasFront:1.5},{fInitialDriveMaxFlatVel:0},{fTractionCurveMin:3,fTractionCurveMax:2},{fTractionCurveMin:2.1},{fMass:1900,notAField:5}]){
    assert.throws(()=>validateProfile({model:'car',fields}));
  }
  assert.throws(()=>createHandlingController([sample,{...sample,model:'BMWM5'}]));
});
test('each exact entity applies once, stream-out or changed native handle invalidates only its state',()=>{
  const c=createHandlingController([sample]), v=car(), other=car();
  assert.equal(c.apply(v).status,'applied');
  assert.equal(v.values.fInitialDriveForce,.34);
  assert.equal(v.values.fMass,1865);
  const n=v.calls.length;
  assert.equal(c.apply(v).status,'unchanged');
  assert.equal(v.calls.length,n);
  assert.equal(c.apply(other).status,'applied');
  c.forget(v);v.values.fMass=1855;
  assert.equal(c.apply(v).status,'applied');
  v.handle=19;v.values.fMass=1855;
  assert.equal(c.apply(v).status,'applied');
  assert.equal(c.apply(other).status,'unchanged');
});
test('native readback mismatch rolls back all previous writes and fails closed for this stream',()=>{
  const c=createHandlingController([sample]), v=car(), before={...v.values};
  const set=v.setHandling;
  v.setHandling=function(key,value){if(key==='fInitialDriveForce'&&value===.34){this.calls.push([key,value]);return;}set.call(this,key,value);};
  assert.equal(c.apply(v).status,'rejected');
  assert.deepEqual(v.values,before);
  const n=v.calls.length;
  assert.equal(c.apply(v).status,'rejected');
  assert.equal(v.calls.length,n);
});
test('unknown readback prevents writes; transient unavailable handle can retry without side effects',()=>{
  const c=createHandlingController([sample]), v=car(joaat('bmwm5'),0);
  assert.equal(c.apply(v).status,'not-ready');
  assert.equal(v.calls.length,0);
  v.handle=20;delete v.values.fInitialDriveForce;
  assert.equal(c.apply(v).status,'unsupported');
  assert.equal(v.calls.length,0);
});
test('when reducing traction, writes preserve a valid min/max pair throughout',()=>{
  const c=createHandlingController([sample]), v=car(), set=v.setHandling;
  v.setHandling=function(key,value){set.call(this,key,value);assert.ok(this.values.fTractionCurveMin<=this.values.fTractionCurveMax);};
  assert.equal(c.apply(v).status,'applied');
});
test('candidate profiles do not activate until explicitly promoted',()=>{
  const c=createHandlingController([{...sample,state:'candidate'}]), v=car();
  assert.equal(c.apply(v).status,'unknown');
  assert.equal(v.calls.length,0);
});

test('profile without explicit activation remains disabled',()=>{
  const {state,...candidate}=sample;
  const c=createHandlingController([candidate]), v=car();
  assert.equal(c.apply(v).status,'unknown');assert.equal(v.calls.length,0);
});

test('stream hooks retry a not-ready entity, cancel old timers on stream-out and ignore passenger entry',async()=>{
  const {createHandlingHooks}=await import('../src_client/vehicle/handlingProfiles.ts');
  const c=createHandlingController([sample]), queued=[], diagnostics=[];
  const hooks=createHandlingHooks(c,{exists:v=>v.present!==false,schedule:f=>queued.push(f),report:r=>diagnostics.push(r)});
  const v=car(joaat('bmwm5'),0);
  hooks.streamIn(v); assert.equal(queued.length,1);
  hooks.streamOut(v);v.handle=15;queued.shift()();assert.equal(v.calls.length,0);
  hooks.enter(v,0);assert.equal(v.calls.length,0);
  hooks.enter(v,-1);assert.equal(v.values.fMass,1865);
  const writes=v.calls.length;hooks.streamIn(v);assert.equal(v.calls.length,writes);
  hooks.streamOut(v);v.handle=0;hooks.streamIn(v);v.present=false;queued.shift()();assert.equal(v.calls.length,writes);
  assert.equal(diagnostics.length,0);
});

test('explicitly approved pilot profiles are traceable and apply only to their exact model',async()=>{
  const { handlingCandidates }=await import('../src_client/vehicle/handlingCandidates.ts');
  const byModel=Object.fromEntries(handlingCandidates.map(p=>[p.model,p]));
  const active=handlingCandidates.filter(p=>p.state==='active');assert.equal(active.length,12);
  for(const p of active){validateProfile(p);assert.equal(p.state,'active');assert.ok(p.reference.trim.length>5);assert.ok(p.reference.sources.every(s=>s.startsWith('https://')));assert.ok(p.reference.sources.length>0);}
  assert.ok(byModel.bmwm5.fields.fInitialDriveForce>byModel.camry.fields.fInitialDriveForce);
  assert.ok(byModel.camry.fields.fInitialDriveForce>byModel.apriora.fields.fInitialDriveForce);
  assert.equal(byModel.ferrari488.fields.fDriveBiasFront,0);
  assert.equal(byModel.camry.fields.fDriveBiasFront,1);
  assert.equal(byModel.apriora.reference.maxKmh,183);
  assert.equal(byModel.bmwm5.reference.maxKmh,250);
  assert.equal(byModel.bmwm5.reference.optionalMaxKmh,305);
  const controller=createHandlingController(handlingCandidates);
  for(const p of active){
    const v=car(joaat(p.model),100);v.values=Object.fromEntries(Object.entries(p.fields).map(([k,value])=>[k,nativeValue(k,value)*1.03+.02]));
    v.getHandling=function(k){return this.values[k];};v.setHandling=function(k,value){this.calls.push([k,value]);this.values[k]=value;};
    assert.equal(controller.apply(v).status,'applied',p.model);
    for(const [key,value] of Object.entries(p.fields))assert.equal(v.values[key],nativeValue(key,value),p.model+' '+key);
  }
  assert.equal(controller.apply(car(joaat('unknown'))).status,'unknown');
});

test('native entry wiring has no side effects for candidate-only fleet; active profile wires lifecycle only',async()=>{
  const {readFileSync}=await import('node:fs');const vm=await import('node:vm');
  const api=await import('../src_client/vehicle/handlingProfiles.ts');
  const code=readFileSync(new URL('../src_client/vehicle/handlingRuntime.js',import.meta.url),'utf8');
  function boot(profiles){
    const events=new Map(),warnings=[];
    vm.runInNewContext(code,{require:p=>p.includes('Candidates')?{handlingCandidates:profiles}:api,
      mp:{vehicles:{exists:v=>v&&v.type==='vehicle'},events:{add:(name,fn)=>events.set(name,fn)},console:{logWarning:s=>warnings.push(s)}},setTimeout:f=>f()});
    return {events,warnings};
  }
  assert.equal(boot([{...sample,state:'candidate'}]).events.size,0);
  const {events,warnings}=boot([sample]);
  assert.deepEqual([...events.keys()],['entityStreamIn','entityStreamOut','playerEnterVehicle']);
  const v=car();v.type='vehicle';events.get('entityStreamIn')({type:'ped'});events.get('playerEnterVehicle')(v,0);assert.equal(v.calls.length,0);
  events.get('entityStreamIn')(v);assert.equal(v.values.fMass,1865);
  events.get('entityStreamOut')(v);v.values.fMass=1855;events.get('playerEnterVehicle')(v,-1);assert.equal(v.values.fMass,1865);
  assert.deepEqual(warnings,[]);
});

test('expanded manufacturer reference candidates do not silently activate or overwrite unavailable curb masses',async()=>{
  const {handlingCandidates}=await import('../src_client/vehicle/handlingCandidates.ts');
  const expected=['mbc63','mbc63s','mbg63','mbamggt','mb63gls','panamera','taycan','porschegt4','urus','lambo580','lambo640','lambo770','lambo770p','sian','gemera'];
  const byModel=Object.fromEntries(handlingCandidates.map(p=>[p.model,p]));
  const controller=createHandlingController(handlingCandidates);
  assert.equal(handlingCandidates.filter(p=>p.state==='active').length,12);
  for(const name of expected){const p=byModel[name];assert.ok(p,'missing '+name);assert.equal(p.state,'candidate');validateProfile(p);assert.ok(p.reference.sources.length);assert.equal(controller.apply(car(joaat(name))).status,'unknown');if(p.reference.massKg===undefined)assert.equal(p.fields.fMass,undefined);else if(p.fields.fMass!==undefined)assert.equal(p.fields.fMass,p.reference.massKg);}
  assert.equal(byModel.mbg63.reference.massKg,2485);
  assert.equal(byModel.urus.reference.brake100ToZeroMetres,33.7);
  assert.equal(byModel.mbc63s.reference.zeroTo100Seconds,4.0);
  assert.equal(byModel.lambo580.fields.fDriveBiasFront,0);
  assert.equal(byModel.lambo770.reference.maxIsMinimum,true);
  assert.equal(byModel.sian.reference.zeroTo100IsMaximum,true);
  assert.equal(byModel.gemera.fields.fInitialDriveMaxFlatVel,undefined);
});

test('third group preserves unverified mass, speed and gear fields and remains disabled',async()=>{
  const {handlingCandidates}=await import('../src_client/vehicle/handlingCandidates.ts');
  const byModel=Object.fromEntries(handlingCandidates.map(p=>[p.model,p]));
  const controller=createHandlingController(handlingCandidates);
  for(const name of ['supra','mazdarx7','206gti','auditt','lexusgsf','lx570','m750li']){
    const p=byModel[name];assert.ok(p,'missing '+name);assert.equal(p.state,'candidate');validateProfile(p);
    assert.ok(p.reference.sources.length);
    assert.equal(controller.apply(car(joaat(name))).status,'unknown');
    if(p.reference.massKg===undefined)assert.equal(p.fields.fMass,undefined);
    if(p.reference.maxKmh===undefined)assert.equal(p.fields.fInitialDriveMaxFlatVel,undefined);
  }
  assert.equal(byModel.supra.reference.massKg,1495);
  assert.equal(byModel.auditt.reference.massKg,1420);
  assert.equal(byModel.lx570.fields.fDriveBiasFront,.4);
  assert.equal(byModel.lx570.fields.nInitialDriveGears,8);
  assert.equal(byModel['206gti'].fields.fDriveBiasFront,1);
  assert.equal(byModel.m750li.reference.massKg,1915);
  assert.equal(handlingCandidates.filter(p=>p.state==='active').length,12);
});

test('fourth group uses distinct road and truck references without activating them',async()=>{
  const {handlingCandidates}=await import('../src_client/vehicle/handlingCandidates.ts');
  const byModel=Object.fromEntries(handlingCandidates.map(p=>[p.model,p]));
  const controller=createHandlingController(handlingCandidates);
  for(const name of ['brz13','subaruwrx','mlevox','volvoxc90','bmwe38','c7','c8','fordraptor','jeepsrt8']){
    const p=byModel[name];assert.ok(p,'missing '+name);assert.equal(p.state,'candidate');validateProfile(p);
    assert.ok(p.reference.sources.every(s=>s.startsWith('https://')));
    assert.equal(controller.apply(car(joaat(name))).status,'unknown');
    if(p.reference.massKg===undefined)assert.equal(p.fields.fMass,undefined);
    if(p.reference.maxKmh===undefined)assert.equal(p.fields.fInitialDriveMaxFlatVel,undefined);
  }
  assert.equal(byModel.brz13.fields.fMass,1255);
  assert.equal(byModel.subaruwrx.reference.zeroTo100Seconds,5.4);
  assert.equal(byModel.mlevox.fields.nInitialDriveGears,5);
  assert.equal(byModel.volvoxc90.fields.fInitialDriveMaxFlatVel,230);
  assert.equal(byModel.c8.reference.maxKmh,296);
  assert.equal(byModel.fordraptor.fields.nInitialDriveGears,10);
  assert.ok(byModel.fordraptor.fields.fSuspensionForce<byModel.c8.fields.fSuspensionForce);
  assert.equal(byModel.jeepsrt8.reference.massKg,2438);
  assert.equal(handlingCandidates.filter(p=>p.state==='active').length,12);
});

test('fifth group keeps muscle cars, luxury cars and compact cars distinct and preserves unknown data',async()=>{
  const {handlingCandidates}=await import('../src_client/vehicle/handlingCandidates.ts');
  const byModel=Object.fromEntries(handlingCandidates.map(p=>[p.model,p]));
  const c=createHandlingController(handlingCandidates);
  for(const name of ['minic','16challenger','dodgecharger','dodgeviper','rrcullinan','w223','bentleyc','db11']){
    const p=byModel[name];assert.ok(p,'missing '+name);assert.equal(p.state,'candidate');validateProfile(p);
    assert.ok(p.reference.sources.length);
    assert.equal(c.apply(car(joaat(name))).status,'unknown');
    if(p.reference.massKg===undefined)assert.equal(p.fields.fMass,undefined);
    if(p.reference.maxKmh===undefined)assert.equal(p.fields.fInitialDriveMaxFlatVel,undefined);
  }
  assert.equal(byModel.minic.fields.fDriveBiasFront,1);
  assert.equal(byModel['16challenger'].reference.maxKmh,320);
  assert.equal(byModel.dodgecharger.reference.maxKmh,328);
  assert.equal(byModel.rrcullinan.reference.massKg,2660);
  assert.equal(byModel.bentleyc.reference.maxKmh,335);
  assert.equal(byModel.db11.reference.zeroTo100Seconds,3.7);
  assert.equal(handlingCandidates.filter(p=>p.state==='active').length,12);
});

test('sixth group uses road homologated speeds, not track records or dry weights',async()=>{
  const {handlingCandidates}=await import('../src_client/vehicle/handlingCandidates.ts');
  const byModel=Object.fromEntries(handlingCandidates.map(p=>[p.model,p]));
  const c=createHandlingController(handlingCandidates);
  for(const name of ['bug300ss','bug300ss2','bugatti','p1','monza','diablosv','lp700r']){
    const p=byModel[name];assert.ok(p,'missing '+name);assert.equal(p.state,'candidate');validateProfile(p);
    assert.ok(p.reference.sources.length);
    assert.equal(c.apply(car(joaat(name))).status,'unknown');
    if(p.reference.massKg===undefined)assert.equal(p.fields.fMass,undefined);
    if(p.reference.maxKmh===undefined)assert.equal(p.fields.fInitialDriveMaxFlatVel,undefined);
  }
  assert.equal(byModel.bug300ss.reference.maxKmh,440);
  assert.equal(byModel.bug300ss2.reference.maxKmh,440);
  assert.deepEqual(byModel.bug300ss.fields,byModel.bug300ss2.fields);
  assert.equal(byModel.bugatti.reference.maxKmh,407);
  assert.equal(byModel.p1.reference.massKg,1490);
  assert.equal(byModel.p1.reference.brake100ToZeroMetres,30);
  assert.equal(byModel.monza.reference.maxIsMinimum,true);
  assert.equal(byModel.diablosv.fields.fDriveBiasFront,0);
  assert.equal(byModel.lp700r.reference.zeroTo100Seconds,3);
  assert.equal(handlingCandidates.filter(p=>p.state==='active').length,12);
});

test('seventh group includes original Japanese and electric specifications without activating them',async()=>{
  const {handlingCandidates}=await import('../src_client/vehicle/handlingCandidates.ts');
  const byModel=Object.fromEntries(handlingCandidates.map(p=>[p.model,p]));
  const c=createHandlingController(handlingCandidates);
  for(const name of ['silvias15','markii','m3gtr','teslas','mbe420','fmustang95','zagatosb']){
    const p=byModel[name];assert.ok(p,'missing '+name);assert.equal(p.state,'candidate');validateProfile(p);
    assert.ok(p.reference.sources.length);
    assert.equal(c.apply(car(joaat(name))).status,'unknown');
    if(p.reference.massKg===undefined)assert.equal(p.fields.fMass,undefined);
    if(p.reference.maxKmh===undefined)assert.equal(p.fields.fInitialDriveMaxFlatVel,undefined);
  }
  assert.equal(byModel.silvias15.fields.fMass,1240);
  assert.equal(byModel.markii.fields.fMass,1470);
  assert.equal(byModel.m3gtr.reference.massKg,1350);
  assert.equal(byModel.teslas.reference.massKg,2251);
  assert.equal(byModel.teslas.reference.maxKmh,249);
  assert.equal(byModel.teslas.fields.nInitialDriveGears,undefined);
  assert.equal(byModel.mbe420.fields.fMass,1700);
  assert.equal(handlingCandidates.filter(p=>p.state==='active').length,12);
});

test('eighth group distinguishes classics and modern luxury without assuming unknown trims',async()=>{
  const {handlingCandidates}=await import('../src_client/vehicle/handlingCandidates.ts');
  const byModel=Object.fromEntries(handlingCandidates.map(p=>[p.model,p]));
  const c=createHandlingController(handlingCandidates);
  for(const name of ['dawn','ftype','rrsvr','escalade900','datsun','eldorado59','impala67','ffastback66']){
    const p=byModel[name];assert.ok(p,'missing '+name);assert.equal(p.state,'candidate');validateProfile(p);
    assert.ok(p.reference.sources.length);
    assert.equal(c.apply(car(joaat(name))).status,'unknown');
    if(p.reference.massKg===undefined)assert.equal(p.fields.fMass,undefined);
    if(p.reference.maxKmh===undefined)assert.equal(p.fields.fInitialDriveMaxFlatVel,undefined);
  }
  assert.equal(byModel.dawn.fields.fMass,2560);
  assert.equal(byModel.dawn.reference.maxKmh,250);
  assert.equal(byModel.ftype.reference.zeroTo100Seconds,4.2);
  assert.equal(byModel.rrsvr.reference.maxKmh,280);
  assert.equal(byModel.escalade900.fields.fDriveBiasFront,undefined);
  assert.equal(byModel.datsun.fields.fMass,undefined);
  assert.equal(byModel.datsun.fields.fInitialDriveMaxFlatVel,undefined);
  assert.equal(byModel.eldorado59.fields.fMass,undefined);
  assert.equal(byModel.impala67.fields.nInitialDriveGears,undefined);
  assert.equal(byModel.g636x6,undefined);
  assert.equal(handlingCandidates.filter(p=>p.state==='active').length,12);
});
