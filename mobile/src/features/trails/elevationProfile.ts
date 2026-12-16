import { distanceMeters } from '@/features/recording/metrics';

/** Profildeki bir nokta: başlangıçtan uzaklık (m), irtifa (m) ve haritadaki yeri. */
export type ProfilePoint = { distance: number; elevation: number; latitude: number; longitude: number };

export type ElevationProfile = {
  points: ProfilePoint[];
  totalDistance: number;
  minElevation: number;
  maxElevation: number;
};

/**
 * Telefon ekranı ~300 piksel genişliğinde: binlerce noktayı çizmek yavaşlatır ve fark edilmez.
 * Bu kadar noktaya inceltiyoruz (her parçanın en yüksek ve en alçak noktası korunur, tepeler kaybolmaz).
 */
export const MAX_PROFILE_POINTS = 160;

/**
 * GeoJSON koordinatlarından ([boylam, enlem, irtifa]) yükseklik profili.
 * İrtifası olmayan rotada (2 elemanlı koordinatlar) ya da tek noktada null döner.
 */
export function buildElevationProfile(coordinates: number[][], maxPoints = MAX_PROFILE_POINTS): ElevationProfile | null {
  if (coordinates.length < 2 || coordinates.some((c) => c.length < 3)) return null;

  const all: ProfilePoint[] = [];
  let distance = 0;
  coordinates.forEach(([longitude, latitude, elevation], i) => {
    if (i > 0) {
      const [prevLon, prevLat] = coordinates[i - 1];
      distance += distanceMeters({ latitude: prevLat, longitude: prevLon }, { latitude, longitude });
    }
    all.push({ distance, elevation, latitude, longitude });
  });

  const points = downsample(all, maxPoints);
  const elevations = all.map((p) => p.elevation);
  return {
    points,
    totalDistance: distance,
    minElevation: Math.min(...elevations),
    maxElevation: Math.max(...elevations),
  };
}

/** Noktaları eşit mesafeli kovalara böler; her kovadan en alçak ve en yüksek noktayı (sırasıyla) alır. */
function downsample(points: ProfilePoint[], maxPoints: number): ProfilePoint[] {
  if (points.length <= maxPoints) return points;

  const buckets = Math.floor((maxPoints - 2) / 2);
  const total = points[points.length - 1].distance;
  const result: ProfilePoint[] = [points[0]];

  let start = 1;
  for (let b = 1; b <= buckets; b++) {
    const until = (total * b) / buckets;
    let low: ProfilePoint | null = null;
    let high: ProfilePoint | null = null;
    let end = start;
    while (end < points.length - 1 && points[end].distance <= until) {
      const p = points[end];
      if (!low || p.elevation < low.elevation) low = p;
      if (!high || p.elevation > high.elevation) high = p;
      end++;
    }
    if (low && high) {
      if (low === high) result.push(low);
      else result.push(...(low.distance < high.distance ? [low, high] : [high, low]));
    }
    start = end;
  }

  result.push(points[points.length - 1]);
  return result;
}

/** Verilen mesafeye en yakın profil noktası (ikili arama). */
export function pointAtDistance(points: ProfilePoint[], distance: number): ProfilePoint {
  let lo = 0;
  let hi = points.length - 1;
  while (hi - lo > 1) {
    const mid = (lo + hi) >> 1;
    if (points[mid].distance < distance) lo = mid;
    else hi = mid;
  }
  return distance - points[lo].distance <= points[hi].distance - distance ? points[lo] : points[hi];
}
