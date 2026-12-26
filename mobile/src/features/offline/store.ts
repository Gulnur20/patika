import AsyncStorage from '@react-native-async-storage/async-storage';
import { Directory, File, Paths } from 'expo-file-system';
import { useEffect, useSyncExternalStore } from 'react';

import { api, type TrailDetails, type TrailFeature } from '@/lib/api';
import type { MapPoint } from '@/features/points/pointText';
import { t } from '@/lib/i18n';
import { TILE_USER_AGENT, tileUrl } from '@/lib/mapTiles';

import { planTiles, tilesForTrail } from './tiles';

// Çevrimdışı rotalar: dağda çoğu zaman internet yok. "İndir" denince rotanın bilgileri, çizgisi ve
// çevresindeki harita kareleri telefona kaydedilir; harita, rota kartı ve "Rotayı takip et"
// internetsiz de çalışır.
//
// Nerede ne var:
//  - liste (küçük): AsyncStorage
//  - rota bilgisi + çizgisi: Paths.document/offline-trails/{id}.json (çizgi binlerce nokta olabilir;
//    AsyncStorage'ın Android'deki kayıt başına sınırına takılmasın)
//  - kareler: Paths.document/offline-tiles/{z}/{x}/{y}.png. Rotalar ortak kullanır (yan yana iki rota
//    aynı kareleri ister); silerken sadece başka rotanın istemediği kareler silinir.
// Önbellek (Paths.cache) değil: telefonda yer azalınca sistem oradakileri silebiliyor.

const STORAGE_KEY = 'patika.offlineTrails.v1';
/** Aynı anda en fazla bu kadar kare indirilir: harita sunucusunu yormamak için. */
const CONCURRENCY = 2;

export type OfflineTrail = {
  id: string;
  title: string;
  difficulty: TrailDetails['difficulty'];
  distanceMeters: number;
  startLatitude: number;
  startLongitude: number;
  savedAt: string;
  /** İndirilen en yakın seviye (çok uzun rotada 16'dan az olabilir). Silerken kareleri yeniden hesaplamak için. */
  maxZoom: number;
  tileCount: number;
  /** İnternet kesildiği için indirilemeyen kareler. Tekrar indirince sadece bunlar indirilir. */
  missingTiles: number;
  bytes: number;
};

export type DownloadProgress = { done: number; total: number };

export type OfflineSnapshot = {
  trails: OfflineTrail[];
  downloads: Record<string, DownloadProgress>; // rota id → sürmekte olan indirme
};

/** Telefondaki kopya: harita ve takip ekranı bununla internetsiz açılır. */
export type SavedTrail = {
  details: TrailDetails;
  path: TrailFeature;
  /** Su ve mola noktaları. Bu özellikten önce indirilmiş rotalarda yok. */
  points?: MapPoint[];
};

let snapshot: OfflineSnapshot = { trails: [], downloads: {} };
let loaded: Promise<void> | null = null;
const listeners = new Set<() => void>();
const savedCache = new Map<string, SavedTrail>();

function update(next: Partial<OfflineSnapshot>, persist = false) {
  snapshot = { ...snapshot, ...next }; // yeni nesne: useSyncExternalStore değişikliği böyle anlar
  listeners.forEach((l) => l());
  if (persist) {
    AsyncStorage.setItem(STORAGE_KEY, JSON.stringify(snapshot.trails)).catch((e) =>
      console.warn('Çevrimdışı rota listesi saklanamadı', e),
    );
  }
}

function ensureLoaded() {
  loaded ??= AsyncStorage.getItem(STORAGE_KEY)
    .then((raw) => {
      if (raw) update({ trails: JSON.parse(raw) as OfflineTrail[] });
    })
    .catch((e) => console.warn('Çevrimdışı rota listesi okunamadı', e));
  return loaded;
}

function setProgress(trailId: string, progress: DownloadProgress | null) {
  const downloads = { ...snapshot.downloads };
  if (progress) downloads[trailId] = progress;
  else delete downloads[trailId];
  update({ downloads });
}

// ─── Dosyalar ───────────────────────────────────────────────────────────────────
const tilesDir = () => new Directory(Paths.document, 'offline-tiles');
const trailsDir = () => new Directory(Paths.document, 'offline-trails');
const trailFile = (id: string) => new File(trailsDir(), `${id}.json`);

function tileFile(key: string) {
  const [z, x, y] = key.split('/');
  return new File(tilesDir(), z, x, `${y}.png`);
}

/** Haritadaki ikinci kare katmanı için adres şablonu: file:///.../offline-tiles/{z}/{x}/{y}.png */
export function offlineTileTemplate() {
  return `${tilesDir().uri.replace(/\/$/, '')}/{z}/{x}/{y}.png`;
}

function deleteQuietly(item: File | Directory) {
  try {
    if (item.exists) item.delete();
  } catch (e) {
    console.warn('Çevrimdışı dosya silinemedi', e);
  }
}

async function readSaved(trailId: string): Promise<SavedTrail | null> {
  const cached = savedCache.get(trailId);
  if (cached) return cached;
  const file = trailFile(trailId);
  if (!file.exists) return null;
  try {
    const saved = JSON.parse(await file.text()) as SavedTrail;
    savedCache.set(trailId, saved);
    return saved;
  } catch (e) {
    console.warn('Çevrimdışı rota okunamadı', e);
    return null;
  }
}

async function downloadTile(key: string) {
  const file = tileFile(key);
  if (file.exists) return; // başka bir rotayla ya da önceki denemede indirildi
  const [z, x] = key.split('/');
  new Directory(tilesDir(), z, x).create({ idempotent: true, intermediates: true });
  try {
    await File.downloadFileAsync(tileUrl(...(key.split('/') as [string, string, string])), file, {
      headers: { 'User-Agent': TILE_USER_AGENT },
      idempotent: true,
    });
  } catch (e) {
    deleteQuietly(file); // yarım kalmış dosya "indirildi" sanılmasın
    throw e;
  }
}

/** Kareleri sırayla (aynı anda CONCURRENCY tane) indirir. İndirilemeyen kare sayısını döner. */
async function downloadTiles(keys: string[], onProgress: (done: number) => void) {
  let next = 0;
  let done = 0;
  let failed = 0;
  let consecutiveFailures = 0;

  async function worker() {
    while (next < keys.length) {
      const key = keys[next++];
      // İnternet tamamen gittiyse yüzlerce kareyi tek tek denemeyelim: kalanlar "eksik" sayılır.
      if (consecutiveFailures >= 5) {
        failed++;
      } else {
        try {
          await downloadTile(key);
          consecutiveFailures = 0;
        } catch {
          try {
            await new Promise((r) => setTimeout(r, 1000)); // anlık kopukluk olabilir: bir kez daha
            await downloadTile(key);
            consecutiveFailures = 0;
          } catch {
            failed++;
            consecutiveFailures++;
          }
        }
      }
      onProgress(++done);
    }
  }

  await Promise.all(Array.from({ length: CONCURRENCY }, worker));
  return failed;
}

// ─── Dışarıya açık işlemler ─────────────────────────────────────────────────────
export const offlineTrails = {
  /**
   * Rotayı telefona indirir (zaten varsa eksik kareleri tamamlar, bilgileri tazeler).
   * Rota bilgisi alınamazsa hata fırlatır; bazı kareler inmezse kaydeder ve missingTiles'ta söyler.
   */
  async download(trailId: string): Promise<OfflineTrail> {
    await ensureLoaded();
    if (snapshot.downloads[trailId]) throw new Error(t.offline.alreadyDownloading);
    setProgress(trailId, { done: 0, total: 0 });
    try {
      const [details, path, points] = await Promise.all([
        api.getTrail(trailId),
        api.getTrailPath(trailId),
        api.listTrailPoints(trailId).catch(() => undefined), // gelmezse rota yine insin
      ]);
      const plan = planTiles(path.geometry.coordinates);

      trailsDir().create({ idempotent: true, intermediates: true });
      trailFile(trailId).write(JSON.stringify({ details, path, points } satisfies SavedTrail));
      savedCache.set(trailId, { details, path, points });

      setProgress(trailId, { done: 0, total: plan.tiles.length });
      let lastShown = 0;
      const missingTiles = await downloadTiles(plan.tiles, (done) => {
        // Her karede değil, yüzde değiştikçe ekranı tazele.
        const percent = Math.floor((done / plan.tiles.length) * 100);
        if (percent !== lastShown || done === plan.tiles.length) {
          lastShown = percent;
          setProgress(trailId, { done, total: plan.tiles.length });
        }
      });

      const bytes = plan.tiles.reduce((sum, key) => {
        const file = tileFile(key);
        return sum + (file.exists ? (file.size ?? 0) : 0);
      }, 0);

      const entry: OfflineTrail = {
        id: trailId,
        title: details.title,
        difficulty: details.difficulty,
        distanceMeters: details.distanceMeters,
        startLatitude: details.startLatitude,
        startLongitude: details.startLongitude,
        savedAt: new Date().toISOString(),
        maxZoom: plan.maxZoom,
        tileCount: plan.tiles.length,
        missingTiles,
        bytes,
      };
      update({ trails: [entry, ...snapshot.trails.filter((t) => t.id !== trailId)] }, true);
      return entry;
    } finally {
      setProgress(trailId, null);
    }
  },

  /** Rotayı telefondan siler. Kareleri başka indirilmiş rota da kullanıyorsa onlar kalır. */
  async remove(trailId: string) {
    await ensureLoaded();
    const entry = snapshot.trails.find((t) => t.id === trailId);
    if (!entry) return;
    const others = snapshot.trails.filter((t) => t.id !== trailId);
    update({ trails: others }, true);

    try {
      const saved = await readSaved(trailId);
      savedCache.delete(trailId);
      deleteQuietly(trailFile(trailId));

      // Başka bir rota inerken kare silmeyelim (aynı kareyi istiyor olabilir); artanlar sonra temizlenir.
      if (Object.keys(snapshot.downloads).length > 0) return;

      if (others.length === 0) {
        deleteQuietly(tilesDir()); // son rota: klasörü tamamen sil (yarım kalmış indirmelerin artıkları da gider)
        return;
      }
      if (!saved) return;

      const keep = new Set<string>();
      for (const other of others) {
        const s = await readSaved(other.id);
        if (s) tilesForTrail(s.path.geometry.coordinates, other.maxZoom).forEach((k) => keep.add(k));
      }
      for (const key of tilesForTrail(saved.path.geometry.coordinates, entry.maxZoom)) {
        if (!keep.has(key)) deleteQuietly(tileFile(key));
      }
    } catch (e) {
      console.warn('Çevrimdışı rota dosyaları silinemedi', e);
    }
  },

  /** Telefondaki kopya (yoksa null). Çizgi değişmediği için internet olsa da bunu kullanmak güvenli. */
  async get(trailId: string): Promise<SavedTrail | null> {
    await ensureLoaded();
    if (!snapshot.trails.some((t) => t.id === trailId)) return null;
    return readSaved(trailId);
  },
};

function subscribe(listener: () => void) {
  listeners.add(listener);
  return () => listeners.delete(listener);
}

/** İndirilmiş rotalar ve süren indirmeler. */
export function useOfflineTrails(): OfflineSnapshot {
  useEffect(() => {
    void ensureLoaded();
  }, []);
  return useSyncExternalStore(subscribe, () => snapshot);
}

export type OfflineStatus =
  | { kind: 'none' }
  | { kind: 'downloading'; progress: DownloadProgress }
  | { kind: 'saved'; trail: OfflineTrail };

/** Tek bir rotanın durumu: rota kartındaki indirme düğmesi için. */
export function useOfflineStatus(trailId: string): OfflineStatus {
  const { trails, downloads } = useOfflineTrails();
  const progress = downloads[trailId];
  if (progress) return { kind: 'downloading', progress };
  const trail = trails.find((t) => t.id === trailId);
  return trail ? { kind: 'saved', trail } : { kind: 'none' };
}
