import assert from 'node:assert/strict';
import {projectOnlineReward,onlineRewardRows,rewardResetLabel} from '../src_cef/src/api/online-reward.mjs';
const raw={uuid:77,rewardDay:'2027-01-02',activeMilliseconds:7199999,firstClaimed:false,secondClaimed:false,active:true,resetUtc:'2027-01-03T03:00:00Z',enabled:true};
const state=projectOnlineReward(raw,77);
assert.equal(state.activeMilliseconds,7199999);
assert.deepEqual(onlineRewardRows(state).map(r=>[r.goal,r.minutes,r.amount,r.claimed]),[[120,119,150,false],[180,119,250,false]]);
assert.equal(rewardResetLabel(state),'06:00 МСК');
assert.equal(projectOnlineReward(raw,88),null);
assert.equal(projectOnlineReward({...raw,activeMilliseconds:10800001},77),null);
assert.equal(projectOnlineReward({...raw,activeMilliseconds:0.1},77),null);
assert.equal(projectOnlineReward({...raw,rewardDay:'2027-02-31'},77),null);
assert.equal(projectOnlineReward({...raw,resetUtc:'bad'},77),null);
assert.equal(projectOnlineReward({...raw,active:'true'},77),null);
const complete=projectOnlineReward({...raw,activeMilliseconds:10800000,firstClaimed:true,secondClaimed:true,active:false},77);
assert.deepEqual(onlineRewardRows(complete).map(r=>[r.goal,r.minutes,r.amount,r.claimed]),[[120,120,150,true],[180,180,250,true]]);
assert.deepEqual(onlineRewardRows(projectOnlineReward({...raw,enabled:false},77)),[]);
assert.equal(onlineRewardRows(state)[0].minutes,119,'no local ticking');
console.log('PASS daily active RB projection, Moscow reset, exact UUID, confirmed bits, disabled and no local clock');

// Compact HUD card selects the first unawarded stage from server-confirmed bits.
// Its timer is a projection of activeMilliseconds, not local time or wall clock.
const {onlineRewardCard}=await import('../src_cef/src/api/online-reward.mjs');
const snapshot=changes=>projectOnlineReward({...raw,...changes},77);
assert.deepEqual(onlineRewardCard(snapshot({activeMilliseconds:119*60000})),{
    awarded:0,total:2,amount:150,goal:120,remainingSeconds:60,remainingText:'01:00',status:'active'
});
assert.equal(onlineRewardCard(state).remainingText,'00:01','ceil partial second; never claim until server bit');
assert.deepEqual(onlineRewardCard(snapshot({activeMilliseconds:7200000,firstClaimed:false})),{
    awarded:0,total:2,amount:150,goal:120,remainingSeconds:0,remainingText:'00:00',status:'pending'
});
assert.deepEqual(onlineRewardCard(snapshot({activeMilliseconds:7200000,firstClaimed:true,active:false})),{
    awarded:1,total:2,amount:250,goal:180,remainingSeconds:3600,remainingText:'1:00:00',status:'paused'
});
assert.equal(onlineRewardCard(snapshot({activeMilliseconds:7500000,firstClaimed:true,active:true})).remainingText,'55:00');
assert.deepEqual(onlineRewardCard(complete),{awarded:2,total:2,amount:400,goal:null,remainingSeconds:0,remainingText:null,status:'complete'});
assert.equal(onlineRewardCard(snapshot({enabled:false})),null);
assert.equal(onlineRewardCard(null),null);
assert.equal(onlineRewardCard(state).remainingText,'00:01','repeat projection cannot advance active time');
console.log('PASS compact daily card server milliseconds, stage transition, pause, pending and complete');
