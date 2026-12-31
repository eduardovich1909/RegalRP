import assert from 'node:assert/strict';
import {combinedBalance, onlineMinutes,financialPeriod,periods} from '../src_cef/src/api/regal-character-statistics.mjs';
assert.equal(combinedBalance(4000,3000),7000);
assert.equal(combinedBalance('4000','3000'),7000);
assert.equal(combinedBalance(0,0),0);
for(const value of [null,undefined,'',true,{},NaN,Infinity,'4.5','1e2']) {
    assert.equal(combinedBalance(value,10),null);
    assert.equal(combinedBalance(10,value),null);
}
assert.equal(combinedBalance(Number.MAX_SAFE_INTEGER,1),null);
assert.equal(combinedBalance(-100,300),200);
const data={TodayTime:125,MonthTime:'720',YearTime:1400,TotalTime:2500,EarnedMoney:9000,SpentMoney:5000,WeekTime:100};
assert.deepEqual(periods.map(([p])=>onlineMinutes(data,p)),[125,100,720,1400,2500]);
assert.equal(onlineMinutes({TodayTime:0},'today'),0);
assert.equal(onlineMinutes({TodayTime:-5},'today'),null);
assert.equal(onlineMinutes({},'today'),null);
assert.equal(onlineMinutes({TodayTime:125},'week'),null);
assert.equal(onlineMinutes({WeekTime:0},'week'),0);
assert.equal(onlineMinutes(data,'constructor'),null);
for(const [period] of periods)for(const d of ['earned','spent']) assert.equal(financialPeriod(data,period,d),null);
console.log('PASS combined balance, 5 independent period labels, actual five online counters, unknown history never zero');
