import assert from 'node:assert/strict';
import { test } from 'node:test';

import { en } from '../../i18n/en.ts';
import { tr } from '../../i18n/tr.ts';
import { recordLines } from './recordText.ts';

const minutes = (m) => `${m} dk`;
const walk = (durationSeconds) => ({ trailId: 'x', walkedAt: '2026-12-01T08:00:00Z', durationSeconds });

test('ilk kez yürünen rotada hiçbir şey söylenmez', () => {
  const record = { attempts: 1, rank: 1, isBest: false, previous: null, best: null };
  assert.deepEqual(recordLines(record, 3600, tr.personalRecord, minutes), []);
});

test('geçen seferden hızlı ve yeni rekor', () => {
  const record = { attempts: 3, rank: 1, isBest: true, previous: walk(3960), best: walk(3700) };
  assert.deepEqual(recordLines(record, 3600, tr.personalRecord, minutes), [
    '🏁 Bu rotayı 3. kez yürüdün',
    '⚡ Geçen seferden 6 dk hızlısın.',
    '🏆 Bu rotadaki en iyi süren!',
  ]);
});

test('geçen seferden yavaş: en iyi süre hatırlatılır', () => {
  const record = { attempts: 2, rank: 2, isBest: false, previous: walk(3300), best: walk(3300) };
  assert.deepEqual(recordLines(record, 3600, tr.personalRecord, minutes), [
    '🏁 Bu rotayı 2. kez yürüdün',
    'Geçen seferden 5 dk yavaşsın.',
    'En iyi süren: 55 dk',
  ]);
});

test('yarım dakikadan az fark "aynı süre", bir dakikadan az fark da en az 1 dk yazılır', () => {
  const same = { attempts: 2, rank: 2, isBest: false, previous: walk(3610), best: walk(3590) };
  assert.equal(recordLines(same, 3600, tr.personalRecord, minutes)[1], tr.personalRecord.same);

  const close = { attempts: 2, rank: 1, isBest: true, previous: walk(3645), best: walk(3645) };
  assert.equal(recordLines(close, 3600, tr.personalRecord, minutes)[1], '⚡ Geçen seferden 1 dk hızlısın.');
});

test('İngilizce', () => {
  const record = { attempts: 4, rank: 1, isBest: true, previous: walk(3960), best: walk(3700) };
  assert.deepEqual(recordLines(record, 3600, en.personalRecord, (m) => `${m} min`), [
    "🏁 You've walked this route 4 times",
    '⚡ 6 min faster than last time.',
    '🏆 Your best time on this route!',
  ]);
});
