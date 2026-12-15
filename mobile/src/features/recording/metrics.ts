import type { TrackPoint } from './types';

// Bu hesaplar sadece ekranda canlı göstermek için. Kesin değerleri sunucu
// (TrailMetricsCalculator) aynı yöntemle yeniden hesaplıyor.

const EARTH_RADIUS_M = 6_371_000;
const ELEVATION_NOISE_M = 3; // backend ile aynı eşik

const toRad = (deg: number) => (deg * Math.PI) / 180;

/** İki nokta arası mesafe, metre (Haversine). */
export function distanceMeters(a: Pick<TrackPoint, 'latitude' | 'longitude'>, b: Pick<TrackPoint, 'latitude' | 'longitude'>) {
  const dLat = toRad(b.latitude - a.latitude);
  const dLon = toRad(b.longitude - a.longitude);
  const h =
    Math.sin(dLat / 2) ** 2 + Math.cos(toRad(a.latitude)) * Math.cos(toRad(b.latitude)) * Math.sin(dLon / 2) ** 2;
  return 2 * EARTH_RADIUS_M * Math.asin(Math.min(1, Math.sqrt(h)));
}

/** GPS titremesini (3 m altı) yok sayarak toplam tırmanış. */
export function elevationGain(elevations: number[]) {
  let reference: number | null = null;
  let gain = 0;
  for (const e of elevations) {
    if (reference === null) {
      reference = e;
      continue;
    }
    const diff = e - reference;
    if (diff >= ELEVATION_NOISE_M) {
      gain += diff;
      reference = e;
    } else if (diff < 0) {
      reference = e;
    }
  }
  return gain;
}

export type Summary = { distanceMeters: number; elevationGainMeters: number; durationSeconds: number };

export function summarize(points: TrackPoint[], startedAt: string | null, endAt: Date = new Date()): Summary {
  let distance = 0;
  for (let i = 1; i < points.length; i++) distance += distanceMeters(points[i - 1], points[i]);

  const elevations = points.map((p) => p.elevation).filter((e): e is number => e !== null);
  const start = startedAt ? Date.parse(startedAt) : NaN;
  const durationSeconds = Number.isNaN(start) ? 0 : Math.max(0, Math.round((endAt.getTime() - start) / 1000));

  return { distanceMeters: distance, elevationGainMeters: elevationGain(elevations), durationSeconds };
}

/** 850 → "850 m", 6240 → "6,24 km" */
export function formatDistance(meters: number) {
  if (meters < 1000) return `${Math.round(meters)} m`;
  return `${(meters / 1000).toFixed(2).replace('.', ',')} km`;
}

/** 4805 → "1:20:05", 125 → "2:05" */
export function formatDuration(totalSeconds: number) {
  const h = Math.floor(totalSeconds / 3600);
  const m = Math.floor((totalSeconds % 3600) / 60);
  const s = totalSeconds % 60;
  const pad = (n: number) => String(n).padStart(2, '0');
  return h > 0 ? `${h}:${pad(m)}:${pad(s)}` : `${m}:${pad(s)}`;
}
