import assert from 'node:assert/strict';
import {dedupeCases,caseLabel,casePriceLabel,validSimInput,validPlateInput} from '../src_cef/src/views/donate/main/assets/store-presentation.mjs';
const rows=[{index:3,price:45},{index:11,price:0},{index:3,price:90},{index:0,price:100},{index:-1,price:3},{index:'2',price:3}];
assert.deepEqual(dedupeCases(rows).map(row=>row.index),[3,11,0]);
assert.equal(caseLabel(rows[1],null),'Бесплатно');assert.equal(caseLabel(rows[0],'cases_3_0'),'Купить за 32 RB');assert.equal(caseLabel({index:9,price:-1},null),'Недоступно');
assert.equal(validSimInput('420'),true);assert.equal(validSimInput('0420'),false);assert.equal(validSimInput('2e3'),false);assert.equal(validSimInput(''),false);
assert.equal(validPlateInput('A123B'),true);assert.equal(validPlateInput('A'),true);assert.equal(validPlateInput('0420'),false);assert.equal(validPlateInput(''),false);assert.equal(validPlateInput('<img>'),false);
console.log('PASS actual case dedup, free price label, exact offer and safe SIM/plate input');

assert.equal(casePriceLabel(rows[1],null),'Бесплатно');assert.equal(casePriceLabel(rows[0],'cases_3_0'),'32 RB');assert.equal(casePriceLabel({index:9,price:-1},null),'Недоступно');
