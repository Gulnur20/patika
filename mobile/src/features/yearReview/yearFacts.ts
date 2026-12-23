// Yıllık özetteki "ne kadar ettiği" karşılaştırmaları. Hiçbir şey import etmiyor:
// Node ile doğrudan test edilebiliyor (yearFacts.test.mjs).

export const MARATHON_M = 42_195;
/** Likya Yolu: Fethiye'den Antalya'ya uzun mesafe yürüyüş yolu. */
export const LYCIAN_WAY_M = 540_000;
export const FOOTBALL_PITCH_M = 105;

export const EVEREST_M = 8849;
export const ARARAT_M = 5137;
export const EIFFEL_M = 330;
/** Bir bina katı yaklaşık bu kadar. */
export const FLOOR_M = 3;

export type DistanceFact = { kind: 'lycian' | 'marathon' | 'football'; times: number };
export type ClimbFact = { kind: 'everest' | 'ararat' | 'eiffel' | 'floors'; times: number };
export type YearChange = { kind: 'first' } | { kind: 'same' } | { kind: 'more' | 'less'; meters: number };

/** 1,24 → 1,2; 12,6 → 13: büyük sayılarda ondalık kalabalık yapar. */
export function roundTimes(x: number) {
  return x >= 10 ? Math.round(x) : Math.round(x * 10) / 10;
}

/** Yürünen mesafeyi bilinen bir şeyle karşılaştırır: en büyük uyan ölçü seçilir. */
export function distanceFact(meters: number): DistanceFact | null {
  if (meters <= 0) return null;
  if (meters >= LYCIAN_WAY_M) return { kind: 'lycian', times: roundTimes(meters / LYCIAN_WAY_M) };
  if (meters >= MARATHON_M) return { kind: 'marathon', times: roundTimes(meters / MARATHON_M) };
  const pitches = Math.round(meters / FOOTBALL_PITCH_M);
  return pitches >= 1 ? { kind: 'football', times: pitches } : null;
}

/** Tırmanılan yüksekliği bir dağla ya da yapıyla karşılaştırır. */
export function climbFact(meters: number): ClimbFact | null {
  if (meters <= 0) return null;
  if (meters >= EVEREST_M) return { kind: 'everest', times: roundTimes(meters / EVEREST_M) };
  if (meters >= ARARAT_M) return { kind: 'ararat', times: roundTimes(meters / ARARAT_M) };
  if (meters >= EIFFEL_M) return { kind: 'eiffel', times: roundTimes(meters / EIFFEL_M) };
  const floors = Math.round(meters / FLOOR_M);
  return floors >= 1 ? { kind: 'floors', times: floors } : null;
}

/** Geçen yıla göre: yarım km'den az fark "aynı" sayılır; geçen yıl hiç yürüyüş yoksa "ilk yıl". */
export function compareYears(thisYearMeters: number, previousYearMeters: number): YearChange {
  if (previousYearMeters <= 0) return { kind: 'first' };
  const diff = thisYearMeters - previousYearMeters;
  if (Math.abs(diff) < 500) return { kind: 'same' };
  return { kind: diff > 0 ? 'more' : 'less', meters: Math.abs(diff) };
}
