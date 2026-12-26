// node --test ile çalışır (npm test).
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { nextStage, progressRatio, sortByProgress, withWalked } from './progress.ts';

const trail = (key, stageCount, walkedStageCount, distanceMeters = 100_000) => ({
  key, name: key, stageCount, walkedStageCount, distanceMeters, walkedDistanceMeters: 0, elevationGainMeters: 0,
});
const stage = (trailId, number, walked = false) => ({
  trailId, number, distanceMeters: 10_000, walkedAt: walked ? '2026-12-01T08:00:00Z' : null,
});

test('başlananlar önce, bitenler en sonda', () => {
  const sorted = sortByProgress([trail('biten', 4, 4), trail('kısa', 5, 0, 50_000), trail('uzun', 9, 0, 600_000), trail('az', 10, 1), trail('çok', 10, 6)]);
  assert.deepEqual(sorted.map((t) => t.key), ['çok', 'az', 'uzun', 'kısa', 'biten']);
  assert.equal(progressRatio(trail('x', 0, 0)), 0);
});

test('sıradaki etap son yürünenden sonraki', () => {
  assert.equal(nextStage([stage('a', 1), stage('b', 2, true), stage('c', 3)]).trailId, 'c');
  assert.equal(nextStage([stage('a', 1), stage('b', 2, true)]).trailId, 'a'); // sonda kalmadı: atlanana dön
  assert.equal(nextStage([stage('a', 1, true)]), null);
});

test('iki parçalı etap, iki parçası da yürününce sayılır', () => {
  const start = { trail: trail('x', 2, 0), stages: [stage('a', 1), stage('b1', 2), stage('b2', 2)] };
  const half = withWalked(start, 'b1', '2026-12-26T10:00:00Z');
  assert.equal(half.trail.walkedStageCount, 0);
  assert.equal(half.trail.walkedDistanceMeters, 10_000);
  const full = withWalked(half, 'b2', '2026-12-26T10:00:00Z');
  assert.equal(full.trail.walkedStageCount, 1);
  assert.equal(withWalked(full, 'b1', null).trail.walkedStageCount, 0);
});
