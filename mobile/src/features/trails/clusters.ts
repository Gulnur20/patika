// Haritadaki rota işaretlerini kümeleme: uzaktan bakınca birbirine yakın başlangıçlar tek bir "12" balonu olur,
// yaklaştıkça ayrılır. Saf hesap (React yok), node testleriyle test ediliyor.
//
// Yöntem: harita ızgaraya bölünür, aynı karedeki işaretler bir küme olur. Kare boyutu görünen alanın
// yaklaşık 1/6'sı, ama 2'nin kuvvetine yuvarlanır: küçük yakınlaştırmalarda ızgara değişmez, kümeler zıplamaz.
// Izgara dünyaya sabit (haritayı kaydırınca kümeler yerinde kalır).

export type LatLon = { latitude: number; longitude: number };

export type ClusterItem<T> =
  | { kind: 'single'; key: string; item: T; latitude: number; longitude: number }
  | {
      kind: 'cluster';
      key: string;
      items: T[];
      latitude: number; // ortalama
      longitude: number;
      /** İçindeki işaretleri kapsayan kutu: dokununca harita buraya yaklaşır. */
      bounds: { south: number; west: number; north: number; east: number };
    };

/** Bu kadar yakından bakınca (enlem farkı ~1,5 km) kümeleme yok: her rota ayrı görünür. */
export const NO_CLUSTER_BELOW_DELTA = 0.015;

/** Görünen alanın kaç kare genişliğinde bölüneceği (yaklaşık). */
export const CELLS_ACROSS = 6;

/** Kümedeki rotalar birbirine bu kadar yakınsa (~60 m) yaklaşmak ayırmaz: liste göstermek gerekir. */
export const SAME_SPOT_DEGREES = 0.0006;

/** Görünen alana göre kare boyutu (derece), 2'nin kuvvetine yuvarlanmış. */
export function cellSize(longitudeDelta: number): number {
  const raw = longitudeDelta / CELLS_ACROSS;
  return 2 ** Math.round(Math.log2(raw));
}

export function clusterPoints<T>(
  items: readonly T[],
  position: (item: T) => LatLon,
  keyOf: (item: T) => string,
  region: { latitudeDelta: number; longitudeDelta: number },
): ClusterItem<T>[] {
  const singles = (list: readonly T[]): ClusterItem<T>[] =>
    list.map((item) => ({ kind: 'single', key: keyOf(item), item, ...position(item) }));

  if (region.latitudeDelta < NO_CLUSTER_BELOW_DELTA || items.length < 2) return singles(items);

  const size = cellSize(region.longitudeDelta);
  const cells = new Map<string, T[]>();
  for (const item of items) {
    const p = position(item);
    // Enlemde kare biraz daha kısa: dikey ekranda kareler yaklaşık kare görünsün.
    const key = `${Math.floor(p.latitude / (size * 0.8))}:${Math.floor(p.longitude / size)}`;
    const cell = cells.get(key);
    if (cell) cell.push(item);
    else cells.set(key, [item]);
  }

  const result: ClusterItem<T>[] = [];
  for (const [cellKey, list] of cells) {
    if (list.length === 1) {
      result.push(...singles(list));
      continue;
    }
    const points = list.map(position);
    result.push({
      kind: 'cluster',
      key: `cluster-${size}-${cellKey}`,
      items: list,
      latitude: points.reduce((s, p) => s + p.latitude, 0) / points.length,
      longitude: points.reduce((s, p) => s + p.longitude, 0) / points.length,
      bounds: {
        south: Math.min(...points.map((p) => p.latitude)),
        north: Math.max(...points.map((p) => p.latitude)),
        west: Math.min(...points.map((p) => p.longitude)),
        east: Math.max(...points.map((p) => p.longitude)),
      },
    });
  }
  return result;
}

/** Kümedeki rotalar hemen hemen aynı noktadan mı başlıyor (ör. bir parkurun etapları)? */
export function isSameSpot(bounds: { south: number; west: number; north: number; east: number }): boolean {
  return bounds.north - bounds.south < SAME_SPOT_DEGREES && bounds.east - bounds.west < SAME_SPOT_DEGREES;
}

/** Balonda yazacak sayı: 100 ve üstü "99+". */
export function clusterLabel(count: number): string {
  return count > 99 ? '99+' : String(count);
}
