// node --test ile çalışır (npm test).
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { climbFact, compareYears, distanceFact, roundTimes } from './yearFacts.ts';

test('ondalık: küçük sayılarda bir basamak, büyüklerde tam sayı', () => {
  assert.equal(roundTimes(1.24), 1.2);
  assert.equal(roundTimes(12.6), 13);
});

test('mesafe karşılaştırması en büyük uyan ölçüyü seçer', () => {
  assert.deepEqual(distanceFact(650_000), { kind: 'lycian', times: 1.2 });
  assert.deepEqual(distanceFact(130_000), { kind: 'marathon', times: 3.1 });
  assert.deepEqual(distanceFact(2_100), { kind: 'football', times: 20 });
  assert.equal(distanceFact(0), null);
  assert.equal(distanceFact(30), null);
});

test('tırmanış karşılaştırması', () => {
  assert.deepEqual(climbFact(20_000), { kind: 'everest', times: 2.3 });
  assert.deepEqual(climbFact(6_000), { kind: 'ararat', times: 1.2 });
  assert.deepEqual(climbFact(990), { kind: 'eiffel', times: 3 });
  assert.deepEqual(climbFact(45), { kind: 'floors', times: 15 });
  assert.equal(climbFact(0), null);
});

test('geçen yılla karşılaştırma', () => {
  assert.deepEqual(compareYears(10_000, 0), { kind: 'first' });
  assert.deepEqual(compareYears(10_000, 10_300), { kind: 'same' });
  assert.deepEqual(compareYears(50_000, 30_000), { kind: 'more', meters: 20_000 });
  assert.deepEqual(compareYears(20_000, 30_000), { kind: 'less', meters: 10_000 });
});
