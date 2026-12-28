import {test} from 'node:test';
import assert from 'node:assert/strict';
import {experienceThreshold,experiencePercent,experienceRemaining} from '../src_cef/src/api/progression.mjs';
test('HUD threshold and progress match (level+1)*4 without negative or overflow displays',()=>{
  assert.equal(experienceThreshold(0),4);
  assert.equal(experienceThreshold(5),24);
  assert.equal(experienceThreshold(2147483647),8589934592);
  assert.equal(experienceThreshold(-1),4);
  assert.equal(experiencePercent(0,2),50);
  assert.equal(experiencePercent(0,100),100);
  assert.equal(experiencePercent(0,-5),0);
  assert.equal(experienceRemaining(5,10),14);
  assert.equal(experienceRemaining(0,8),0);
});
