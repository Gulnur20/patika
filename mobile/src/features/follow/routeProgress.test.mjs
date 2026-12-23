// node --test ile çalışır (npm test). Node, TypeScript dosyasını tiplerini atarak doğrudan yükler.
import assert from 'node:assert/strict';
import { test } from 'node:test';

import {
  INITIAL_FOLLOW_STATE,
  buildRoute,
  directionName,
  locateOnRoute,
  reminderDue,
  spokenDistance,
  updateFollowState,
} from './routeProgress.ts';
import { tr } from '../../i18n/tr.ts';

const names = tr.follow.directions;

// Kuzeye düz 2 km: 0,009° enlem ≈ 1 km.
const north = buildRoute([
  { latitude: 37.2, longitude: 28.36 },
  { latitude: 37.209, longitude: 28.36 },
  { latitude: 37.218, longitude: 28.36 },
]);

const near = (actual, expected, tolerance, message) =>
  assert.ok(Math.abs(actual - expected) <= tolerance, `${message}: ${actual} ≠ ${expected} ± ${tolerance}`);

test('rotanın üstünde: ilerleme ve kalan mesafe', () => {
  const p = locateOnRoute(north, { latitude: 37.2045, longitude: 28.36 });
  near(north.totalMeters, 2001, 5, 'toplam');
  near(p.distanceToRoute, 0, 0.5, 'rotaya uzaklık');
  near(p.alongMeters, 500, 3, 'ilerleme');
  near(p.remainingMeters, 1501, 5, 'kalan');
});

test('rotanın yanında: dik uzaklık ve en yakın nokta', () => {
  // 0,001° boylam bu enlemde ≈ 88 m doğu.
  const p = locateOnRoute(north, { latitude: 37.209, longitude: 28.361 });
  near(p.distanceToRoute, 88.6, 1.5, 'rotaya uzaklık');
  near(p.alongMeters, 1000, 3, 'ilerleme');
  assert.equal(directionName({ latitude: 37.209, longitude: 28.361 }, p.nearest, names), 'batı');
});

test('rotanın başından önce ve sonundan sonra uçlara sıkışır', () => {
  near(locateOnRoute(north, { latitude: 37.19, longitude: 28.36 }).alongMeters, 0, 0.5, 'başlangıç öncesi');
  near(locateOnRoute(north, { latitude: 37.23, longitude: 28.36 }).remainingMeters, 0, 0.5, 'bitiş sonrası');
});

test('döngü rotada başlangıç ve bitiş aynı yer: önceki ilerlemeye göre seçilir', () => {
  // Kare tur: kuzey → doğu → güney → batı, başladığı yere döner (~4 km).
  const loop = buildRoute([
    { latitude: 37.2, longitude: 28.36 },
    { latitude: 37.209, longitude: 28.36 },
    { latitude: 37.209, longitude: 28.3713 },
    { latitude: 37.2, longitude: 28.3713 },
    { latitude: 37.2, longitude: 28.36 },
  ]);
  const start = { latitude: 37.2, longitude: 28.36 };

  near(locateOnRoute(loop, start, 0).alongMeters, 0, 1, 'yeni başladı');
  near(locateOnRoute(loop, start, loop.totalMeters - 50).remainingMeters, 0, 1, 'turu bitiriyor');
});

test('sapma uyarısı: tek GPS sıçraması uyarmaz, iki konum dışarıdaysa bir kez uyarır', () => {
  let s = updateFollowState(INITIAL_FOLLOW_STATE, 70);
  assert.equal(s.offRoute, false);
  s = updateFollowState(s, 75);
  assert.deepEqual([s.offRoute, s.justLeft], [true, true]);
  s = updateFollowState(s, 80);
  assert.deepEqual([s.offRoute, s.justLeft], [true, false]); // tekrar titremez
  s = updateFollowState(s, 40);
  assert.equal(s.offRoute, true); // 30 m'ye inmeden uyarı kalkmaz
  s = updateFollowState(s, 20);
  assert.deepEqual([s.offRoute, s.justBack], [false, true]); // "rotaya döndün"
  s = updateFollowState(s, 10);
  assert.equal(s.justBack, false); // bir kez söylenir
});

test("sesli hatırlatma: sapmışken 45 saniyede bir", () => {
  assert.equal(reminderDue(true, 0, 44_000), false);
  assert.equal(reminderDue(true, 0, 45_000), true);
  assert.equal(reminderDue(false, 0, 90_000), false);
});

test("sesle okunan mesafe", () => {
  const words = tr.follow.voice;
  assert.equal(spokenDistance(63, words), "60 metre");
  assert.equal(spokenDistance(3, words), "10 metre");
  assert.equal(spokenDistance(1260, words), "1,3 kilometre");
  assert.equal(spokenDistance(2000, words), "2 kilometre");
});

test('pusula yönleri', () => {
  const o = { latitude: 37.2, longitude: 28.36 };
  assert.equal(directionName(o, { latitude: 37.21, longitude: 28.36 }, names), 'kuzey');
  assert.equal(directionName(o, { latitude: 37.21, longitude: 28.373 }, names), 'kuzeydoğu');
  assert.equal(directionName(o, { latitude: 37.19, longitude: 28.36 }, names), 'güney');
});
