// node --test ile çalışır (npm test).
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { cellSize, clusterLabel, clusterPoints, isSameSpot, NO_CLUSTER_BELOW_DELTA } from './clusters.ts';

const at = (id, latitude, longitude) => ({ id, latitude, longitude });
const run = (items, delta) =>
  clusterPoints(items, (p) => p, (p) => p.id, { latitudeDelta: delta, longitudeDelta: delta });

test('uzaktan bakınca yakın rotalar tek küme olur, uzaktaki ayrı kalır', () => {
  const items = [at('a', 37.2101, 28.3601), at('b', 37.2102, 28.3602), at('c', 37.2103, 28.3603), at('d', 38.5, 29.9)];
  const result = run(items, 2);
  const cluster = result.find((r) => r.kind === 'cluster');
  assert.equal(result.length, 2);
  assert.deepEqual(cluster.items.map((i) => i.id).sort(), ['a', 'b', 'c']);
  assert.equal(result.find((r) => r.kind === 'single').item.id, 'd');
  assert.ok(Math.abs(cluster.latitude - 37.2102) < 1e-9); // ortalama
});

test('yakından bakınca kümeleme yok', () => {
  const items = [at('a', 37.21, 28.36), at('b', 37.2101, 28.3601)];
  assert.ok(run(items, NO_CLUSTER_BELOW_DELTA / 2).every((r) => r.kind === 'single'));
});

test('tek işaret hiç kümelenmez', () => {
  assert.equal(run([at('a', 37, 28)], 5)[0].kind, 'single');
});

test('kare boyutu 2nin kuvveti: küçük yakınlaştırmada ızgara değişmez', () => {
  assert.equal(cellSize(0.18), cellSize(0.2));
  assert.ok(Number.isInteger(Math.log2(cellSize(0.18))));
  assert.ok(cellSize(0.4) > cellSize(0.1));
});

test('aynı noktadan başlayan rotalar ve balon yazısı', () => {
  assert.ok(isSameSpot({ south: 37.21, north: 37.2102, west: 28.36, east: 28.3603 }));
  assert.ok(!isSameSpot({ south: 37.21, north: 37.23, west: 28.36, east: 28.36 }));
  assert.equal(clusterLabel(7), '7');
  assert.equal(clusterLabel(150), '99+');
});
