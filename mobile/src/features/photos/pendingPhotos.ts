import AsyncStorage from '@react-native-async-storage/async-storage';
import { Directory, File, Paths } from 'expo-file-system';
import * as ImagePicker from 'expo-image-picker';
import { useSyncExternalStore } from 'react';

import { recording } from '@/features/recording/store';
import { ApiError, api } from '@/lib/api';

import { shrink } from './addPhotos';
import { photoStore } from './store';

// Yürüyüş sırasında çekilen fotoğrafların kuyruğu. Rota henüz sunucuda yok: fotoğraflar telefonda
// bekler, rota kaydedilince ona bağlanıp yüklenir. Dağda internet yoksa ya da yükleme yarıda kalırsa
// kaybolmasınlar diye hem liste hem dosyalar kalıcı yerde (önbellek değil) tutulur, sonra tekrar denenir.

const STORAGE_KEY = 'patika.pendingPhotos.v1';

export type PendingPhoto = {
  id: string;
  uri: string; // telefondaki küçültülmüş JPEG
  latitude: number | null; // çekildiği andaki GPS konumu
  longitude: number | null;
  takenAt: string;
  trailId: string | null; // null = sürmekte olan (henüz kaydedilmemiş) yürüyüşün fotoğrafı
};

let items: PendingPhoto[] = [];
let loaded: Promise<void> | null = null;
let uploading: Promise<UploadResult> | null = null;
const listeners = new Set<() => void>();

function set(next: PendingPhoto[]) {
  items = next;
  listeners.forEach((l) => l());
  AsyncStorage.setItem(STORAGE_KEY, JSON.stringify(next)).catch((e) => console.warn('Fotoğraf kuyruğu saklanamadı', e));
}

function ensureLoaded() {
  loaded ??= AsyncStorage.getItem(STORAGE_KEY)
    .then((raw) => {
      if (raw) {
        items = JSON.parse(raw) as PendingPhoto[];
        listeners.forEach((l) => l());
      }
    })
    .catch((e) => console.warn('Fotoğraf kuyruğu okunamadı', e));
  return loaded;
}

function folder() {
  const dir = new Directory(Paths.document, 'pending-photos');
  dir.create({ idempotent: true, intermediates: true });
  return dir;
}

function deleteFile(uri: string) {
  try {
    const file = new File(uri);
    if (file.exists) file.delete();
  } catch (e) {
    console.warn('Fotoğraf dosyası silinemedi', e);
  }
}

/** Kameradan gelen fotoğrafı küçültüp kalıcı klasöre taşır ve o anki konumla sıraya ekler. */
async function enqueue(asset: ImagePicker.ImagePickerAsset) {
  await ensureLoaded();
  const file = new File(await shrink(asset));
  await file.move(folder()); // önbellek telefonda yer azalınca silinebilir

  // Kaydın son noktası = şu an bulunduğumuz yer (dururken yeni nokta eklenmiyor, yani yine doğru).
  // Hiç nokta yoksa konumsuz gönderiyoruz: sunucu yeri çekilme saatinden bulur.
  const points = recording.getState().points;
  const last = points[points.length - 1];
  set([
    ...items,
    {
      id: `${Date.now()}-${Math.random().toString(36).slice(2, 8)}`,
      uri: file.uri,
      latitude: last?.latitude ?? null,
      longitude: last?.longitude ?? null,
      takenAt: new Date().toISOString(),
      trailId: null,
    },
  ]);
}

export type UploadResult = { uploaded: number; failed: number; dropped: number };

/**
 * Hata kalıcı mı? Sunucu fotoğrafı reddettiyse (bozuk, sınır doldu) ya da rota silinmişse tekrar
 * denemenin anlamı yok. İnternet yoksa, oturum kapandıysa ya da sunucu hata verdiyse sonra yine denenir.
 */
function isPermanent(e: unknown) {
  return e instanceof ApiError && e.status !== null && [400, 403, 404, 413].includes(e.status);
}

async function uploadAll(): Promise<UploadResult> {
  await ensureLoaded();
  const result: UploadResult = { uploaded: 0, failed: 0, dropped: 0 };

  for (const item of items.filter((p) => p.trailId !== null)) {
    const trailId = item.trailId!;
    try {
      const info =
        item.latitude != null && item.longitude != null
          ? { latitude: item.latitude, longitude: item.longitude, takenAt: item.takenAt }
          : { takenAt: item.takenAt };
      photoStore.added(trailId, await api.uploadTrailPhoto(trailId, item.uri, info));
      result.uploaded++;
    } catch (e) {
      if (!isPermanent(e)) {
        result.failed++;
        continue;
      }
      result.dropped++;
    }
    // Yüklendi ya da hiç yüklenemeyecek: dosyayı ve kaydı sil.
    deleteFile(item.uri);
    set(items.filter((p) => p.id !== item.id));
  }
  return result;
}

export const pendingPhotos = {
  ensureLoaded,

  getAll: () => items,

  subscribe(listener: () => void) {
    listeners.add(listener);
    return () => listeners.delete(listener);
  },

  /**
   * Kamerayı açar, çekilen fotoğrafı sıraya ekler. Vazgeçilirse false.
   * İzin verilmezse anlaşılır mesajlı hata fırlatır.
   */
  async capture(): Promise<boolean> {
    const permission = await ImagePicker.requestCameraPermissionsAsync();
    if (!permission.granted) {
      throw new Error('Kamera izni verilmedi. Telefonun ayarlarından Patika için kamera iznini açabilirsin.');
    }
    const result = await ImagePicker.launchCameraAsync({ mediaTypes: ['images'], quality: 1 });
    if (result.canceled || result.assets.length === 0) return false;
    await enqueue(result.assets[0]);
    return true;
  },

  /**
   * Android, kamera açıkken yer açmak için uygulamayı kapatmış olabilir. Açılınca kameranın
   * sonucunu buradan alıp sıraya ekliyoruz; yoksa çekilen fotoğraf kaybolurdu.
   */
  async recoverInterruptedCapture() {
    const result = await ImagePicker.getPendingResultAsync();
    if (result && 'assets' in result && !result.canceled && result.assets[0]) await enqueue(result.assets[0]);
  },

  /** Yürüyüş kaydedildi: bekleyen fotoğrafları o rotaya bağla. */
  async assignToTrail(trailId: string) {
    await ensureLoaded();
    set(items.map((p) => (p.trailId === null ? { ...p, trailId } : p)));
  },

  /** Yürüyüş silindi: onun fotoğrafları da gider. */
  async discardUnassigned() {
    await ensureLoaded();
    items.filter((p) => p.trailId === null).forEach((p) => deleteFile(p.uri));
    set(items.filter((p) => p.trailId !== null));
  },

  /** Rotası belli fotoğrafları sırayla yükler. Aynı anda iki kez çağrılırsa ikincisi ilkini bekler. */
  upload(): Promise<UploadResult> {
    uploading ??= uploadAll().finally(() => {
      uploading = null;
    });
    return uploading;
  },
};

/** Sürmekte olan yürüyüşte çekilmiş, henüz yüklenmemiş fotoğraf sayısı. */
export function usePendingPhotoCount() {
  return useSyncExternalStore(pendingPhotos.subscribe, () => items.filter((p) => p.trailId === null).length);
}
