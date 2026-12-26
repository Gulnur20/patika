// node --test ile çalışır (npm test).
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { cautiousMinutes, personalMinutes } from './personalTime.ts';

test('katsayı yoksa kişisel süre yok', () => {
  assert.equal(personalMinutes(90, null), null);
  assert.equal(cautiousMinutes(90, null), 90);
});

test('kişisel süre 30 dakikadan sonra 5 dakikaya yuvarlanır', () => {
  assert.equal(personalMinutes(90, 1.2), 110); // 108
  assert.equal(personalMinutes(20, 1.2), 24);
  assert.equal(personalMinutes(1, 0.4), 1);
});

test('gün batımı uyarısı uzun olan süreyi kullanır', () => {
  assert.equal(cautiousMinutes(100, 0.8), 100);
  assert.equal(cautiousMinutes(100, 1.5), 150);
});
