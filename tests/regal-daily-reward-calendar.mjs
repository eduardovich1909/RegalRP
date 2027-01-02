import { strict as assert } from 'node:assert';
import fs from 'node:fs';
import vm from 'node:vm';
import { normalizeCalendar, formatCalendarRange, formatDay, formatMinutes, weeklyProgress } from '../src_cef/src/views/player/menu/elements/rewardslist/elements/calendar.mjs';
let revealed=normalizeCalendar([
    {day:2,status:4,time:307,date:'2026-12-30',required:360,desc:'secret',type:3,itemId:99,image:'secret.png'},
    {day:7,status:4,time:3500,required:4200,desc:'private',itemId:99,type:3},
    {day:0,status:1,type:0,itemId:250,image:'known.png',desc:"Award's"},
    {day:6,status:0,date:'2027-01-03',desc:'future',itemId:2},
    {day:0,status:0,desc:'duplicate'},{day:100,status:2}
]);
assert.deepEqual(revealed.map(r=>r.day),[0,2,6,7]);
assert.equal(revealed[0].desc,"Award's");
for (const row of revealed.slice(1)) {
    assert.equal('desc' in row,false); assert.equal('itemId' in row,false); assert.equal('image' in row,false);
}
assert.equal(formatDay('2026-02-31'),'—');
assert.equal(formatDay('2026-12-30'),'30');
assert.equal(formatCalendarRange([{day:0,date:'2026-12-28'},{day:6,date:'2027-01-03'}]),'28 декабря — 3 января');
assert.equal(formatMinutes(307),'05:07:00');
assert.equal(formatMinutes(4200),'70:00:00');
assert.deepEqual(weeklyProgress(revealed[3]),{required:4200,done:700,percent:100/6});
assert.equal(weeklyProgress({status:4,required:4200,time:null}),null);
const handlers={},emitted=[],remote=[];
let now=1000;
const global={loggedin:true,regalUiActor:77,binderFunctions:{CharacterMenuActive:()=>true},renderName:{'1s':'tick'},antiFlood:()=>true};
vm.runInNewContext(fs.readFileSync(new URL('../src_client/inventory/rewardslist.js',import.meta.url),'utf8'),{
    gm:{events:{add:(name,fn)=>handlers[name]=fn}},mp:{gui:{emmit:s=>emitted.push(s)},events:{callRemote:(...args)=>remote.push(args)}},global,Date:{now:()=>now}
});
const rows=JSON.stringify([[0,"Award's",0,250,'0','known.png',1,null,'2026-12-28',360],[1,'secret',3,99,'0','secret.png',2,null,'2026-12-29',360]]);
const snapshot=(actor=77,request=remote.at(-1)?.[2],ttl=90000)=>handlers['client.rewardslist.day.init'](rows,actor,request,53,'2026-12-29',ttl);
const emitLast=()=>{let result;vm.runInNewContext(emitted.at(-1),{window:{listernEvent:(name,json)=>{assert.equal(name,'rewardList.day.init');result=JSON.parse(json);}}});return result;};
handlers['client.regal.ui.prewarm']?.(77);
assert.deepEqual(remote,[['server.rl.day.load',77,1]],'authenticated spawn starts prewarm');
snapshot(88,1);assert.equal(emitted.length,0,'wrong actor ignored');snapshot();assert.equal(emitted.length,0,'closed calendar caches without emitting');
handlers['client.rewardslist.day.load']();assert.equal(remote.length,1,'warm calendar opens without network request');
let result=emitLast();assert.equal(result.actor,77);assert.equal(result.rows[0].desc,"Award's");assert.equal(result.rows[1].itemId,null);assert.equal(result.rows[1].desc,null);assert.equal(result.rows[1].image,null);
now+=31000;handlers['tick']();assert.deepEqual(remote.at(-1),['server.rl.day.load',77,2],'refresh a visible calendar without blanking it');
handlers['client.rewardslist.day.take'](1);assert.deepEqual(remote.at(-1),['server.rl.day.take',1,77,53,'2026-12-29',3],'claim does not wait behind a background refresh');
handlers['client.rewardslist.day.take'](1);assert.equal(remote.length,3,'duplicate claim blocked until authoritative reply');
snapshot(77,2);assert.equal(remote.length,3,'stale read cannot release pending claim');snapshot(77,3,1000);
now+=1001;handlers['tick']();assert.equal(emitLast().state,'unavailable','expired day lease cannot render claimable rows');
const beforeClaim=remote.length;handlers['client.rewardslist.day.take'](1);assert.equal(remote.length,beforeClaim,'expired scope cannot claim');
handlers['client.character.selection.accepted'](88);global.regalUiActor=88;const beforeLate=emitted.length;snapshot(77,2);assert.equal(emitted.length,beforeLate,'prior actor response ignored');
handlers['client.regal.ui.prewarm'](88);assert.equal(remote.at(-1)[1],88);assert.notEqual(remote.at(-1)[2],1);
handlers['client.rewardslist.day.load']();assert.equal(emitLast().state,'unavailable');
handlers['client.rewardslist.day.close']();handlers['client.rewardslist.day.take'](1);assert.equal(remote.at(-1)[0],'server.rl.day.load','closed calendar cannot claim');
console.log('PASS daily reward calendar: scoped prewarm, immediate display, concealment, stale actor/day rejection, duplicate claim guard, authoritative refresh');
