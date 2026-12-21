// Çevrimdışı harita: rotanın çevresinde hangi harita karelerinin (tile) indirileceğini hesaplar.
// Hiçbir şey import etmiyor: Node ile doğrudan test edilebiliyor (tiles.test.mjs).
//
// Harita 256 px'lik karelerden oluşur. Yakınlık (zoom) z'de dünya 2^z × 2^z kareye bölünür; kare
// "z/x/y" ile adlandırılır. Bütün bölgeyi değil, sadece rota çizgisinin iki yanındaki şeridi
// indiriyoruz: hem telefonda az yer tutar hem de gönüllülerin işlettiği harita sunucusunu yormaz.

/** z12 ≈ ilçe, z16 ≈ patikayı ve dereleri ayırt edecek kadar yakın. Daha yakını 16'dan büyütülerek gösterilir. */
export const OFFLINE_MIN_ZOOM = 12;
export const OFFLINE_MAX_ZOOM = 16;
/** Rota çizgisinin iki yanında bu kadar metre: saparsan da haritayı görürsün. */
export const OFFLINE_BUFFER_M = 300;
/** Bir rota için en fazla kare (~25 KB'tan ~35 MB). Çok uzun rotada en yakın seviye bırakılır. */
export const OFFLINE_MAX_TILES = 1500;

const EARTH_CIRCUMFERENCE_M = 40_075_016.686;
const MAX_LAT = 85.0511; // Web Mercator haritanın kenarı

const toRad = (deg: number) => (deg * Math.PI) / 180;

/** Kare boyu (metre), o enlemde. Kuzeye gidildikçe kareler küçülür. */
export function tileSizeMeters(lat: number, zoom: number) {
  return (EARTH_CIRCUMFERENCE_M * Math.cos(toRad(lat))) / 2 ** zoom;
}

/** Noktanın kare koordinatı, kesirli: 1234.6 → 1234. karenin %60'ı. */
export function toTileXY(lon: number, lat: number, zoom: number) {
  const n = 2 ** zoom;
  const clamped = Math.max(-MAX_LAT, Math.min(MAX_LAT, lat));
  const latRad = toRad(clamped);
  return {
    x: ((lon + 180) / 360) * n,
    y: ((1 - Math.log(Math.tan(latRad) + 1 / Math.cos(latRad)) / Math.PI) / 2) * n,
  };
}

/** İki nokta arası yaklaşık mesafe (metre). Birkaç km'lik parçalar için yeterince doğru. */
function approxMeters(a: number[], b: number[]) {
  const meanLat = toRad((a[1] + b[1]) / 2);
  const dx = toRad(b[0] - a[0]) * Math.cos(meanLat) * 6_371_000;
  const dy = toRad(b[1] - a[1]) * 6_371_000;
  return Math.hypot(dx, dy);
}

/**
 * Bir yakınlık seviyesinde rotanın şeridine değen kareler, "z/x/y".
 * coordinates: GeoJSON sırası [boylam, enlem, (irtifa)].
 */
export function tilesAlongPath(coordinates: number[][], zoom: number, bufferMeters = OFFLINE_BUFFER_M): Set<string> {
  const tiles = new Set<string>();
  const n = 2 ** zoom;

  const add = (lon: number, lat: number) => {
    const { x, y } = toTileXY(lon, lat, zoom);
    const b = bufferMeters / tileSizeMeters(lat, zoom); // şerit genişliği, kare cinsinden
    const x0 = Math.max(0, Math.floor(x - b));
    const x1 = Math.min(n - 1, Math.floor(x + b));
    const y0 = Math.max(0, Math.floor(y - b));
    const y1 = Math.min(n - 1, Math.floor(y + b));
    for (let tx = x0; tx <= x1; tx++) for (let ty = y0; ty <= y1; ty++) tiles.add(`${zoom}/${tx}/${ty}`);
  };

  if (coordinates.length === 0) return tiles;
  add(coordinates[0][0], coordinates[0][1]);

  // Noktalar seyrek olabilir (ör. 2 km'lik düz bir parça): aradaki kareler atlanmasın diye
  // her parçayı karenin dörtte biri kadar adımlarla tarıyoruz.
  for (let i = 1; i < coordinates.length; i++) {
    const a = coordinates[i - 1];
    const c = coordinates[i];
    const step = tileSizeMeters(c[1], zoom) / 4;
    const steps = Math.max(1, Math.ceil(approxMeters(a, c) / step));
    for (let s = 1; s <= steps; s++) {
      const t = s / steps;
      add(a[0] + (c[0] - a[0]) * t, a[1] + (c[1] - a[1]) * t);
    }
  }
  return tiles;
}

/** minZoom..maxZoom arasındaki bütün seviyelerin kareleri. */
export function tilesForTrail(coordinates: number[][], maxZoom: number, minZoom = OFFLINE_MIN_ZOOM): Set<string> {
  const all = new Set<string>();
  for (let z = minZoom; z <= maxZoom; z++) tilesAlongPath(coordinates, z).forEach((t) => all.add(t));
  return all;
}

export type TilePlan = { tiles: string[]; maxZoom: number };

/**
 * İndirilecek kareler. Toplam sınırı aşarsa en yakın seviyeden başlayarak seviye bırakılır
 * (çok uzun bir rotada z16 yerine z15'e kadar). Aynı rota için her seferinde aynı sonucu verir:
 * silerken hangi karelerin bu rotaya ait olduğunu yeniden hesaplayabiliyoruz.
 */
export function planTiles(coordinates: number[][], maxTiles = OFFLINE_MAX_TILES): TilePlan {
  const perZoom: Set<string>[] = [];
  for (let z = OFFLINE_MIN_ZOOM; z <= OFFLINE_MAX_ZOOM; z++) perZoom.push(tilesAlongPath(coordinates, z));

  let maxZoom = OFFLINE_MAX_ZOOM;
  let count = perZoom.reduce((sum, s) => sum + s.size, 0);
  while (count > maxTiles && maxZoom > OFFLINE_MIN_ZOOM) {
    count -= perZoom[maxZoom - OFFLINE_MIN_ZOOM].size;
    maxZoom--;
  }

  const tiles: string[] = [];
  // Önce uzak seviyeler: indirme yarıda kalsa bile bütün rota en azından kabaca görünür.
  for (let z = OFFLINE_MIN_ZOOM; z <= maxZoom; z++) tiles.push(...perZoom[z - OFFLINE_MIN_ZOOM]);
  return { tiles, maxZoom };
}
