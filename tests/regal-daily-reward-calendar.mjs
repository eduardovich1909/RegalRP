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
let handlers={};let emitted=[];
vm.runInNewContext(fs.readFileSync(new URL('../src_client/inventory/rewardslist.js',import.meta.url),'utf8'),{
    gm:{events:{add:(name,fn)=>handlers[name]=fn}},mp:{gui:{emmit:s=>emitted.push(s)}}, global:{}
});
handlers['client.rewardslist.day.init'](JSON.stringify([[0,"Award's",0,250,'0','known.png',1,null,'2026-12-28',360],[1,'secret',3,99,'0','secret.png',0,null,'2026-12-29',360]]));
assert.equal(emitted.length,1);
let result;
vm.runInNewContext(emitted[0],{window:{listernEvent:(name,json)=>{assert.equal(name,'rewardList.day.init');result=JSON.parse(json);}}});
assert.equal(result[0].desc,"Award's");
assert.equal(result[1].itemId,null);assert.equal(result[1].desc,null);assert.equal(result[1].image,null);
console.log('PASS daily reward calendar: valid dates/status, reveal only received, actual weekly time, safe native bridge');
