// node --test ile çalışır (npm test).
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { routeShape } from './routeShape.ts';

const box = { width: 200, height: 100, padding: 10 };

test('iki noktadan az rota çizilmez', () => {
  assert.deepEqual(routeShape([[28, 37]], box), { d: '', start: null, end: null });
});

test('rota kutuya sığar ve ortalanır, kuzey yukarıda', () => {
  // Kuzeye giden düz çizgi: dikey, yatayda ortada.
  const { d, start, end } = routeShape([[28, 37], [28, 37.01]], box);
  assert.ok(d.startsWith('M'));
  assert.equal(start.x, 100);
  assert.equal(end.x, 100);
  assert.equal(start.y, 90); // güney altta
  assert.equal(end.y, 10); // kuzey üstte
});

test('en-boy oranı korunur: doğu-batı çizgisi kutunun genişliğini doldurur', () => {
  const { start, end } = routeShape([[28, 37], [28.01, 37]], box);
  assert.equal(start.x, 10);
  assert.equal(end.x, 190);
  assert.equal(start.y, 50);
});

test('her nokta kutunun içinde kalır', () => {
  const coords = Array.from({ length: 50 }, (_, i) => [28 + Math.sin(i) * 0.02, 37 + i * 0.001]);
  const { d } = routeShape(coords, box);
  for (const [, x, y] of d.matchAll(/[ML]([\d.]+) ([\d.]+)/g)) {
    assert.ok(+x >= 10 && +x <= 190 && +y >= 10 && +y <= 90, `${x},${y}`);
  }
});

test('çok noktalı rota seyreltilir, son nokta kalır', () => {
  const coords = Array.from({ length: 1001 }, (_, i) => [28 + i * 0.0001, 37]);
  const shape = routeShape(coords, box, 100);
  assert.ok(shape.d.split('L').length <= 102);
  assert.equal(shape.end.x, 190);
});

test('yerinde duran kayıt ortaya düşer', () => {
  const { start, end } = routeShape([[28, 37], [28, 37]], box);
  assert.deepEqual(start, { x: 100, y: 50 });
  assert.deepEqual(end, { x: 100, y: 50 });
});
