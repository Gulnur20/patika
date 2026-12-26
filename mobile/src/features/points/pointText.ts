// Rota çevresindeki su ve mola noktaları: simge, özet satırı ve "sıradaki su". Hiçbir şey import etmiyor:
// Node ile test ediliyor (pointText.test.mjs).

export type MapPointKind = 'Water' | 'Camp' | 'Shelter' | 'Viewpoint' | 'Picnic';

export type MapPoint = {
  id: string;
  kind: MapPointKind;
  name: string | null;
  /** Su için: OpenStreetMap'te içilebilir diye işaretli mi (doğal kaynaklarda çoğu zaman bilinmez). */
  isDrinkable: boolean;
  latitude: number;
  longitude: number;
  distanceFromTrailMeters: number;
};

/** Özet satırındaki sıra: en önemlisi (su) başta. */
const KINDS: MapPointKind[] = ['Water', 'Camp', 'Shelter', 'Picnic', 'Viewpoint'];

const EMOJI: Record<MapPointKind, string> = { Water: '💧', Camp: '⛺', Shelter: '🏠', Picnic: '🧺', Viewpoint: '🔭' };

export const pointEmoji = (kind: MapPointKind) => EMOJI[kind];

/** "💧 2 su · ⛺ 1 kamp"; nokta yoksa boş. */
export function pointSummary(points: MapPoint[], label: (kind: MapPointKind, count: number) => string) {
  return KINDS.map((kind) => ({ kind, count: points.filter((p) => p.kind === kind).length }))
    .filter((k) => k.count > 0)
    .map((k) => `${EMOJI[k.kind]} ${label(k.kind, k.count)}`)
    .join(' · ');
}

/** Su noktalarının rota boyunca yeri, baştan sona. along: noktanın başlangıçtan kaç metre sonra olduğu (locateOnRoute). */
export function waterAlong(points: MapPoint[], along: (p: MapPoint) => number) {
  return points
    .filter((p) => p.kind === 'Water')
    .map(along)
    .sort((a, b) => a - b);
}

/** Önümdeki ilk suya rota boyunca kaç metre var? Kalmadıysa null. 30 m'den yakını "geçtim" sayılır. */
export function metersToNextWater(waters: number[], alongMeters: number): number | null {
  const next = waters.find((w) => w > alongMeters + 30);
  return next === undefined ? null : next - alongMeters;
}
