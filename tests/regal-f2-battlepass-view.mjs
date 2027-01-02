import assert from 'node:assert/strict';
import {existsSync,readFileSync} from 'node:fs';
assert.ok(existsSync('src_cef/src/api/regal-f2-battlepass.mjs'),'F2 reward projection missing');
const {parseSnapshot}=await import('../src_cef/src/api/regal-f2-battlepass.mjs');
const reward=(Id,Type=2,Claimed=false)=>({Id,Type,Count:100,Name:'',ItemId:0,Data:'',Claimed});
const data={Actor:77,Season:4,Level:3,Exp:12,MaxExp:50,MaxLevel:9,Time:60,BonusMinutes:180,BonusExp:2,IsPremium:false,Free:[reward(4),reward(1,2,true)],Premium:[reward(1,3),reward(7,-1)],Day:[],Week:[],Missions:[]};
const view=parseSnapshot({state:'ready',scope:77,data},77);
assert.equal(view.state,'ready');assert.deepEqual(view.columns.map(c=>c.id),[1,4,7]);assert.equal(view.columns[0].free.Claimed,true);assert.equal(view.columns[1].premium,null);assert.equal(view.columns[2].free,null);
assert.equal(parseSnapshot({state:'ready',scope:77,data},88).state,'error');
assert.equal(parseSnapshot({state:'ready',scope:77,data:{...data,Free:[reward(1),reward(1)]}},77).state,'error');
assert.equal(parseSnapshot({state:'closed',scope:77},77).state,'closed');
assert.equal(parseSnapshot({state:'closed',scope:77},88).state,'error');
assert.equal(parseSnapshot({state:'ready',scope:77,data:{...data,Free:[reward(1,10)]}},77).state,'error');
assert.equal(parseSnapshot({state:'ready',scope:77,data:{...data,Exp:'12'}},77).state,'error');
console.log('PASS F2 Battle Pass aligns sparse actual IDs, rejects stale actor, duplicate/malformed data');

// The authoritative SQL catalog contains signed clothing/equipment item IDs in
// both tracks. A single such reward must not make the entire pass unavailable.
const seed=readFileSync('database/mainconfig.sql','utf8');
function actualRows(table,gender){
    const body=seed.split(`INSERT INTO \`${table}\``)[1].split(';',1)[0];
    return [...body.matchAll(/\((\d+),\s*(-?\d+),\s*(-?\d+),\s*(-?\d+),\s*'([^']*)',\s*(\d+)\)/g)]
        .filter(row=>[0,gender].includes(Number(row[6])))
        .map(row=>({Id:Number(row[1]),Type:Number(row[2]),ItemId:Number(row[3]),Count:Number(row[4]),Data:row[5],Name:'',Claimed:false}));
}
for(const gender of [1,2]){
    const Free=actualRows('bpawards',gender),Premium=actualRows('bpawardspremium',gender);
    assert.ok(Free.some(row=>row.Type===0&&row.ItemId===-9));
    assert.ok(Premium.some(row=>row.Type===0&&row.ItemId<0));
    const actual=parseSnapshot({state:'ready',scope:77,data:{...data,Free,Premium}},77);
    assert.equal(actual.state,'ready','real signed reward catalog must load for gender '+gender);
    assert.deepEqual(actual.columns.find(c=>c.id===2).free,Free.find(r=>r.Id===2));
}
for(const ItemId of [-16,-100,-1.5,'-9'])assert.equal(parseSnapshot({state:'ready',scope:77,data:{...data,Free:[{...reward(1,0),ItemId}]}},77).state,'error');
for(const Type of [-1,1,2,3])assert.equal(parseSnapshot({state:'ready',scope:77,data:{...data,Free:[{...reward(1,Type),ItemId:-9}]}},77).state,'error');
console.log('PASS actual signed item rewards in both genders and tracks; malformed/non-item signed IDs rejected');
