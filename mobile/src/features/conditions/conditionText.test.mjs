import assert from 'node:assert/strict';
import { test } from 'node:test';

import { en } from '../../i18n/en.ts';
import { tr } from '../../i18n/tr.ts';
import { daysLeft, groupConditions, timeAgo } from './conditionText.ts';

const now = Date.parse('2026-12-21T12:00:00Z');
const at = (minutesAgo) => new Date(now - minutesAgo * 60_000).toISOString();
const c = (id, type, minutesAgo) => ({
  id, type, note: null, userName: 'u', createdAt: at(minutesAgo), expiresAt: at(-60 * 24),
  latitude: null, longitude: null, canDelete: false,
});

test('aynı tür tek satırda, ciddi olan önce, sonra en yeni', () => {
  const groups = groupConditions([
    c('1', 'Muddy', 10),
    c('2', 'Closed', 3000),
    c('3', 'Muddy', 60),
    c('4', 'SnowIce', 5),
  ]);
  assert.deepEqual(groups.map((g) => [g.type, g.count, g.latest.id]), [
    ['Closed', 1, '2'],
    ['SnowIce', 1, '4'],
    ['Muddy', 2, '1'],
  ]);
});

test('ne zaman bildirildi: dakika, saat, gün', () => {
  assert.equal(timeAgo(at(0), now, tr.conditions), 'az önce');
  assert.equal(timeAgo(at(12), now, tr.conditions), '12 dk önce');
  assert.equal(timeAgo(at(185), now, tr.conditions), '3 sa önce');
  assert.equal(timeAgo(at(60 * 49), now, tr.conditions), '2 gün önce');
  assert.equal(timeAgo(at(60 * 24), now, en.conditions), '1 day ago');
  assert.equal(timeAgo(at(60 * 72), now, en.conditions), '3 days ago');
});

test('kalan gün en az 1', () => {
  assert.equal(daysLeft(at(-60), now), 1);
  assert.equal(daysLeft(at(-60 * 24 * 2.5), now), 3);
  assert.equal(daysLeft(at(10), now), 1);
});
