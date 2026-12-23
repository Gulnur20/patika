// Rotayı takip ederken "rotanın neresindeyim, ne kadar saptım?" hesabı. Hiçbir şey import etmiyor:
// Node ile doğrudan test edilebiliyor (routeProgress.test.mjs).

export type LatLon = { latitude: number; longitude: number };

export type Route = {
  points: LatLon[];
  /** cumulative[i] = başlangıçtan i. noktaya kadar rota boyunca mesafe (metre). */
  cumulative: number[];
  totalMeters: number;
};

export type Progress = {
  /** Rotanın çizgisine en kısa mesafe (metre). */
  distanceToRoute: number;
  /** Rota boyunca başlangıçtan bulunduğum yere kadar (metre). */
  alongMeters: number;
  remainingMeters: number;
  /** Rotanın bana en yakın noktası: saptıysam "rota şu yönde" bunun yönü. */
  nearest: LatLon;
};

const EARTH_RADIUS_M = 6_371_000;
const toRad = (deg: number) => (deg * Math.PI) / 180;

export function haversineMeters(a: LatLon, b: LatLon) {
  const dLat = toRad(b.latitude - a.latitude);
  const dLon = toRad(b.longitude - a.longitude);
  const h = Math.sin(dLat / 2) ** 2 + Math.cos(toRad(a.latitude)) * Math.cos(toRad(b.latitude)) * Math.sin(dLon / 2) ** 2;
  return 2 * EARTH_RADIUS_M * Math.asin(Math.min(1, Math.sqrt(h)));
}

export function buildRoute(points: LatLon[]): Route {
  const cumulative = [0];
  for (let i = 1; i < points.length; i++) cumulative.push(cumulative[i - 1] + haversineMeters(points[i - 1], points[i]));
  return { points, cumulative, totalMeters: cumulative[cumulative.length - 1] ?? 0 };
}

/**
 * Döngü ya da gidiş-dönüş rotalarda aynı yer rotada iki kez geçer (başlangıç = bitiş). Bu kadar
 * metre içinde birden çok aday varsa önceki ilerlemeye en yakın olanı seçiyoruz; yoksa ilerleme
 * başla bitiş arasında zıplardı.
 */
const SAME_PLACE_TOLERANCE_M = 25;

/**
 * Konumun rotaya göre durumu. previousAlong: bir önceki hesaplanan ilerleme (ilk konumda yok).
 * Kısa mesafelerde Dünya düz sayılabilir: konumun etrafında metre cinsinden düzleme çevirip
 * her doğru parçasına dik izdüşüm alıyoruz.
 */
export function locateOnRoute(route: Route, here: LatLon, previousAlong?: number): Progress {
  const { points, cumulative } = route;
  if (points.length === 0) throw new Error('Rota boş.');

  const metersPerDegLat = (Math.PI / 180) * EARTH_RADIUS_M;
  const metersPerDegLon = metersPerDegLat * Math.cos(toRad(here.latitude));
  const toXY = (p: LatLon) => ({
    x: (p.longitude - here.longitude) * metersPerDegLon,
    y: (p.latitude - here.latitude) * metersPerDegLat,
  });

  type Candidate = { distance: number; along: number; nearest: LatLon };
  const candidates: Candidate[] = [];

  if (points.length === 1) {
    candidates.push({ distance: haversineMeters(points[0], here), along: 0, nearest: points[0] });
  }

  for (let i = 0; i < points.length - 1; i++) {
    const a = toXY(points[i]);
    const b = toXY(points[i + 1]);
    const dx = b.x - a.x;
    const dy = b.y - a.y;
    const lengthSq = dx * dx + dy * dy;
    // Konumun (0,0) bu parçaya izdüşümü; parçanın dışına taşmasın diye 0..1 aralığına sıkıştırılır.
    const t = lengthSq === 0 ? 0 : Math.min(1, Math.max(0, -(a.x * dx + a.y * dy) / lengthSq));
    const px = a.x + t * dx;
    const py = a.y + t * dy;
    candidates.push({
      distance: Math.hypot(px, py),
      along: cumulative[i] + t * (cumulative[i + 1] - cumulative[i]),
      nearest: {
        latitude: points[i].latitude + t * (points[i + 1].latitude - points[i].latitude),
        longitude: points[i].longitude + t * (points[i + 1].longitude - points[i].longitude),
      },
    });
  }

  const best = Math.min(...candidates.map((c) => c.distance));
  const close = candidates.filter((c) => c.distance <= best + SAME_PLACE_TOLERANCE_M);
  const chosen =
    previousAlong === undefined
      ? close.reduce((x, y) => (y.distance < x.distance ? y : x))
      : close.reduce((x, y) => (Math.abs(y.along - previousAlong) < Math.abs(x.along - previousAlong) ? y : x));

  return {
    distanceToRoute: chosen.distance,
    alongMeters: chosen.along,
    remainingMeters: Math.max(0, route.totalMeters - chosen.along),
    nearest: chosen.nearest,
  };
}

/** Rotadan bu kadar uzaklaşınca "saptın" uyarısı. GPS şehirde/ormanda 10-20 m oynayabiliyor. */
export const OFF_ROUTE_M = 50;
/** Uyarı ancak bu kadar yaklaşınca kalkar: sınırda gidip gelirken telefon durmadan titremesin. */
export const BACK_ON_ROUTE_M = 30;
/** Arka arkaya bu kadar konum rotanın dışındaysa sapmış sayılır (tek bir GPS sıçraması değil). */
export const OFF_ROUTE_FIXES = 2;

export type FollowState = { offRoute: boolean; outsideCount: number };

export const INITIAL_FOLLOW_STATE: FollowState = { offRoute: false, outsideCount: 0 };

/** Rotanın dışında kalmaya devam edersen uyarı bu aralıkla tekrarlanır (telefon cepteyken ilki duyulmamış olabilir). */
export const OFF_ROUTE_REMINDER_MS = 45_000;

/**
 * Yeni konuma göre "sapmış mı?" durumunu günceller. justLeft: şimdi saptı (titreşim ve sesli uyarı anı),
 * justBack: sapmışken rotaya geri döndü.
 */
export function updateFollowState(
  state: FollowState,
  distanceToRoute: number,
): FollowState & { justLeft: boolean; justBack: boolean } {
  if (state.offRoute) {
    return distanceToRoute <= BACK_ON_ROUTE_M
      ? { offRoute: false, outsideCount: 0, justLeft: false, justBack: true }
      : { ...state, justLeft: false, justBack: false };
  }
  const outsideCount = distanceToRoute > OFF_ROUTE_M ? state.outsideCount + 1 : 0;
  const offRoute = outsideCount >= OFF_ROUTE_FIXES;
  return { offRoute, outsideCount, justLeft: offRoute, justBack: false };
}

/** Sapmışken son uyarıdan beri yeterince zaman geçti mi? (Sesli hatırlatma için.) */
export function reminderDue(offRoute: boolean, lastAlertAt: number, now: number) {
  return offRoute && now - lastAlertAt >= OFF_ROUTE_REMINDER_MS;
}

/**
 * Sesle okunacak mesafe: 10 metreye yuvarlanmış metre, 1 km'den sonra 0,1 km'ye yuvarlanmış kilometre.
 * "60 m" yazısını telefon "altmış em" diye okuyabildiği için birimi yazıyla veriyoruz.
 */
export function spokenDistance(meters: number, words: { meters: (n: number) => string; km: (n: string) => string }, decimal = ',') {
  if (meters < 1000) return words.meters(Math.max(10, Math.round(meters / 10) * 10));
  const km = Math.round(meters / 100) / 10;
  return words.km(Number.isInteger(km) ? String(km) : String(km).replace('.', decimal));
}

/**
 * a'dan b'ye pusula yönü, sekiz yönden biri. names: kuzeyden saat yönünde sekiz ad, o anki dilde
 * (t.follow.directions): ["kuzey", "kuzeydoğu", ...] → "kuzeydoğu".
 */
export function directionName(from: LatLon, to: LatLon, names: readonly string[]) {
  const φ1 = toRad(from.latitude);
  const φ2 = toRad(to.latitude);
  const Δλ = toRad(to.longitude - from.longitude);
  const y = Math.sin(Δλ) * Math.cos(φ2);
  const x = Math.cos(φ1) * Math.sin(φ2) - Math.sin(φ1) * Math.cos(φ2) * Math.cos(Δλ);
  const bearing = ((Math.atan2(y, x) * 180) / Math.PI + 360) % 360;
  return names[Math.round(bearing / 45) % 8];
}

/** Bitişe bu kadar yaklaşınca (ve rotadaysan) rota tamamlanmış sayılır. */
export const FINISH_RADIUS_M = 30;
