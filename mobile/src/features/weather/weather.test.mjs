import assert from 'node:assert/strict';
import { test } from 'node:test';

import { dayLabel, daylightNote, describeWeather, localClock } from './weather.ts';

// Muğla, 18 Aralık: gün doğumu 08:14, batımı 17:51 (+03:00).
const today = {
  date: '2026-12-18',
  weatherCode: 0,
  maxC: 14,
  minC: 5,
  precipitationProbability: 0,
  windMaxKmh: 6,
  sunrise: '2026-12-18T08:14:00+03:00',
  sunset: '2026-12-18T17:51:00+03:00',
};
const at = (clock) => new Date(`2026-12-18T${clock}:00+03:00`);

test('vakit bolsa sadece gün batımını söyler', () => {
  assert.deepEqual(daylightNote(at('10:00'), 180, today), { tone: 'info', text: '🌇 Gün batımı 17:51' });
});

test('bitiş gün batımını geçiyorsa uyarır, saatler rotanın yerel saatiyle', () => {
  const note = daylightNote(at('15:30'), 190, today); // bitiş 18:40
  assert.equal(note.tone, 'warn');
  assert.match(note.text, /tahmini bitiş 18:40, gün batımı 17:51/);
});

test('pay azsa hatırlatır', () => {
  const note = daylightNote(at('16:00'), 80, today); // bitiş 17:20, 31 dk pay
  assert.equal(note.tone, 'info');
  assert.match(note.text, /31 dk payın kalıyor/);
});

test('gün battıysa fener hatırlatması, doğmadan önce sessiz, tahmin yoksa sessiz', () => {
  assert.equal(daylightNote(at('18:30'), 60, today).tone, 'warn');
  assert.equal(daylightNote(at('06:00'), 60, today), null);
  assert.equal(daylightNote(at('12:00'), 60, undefined), null);
});

test('telefon başka saat dilimindeyse de rotanın saatini gösterir', () => {
  assert.equal(localClock('2026-12-18T17:51:00+03:00'), '17:51');
});

test('hava kodları ve gün adları', () => {
  assert.equal(describeWeather(0).text, 'Açık');
  assert.equal(describeWeather(63).text, 'Yağmur');
  assert.equal(describeWeather(95).emoji, '⛈️');
  assert.equal(describeWeather(null).text, 'Bilinmiyor');
  assert.deepEqual(
    ['2026-12-18', '2026-12-19', '2026-12-20'].map((d, i) => dayLabel(d, i)),
    ['Bugün', 'Yarın', 'Paz'], // 20 Aralık 2026 pazar
  );
});
