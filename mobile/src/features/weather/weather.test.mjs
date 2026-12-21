import assert from 'node:assert/strict';
import { test } from 'node:test';

import { en } from '../../i18n/en.ts';
import { tr } from '../../i18n/tr.ts';
import { dayLabel, daylightNote, describeWeather, localClock } from './weather.ts';

const s = tr.weather;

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
  assert.deepEqual(daylightNote(at('10:00'), 180, today, s), { tone: 'info', text: '🌇 Gün batımı 17:51' });
});

test('bitiş gün batımını geçiyorsa uyarır, saatler rotanın yerel saatiyle', () => {
  const note = daylightNote(at('15:30'), 190, today, s); // bitiş 18:40
  assert.equal(note.tone, 'warn');
  assert.match(note.text, /tahmini bitiş 18:40, gün batımı 17:51/);
});

test('pay azsa hatırlatır', () => {
  const note = daylightNote(at('16:00'), 80, today, s); // bitiş 17:20, 31 dk pay
  assert.equal(note.tone, 'info');
  assert.match(note.text, /31 dk payın kalıyor/);
});

test('gün battıysa fener hatırlatması, doğmadan önce sessiz, tahmin yoksa sessiz', () => {
  assert.equal(daylightNote(at('18:30'), 60, today, s).tone, 'warn');
  assert.equal(daylightNote(at('06:00'), 60, today, s), null);
  assert.equal(daylightNote(at('12:00'), 60, undefined, s), null);
});

test('telefon başka saat dilimindeyse de rotanın saatini gösterir', () => {
  assert.equal(localClock('2026-12-18T17:51:00+03:00'), '17:51');
});

test('hava kodları ve gün adları', () => {
  assert.equal(describeWeather(0, s).text, 'Açık');
  assert.equal(describeWeather(63, s).text, 'Yağmur');
  assert.equal(describeWeather(95, s).emoji, '⛈️');
  assert.equal(describeWeather(null, s).text, 'Bilinmiyor');
  assert.deepEqual(
    ['2026-12-18', '2026-12-19', '2026-12-20'].map((d, i) => dayLabel(d, i, s)),
    ['Bugün', 'Yarın', 'Paz'], // 20 Aralık 2026 pazar
  );
});

test('İngilizce metinler: tekil/çoğul ve gün adları', () => {
  assert.equal(describeWeather(0, en.weather).text, 'Clear');
  assert.equal(dayLabel('2026-12-20', 2, en.weather), 'Sun');
  assert.match(daylightNote(at('16:00'), 80, today, en.weather).text, /only 31 min to spare/);
  assert.equal(en.reviews.count(1), '1 review');
  assert.equal(en.reviews.count(3), '3 reviews');
  assert.equal(tr.reviews.count(1), '1 yorum');
});
