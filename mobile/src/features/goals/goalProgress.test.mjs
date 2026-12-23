// node --test ile çalışır (npm test).
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { goalProgress, parseGoalKm } from './goalProgress.ts';

// Haziran 30 gün: 10 Haziran'da 50 km hedefin üçte biri beklenir.
const june10 = new Date(2026, 5, 10, 12);

test('yolunda: beklenene yakın', () => {
  const p = goalProgress(50_000, 17_000, june10);
  assert.equal(p.pace, 'onTrack');
  assert.equal(p.percent, 34);
  assert.equal(p.daysLeft, 21);
  assert.equal(p.reached, false);
  assert.ok(Math.abs(p.perDayMeters - 33_000 / 21) < 1e-9);
});

test('önde ve geride', () => {
  assert.equal(goalProgress(50_000, 30_000, june10).pace, 'ahead');
  assert.equal(goalProgress(50_000, 5_000, june10).pace, 'behind');
});

test('hedef aşılınca çubuk dolu, yüzde 100ü geçer, kalan 0', () => {
  const p = goalProgress(10_000, 12_500, june10);
  assert.equal(p.reached, true);
  assert.equal(p.ratio, 1);
  assert.equal(p.percent, 125);
  assert.equal(p.remainingMeters, 0);
  assert.equal(p.perDayMeters, 0);
});

test('ayın son günü: kalan gün 1', () => {
  assert.equal(goalProgress(50_000, 0, new Date(2026, 1, 28)).daysLeft, 1); // Şubat 2026: 28 gün
});

test('hedef yazısı: virgül de nokta da olur, sınır dışı reddedilir', () => {
  assert.equal(parseGoalKm('12,5'), 12.5);
  assert.equal(parseGoalKm(' 40 '), 40);
  assert.equal(parseGoalKm('0'), null);
  assert.equal(parseGoalKm('5000'), null);
  assert.equal(parseGoalKm('abc'), null);
  assert.equal(parseGoalKm(''), null);
});
