// node --test ile çalışır (npm test).
import assert from 'node:assert/strict';
import { test } from 'node:test';

import {
  OFFLINE_MAX_ZOOM,
  OFFLINE_MIN_ZOOM,
  planTiles,
  tileSizeMeters,
  tilesAlongPath,
  tilesForTrail,
  toTileXY,
} from './tiles.ts';

// Muğla civarı, kuzeye düz ~10 km (0,009° enlem ≈ 1 km). İki uç nokta: aradaki kareler de bulunmalı.
const straight = [
  [28.36, 37.2],
  [28.36, 37.29],
];

test('bilinen bir noktanın karesi doğru', () => {
  // OSM'nin örneği: z0'da tek kare; z1'de Muğla kuzeydoğu çeyrekte.
  const z0 = toTileXY(28.36, 37.2, 0);
  assert.equal(Math.floor(z0.x), 0);
  assert.equal(Math.floor(z0.y), 0);
  const z1 = toTileXY(28.36, 37.2, 1);
  assert.equal(Math.floor(z1.x), 1);
  assert.equal(Math.floor(z1.y), 0);
  // Greenwich ve ekvator z10'da tam ortadaki karenin köşesi.
  const center = toTileXY(0, 0, 10);
  assert.equal(center.x, 512);
  assert.ok(Math.abs(center.y - 512) < 1e-9);
});

test('kare boyu yakınlaştıkça yarıya iner', () => {
  const z15 = tileSizeMeters(37.2, 15);
  assert.ok(Math.abs(tileSizeMeters(37.2, 16) - z15 / 2) < 1e-6);
  assert.ok(z15 > 900 && z15 < 1000, `z15'te ~975 m olmalı: ${z15}`);
});

test('seyrek noktalar arasındaki kareler atlanmaz', () => {
  const tiles = tilesAlongPath(straight, 16, 0);
  const ys = [...tiles].map((t) => Number(t.split('/')[2]));
  const min = Math.min(...ys);
  const max = Math.max(...ys);
  // Şerit genişliği 0: x sabit, y'ler kesintisiz bir dizi olmalı.
  assert.equal(new Set(ys).size, max - min + 1);
  assert.ok(max - min >= 18, `10 km z16'da ~20 kare: ${max - min + 1}`);
  assert.equal(new Set([...tiles].map((t) => t.split('/')[1])).size, 1);
});

test('şerit, çizginin iki yanındaki kareleri de alır', () => {
  const narrow = tilesAlongPath(straight, 16, 0);
  const wide = tilesAlongPath(straight, 16, 300);
  assert.ok(wide.size > narrow.size);
  const xs = new Set([...wide].map((t) => t.split('/')[1]));
  assert.ok(xs.size >= 2 && xs.size <= 3, `300 m şerit z16'da (~490 m kare) 2-3 sütun: ${xs.size}`);
});

test('plan: bütün seviyeler, uzak seviyeler önce, tekrar yok', () => {
  const plan = planTiles(straight);
  assert.equal(plan.maxZoom, OFFLINE_MAX_ZOOM);
  assert.equal(new Set(plan.tiles).size, plan.tiles.length);
  const zooms = plan.tiles.map((t) => Number(t.split('/')[0]));
  assert.equal(zooms[0], OFFLINE_MIN_ZOOM);
  assert.deepEqual(zooms, [...zooms].sort((a, b) => a - b));
  assert.ok(plan.tiles.length < 300, `10 km için makul sayıda kare: ${plan.tiles.length}`);
  // Silerken yeniden hesaplanan küme aynı olmalı.
  assert.deepEqual(new Set(plan.tiles), tilesForTrail(straight, plan.maxZoom));
});

test('sınır aşılırsa en yakın seviye bırakılır', () => {
  const full = planTiles(straight);
  const limited = planTiles(straight, full.tiles.length - 1);
  assert.equal(limited.maxZoom, OFFLINE_MAX_ZOOM - 1);
  assert.ok(limited.tiles.every((t) => Number(t.split('/')[0]) < OFFLINE_MAX_ZOOM));
});

test('boş rota için kare yok', () => {
  assert.equal(planTiles([]).tiles.length, 0);
});
