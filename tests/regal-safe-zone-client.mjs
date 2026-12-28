import assert from 'node:assert/strict';
import test from 'node:test';
import {createRequire} from 'node:module';
const require=createRequire(import.meta.url);
const {localInvincible}=require('../src_client/player/protection-policy.cjs');
test('unprotected player has no invincibility',()=>assert.equal(localInvincible(),false));
test('server confirmed protection grants native presentation',()=>assert.equal(localInvincible({zone:true}),true));
test('admin exclusion is independent of admin GM',()=>{assert.equal(localInvincible({zone:true,admin:true}),false);assert.equal(localInvincible({zone:true,admin:true,admingm:true}),true);});
test('leaving zone must not cancel death timer',()=>assert.equal(localInvincible({zone:false,deathTimer:true}),true));
test('leaving zone must not cancel dead state or fly',()=>{assert.equal(localInvincible({zone:false,death:true}),true);assert.equal(localInvincible({zone:false,flying:true}),true);});
test('ending admin or death does not cancel active zone',()=>assert.equal(localInvincible({zone:true,admingm:false,death:false,deathTimer:false}),true));
import fs from 'node:fs';
import vm from 'node:vm';
const events=new Map(),calls=[],hud=[];
const globalState={localplayer:{dimension:0},refreshLocalInvincibility:()=>calls.push('native-refresh')};
const mock={global:globalState,gm:{events:{add:(name,fn)=>events.set(name,fn)}},mp:{
    events:{callRemote:(...args)=>calls.push(args)},gui:{emmit:(s)=>hud.push(s)},
    Vector3:class {constructor(x,y,z){Object.assign(this,{x,y,z});}},
    polygons:{pool:[],addGreenZone(id,vertices,height){this.pool.push({id,vertices,height,isGreenZone:true});},
        isPositionWithinPolygon:(pos,poly)=>pos.zone===poly.id}
}};
vm.runInNewContext(fs.readFileSync(new URL('../src_client/polygons/greenZone.js',import.meta.url),'utf8'),mock,{timeout:1000});
test('client presence updates HUD without native timer or remote assertion',()=>{
    events.get('safeZone')(true);assert.equal(globalState.isInSafeZone,true);assert.match(hud.at(-1),/true/);
    assert.deepEqual(calls,[]);
});
test('only server protection event refreshes native decision',()=>{
    events.get('safeZoneProtection')(true);assert.equal(globalState.safeZoneProtection,true);
    events.get('safeZoneProtection')(false);assert.equal(globalState.safeZoneProtection,false);
    assert.deepEqual(calls,['native-refresh','native-refresh']);
});
test('client prediction respects actual dimension and disabled policy',()=>{
    assert.equal(globalState.isGreenZone({zone:5},0),true);
    assert.equal(globalState.isGreenZone({zone:5},1),false);
    events.get('safeZonePolicy')('[5]');
    assert.equal(globalState.isGreenZone({zone:5},0),false);
    assert.equal(globalState.isGreenZone({zone:1},0),true);
    events.get('safeZonePolicy')('[]');assert.equal(globalState.isGreenZone({zone:5},0),true);
});
test('old client polygon callbacks cannot send forged zone identity',()=>{
    assert.equal(events.has('playerEnterPolygon'),false);assert.equal(events.has('playerLeavePolygon'),false);
    assert.equal(calls.some(x=>Array.isArray(x)&&['inGreenZone','outGreenZone','IsSafeZone'].includes(x[0])),false);
});
