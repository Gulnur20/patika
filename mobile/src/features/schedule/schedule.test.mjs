// node --test ile çalışır (npm test).
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { tr } from '../../i18n/tr.ts';
import { atMinute, clockText, dateKey, dayOptions, dayText, daysUntil, reminderTime, stepMinute, upcoming } from './schedule.ts';

const now = new Date(2026, 11, 30, 14, 20); // 30 Aralık 2026 Çarşamba 14:20
const s = { ...tr.weather, months: tr.charts.months };

test('günler ay ve yıl sınırını geçer', () => {
  const days = dayOptions(now, 4);
  assert.deepEqual(days.map((d) => dayText(d, now, s)), ['Bugün', 'Yarın', 'Cum 1 Oca', 'Cmt 2 Oca']);
  assert.equal(daysUntil(days[3], now), 3);
  assert.equal(dateKey(days[2]), '2027-01-01');
});

test('saat yarım saat adımla değişir, gece yarısında döner', () => {
  assert.equal(clockText(atMinute(now, 540)), '09:00');
  assert.equal(clockText(atMinute(now, stepMinute(540, -1))), '08:30');
  assert.equal(stepMinute(1410, 1), 0);
  assert.equal(stepMinute(0, -1), 1410);
});

test('hatırlatma bir gün önce 19:00, geç kalındıysa 2 saat önce', () => {
  assert.deepEqual(reminderTime(new Date(2027, 0, 2, 9), now), new Date(2027, 0, 1, 19));
  assert.deepEqual(reminderTime(new Date(2026, 11, 31, 9), now), new Date(2026, 11, 30, 19)); // yarın: bu akşam
  assert.deepEqual(reminderTime(new Date(2026, 11, 30, 18), now), new Date(2026, 11, 30, 16)); // bugün
  assert.equal(reminderTime(new Date(2026, 11, 30, 15), now), null);
});

test('geçmiş planlar düşer, yakın olan önce', () => {
  const plan = (trailId, date) => ({ trailId, title: trailId, estimatedMinutes: 60, startsAt: date.toISOString(), reminderId: null });
  const list = upcoming([plan('sonra', new Date(2027, 0, 5, 9)), plan('dün', new Date(2026, 11, 29, 9)), plan('bu sabah', new Date(2026, 11, 30, 9))], now);
  assert.deepEqual(list.map((p) => p.trailId), ['bu sabah', 'sonra']);
});
