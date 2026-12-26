// node --test ile çalışır (npm test).
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { tr } from '../../i18n/tr.ts';
import { buildRoute, locateOnRoute } from '../follow/routeProgress.ts';
import { metersToNextWater, pointSummary, waterAlong } from './pointText.ts';

const point = (kind, latitude) => ({ id: `${kind}${latitude}`, kind, name: null, isDrinkable: true, latitude, longitude: 28.3601, distanceFromTrailMeters: 9 });

// Kuzeye düz 2 km: 0,009° enlem ≈ 1 km.
const route = buildRoute([
  { latitude: 37.2, longitude: 28.36 },
  { latitude: 37.218, longitude: 28.36 },
]);

test('özet: su başta, olmayan tür yazılmaz', () => {
  const points = [point('Camp', 37.2), point('Water', 37.2), point('Water', 37.21)];
  assert.equal(pointSummary(points, tr.points.count), '💧 2 su · ⛺ 1 kamp yeri');
  assert.equal(pointSummary([], tr.points.count), '');
});

test('sıradaki su: rota boyunca ilk önümdeki', () => {
  const waters = waterAlong(
    [point('Water', 37.2135), point('Viewpoint', 37.206), point('Water', 37.2045)],
    (p) => locateOnRoute(route, p).alongMeters,
  );
  assert.equal(waters.length, 2);
  assert.ok(Math.abs(waters[0] - 500) < 5 && Math.abs(waters[1] - 1501) < 5, String(waters));
  assert.ok(Math.abs(metersToNextWater(waters, 100) - 400) < 5);
  assert.ok(Math.abs(metersToNextWater(waters, 490) - 1011) < 5); // 10 m kalan sayılmaz
  assert.equal(metersToNextWater(waters, 1600), null);
});
