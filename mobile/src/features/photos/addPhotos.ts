import { ImageManipulator, SaveFormat } from 'expo-image-manipulator';
import * as ImagePicker from 'expo-image-picker';

import { api, type PhotoInfo } from '@/lib/api';

import { photoStore } from './store';

/** Bir seferde seçilebilecek fotoğraf sayısı (sunucu bir rotaya en fazla 30 kabul ediyor). */
const MAX_SELECTION = 10;

/**
 * Yüklemeden önce telefonda küçültüyoruz: 12 MP'lik 5 MB'lık fotoğraf ~2048 px'te ~500 KB olur.
 * Dağda zayıf mobil internette fark büyük. Sunucu yine de kendisi 1600 px'e küçültüp yeniden kaydeder.
 */
const UPLOAD_MAX_EDGE = 2048;

export type AddPhotosResult = { added: number; withoutLocation: number; errors: string[] };

/**
 * Galeriden fotoğraf seçtirir ve sırayla rotaya yükler. Vazgeçilirse null.
 * onProgress(yüklenen, toplam): kartta "2/5" göstermek için.
 */
export async function pickAndAddPhotos(
  trailId: string,
  onProgress: (done: number, total: number) => void,
): Promise<AddPhotosResult | null> {
  const picked = await ImagePicker.launchImageLibraryAsync({
    mediaTypes: ['images'],
    allowsMultipleSelection: true,
    selectionLimit: MAX_SELECTION,
    exif: true, // konum ve çekilme anı buradan
    quality: 1, // sıkıştırmayı aşağıda kendimiz yapıyoruz
  });
  if (picked.canceled || picked.assets.length === 0) return null;

  const result: AddPhotosResult = { added: 0, withoutLocation: 0, errors: [] };
  const total = picked.assets.length;
  let processed = 0;
  onProgress(0, total);

  // Sırayla (aynı anda değil): zayıf bağlantıda 10 yükleme birbirini zaman aşımına düşürmesin.
  for (const asset of picked.assets) {
    try {
      const info = readExif(asset.exif);
      const uri = await shrink(asset);
      const photo = await api.uploadTrailPhoto(trailId, uri, info);
      photoStore.added(trailId, photo);
      result.added++;
      if (photo.latitude == null) result.withoutLocation++;
    } catch (e) {
      const message = e instanceof Error ? e.message : String(e);
      if (!result.errors.includes(message)) result.errors.push(message);
    }
    onProgress(++processed, total);
  }
  return result;
}

/** En uzun kenarı UPLOAD_MAX_EDGE olan JPEG. Fotoğraf dik çevrilmiş olarak kaydedilir. */
export async function shrink(asset: ImagePicker.ImagePickerAsset): Promise<string> {
  const context = ImageManipulator.manipulate(asset.uri);
  if (Math.max(asset.width, asset.height) > UPLOAD_MAX_EDGE) {
    context.resize(asset.width >= asset.height ? { width: UPLOAD_MAX_EDGE } : { height: UPLOAD_MAX_EDGE });
  }
  const image = await context.renderAsync();
  try {
    const saved = await image.saveAsync({ compress: 0.85, format: SaveFormat.JPEG });
    return saved.uri;
  } finally {
    image.release();
    context.release();
  }
}

/**
 * Fotoğrafın EXIF bilgisinden konum ve çekilme anı. Android'de konum işaretli ondalık sayı gelir
 * (güney/batı eksi). Telefon konumu fotoğraflara yazmıyorsa ya da galeri gizliyorsa boş kalır.
 */
export function readExif(exif: Record<string, unknown> | null | undefined): PhotoInfo {
  if (!exif) return {};
  const info: PhotoInfo = {};

  const lat = toNumber(exif.GPSLatitude);
  const lon = toNumber(exif.GPSLongitude);
  if (lat != null && lon != null && !(lat === 0 && lon === 0)) {
    info.latitude = lat > 0 && exif.GPSLatitudeRef === 'S' ? -lat : lat;
    info.longitude = lon > 0 && exif.GPSLongitudeRef === 'W' ? -lon : lon;
  }

  const takenAt = parseExifDate(exif.DateTimeOriginal ?? exif.DateTime, exif.OffsetTimeOriginal);
  if (takenAt) info.takenAt = takenAt;
  return info;
}

function toNumber(value: unknown): number | null {
  const n = typeof value === 'string' ? Number(value) : value;
  return typeof n === 'number' && Number.isFinite(n) ? n : null;
}

/**
 * EXIF tarihi "2026:07:20 08:15:32" biçiminde ve saat dilimi yok: fotoğraf telefonun saatiyle çekilmiş
 * sayılır. Saat dilimi (OffsetTimeOriginal, ör. "+03:00") yazılmışsa o kullanılır.
 */
export function parseExifDate(value: unknown, offset: unknown): string | null {
  const m = typeof value === 'string' ? /^(\d{4}):(\d{2}):(\d{2}) (\d{2}):(\d{2}):(\d{2})/.exec(value) : null;
  if (!m) return null;
  const [, y, mo, d, h, mi, s] = m;

  if (typeof offset === 'string' && /^[+-]\d{2}:\d{2}$/.test(offset)) {
    return `${y}-${mo}-${d}T${h}:${mi}:${s}${offset}`;
  }
  const local = new Date(Number(y), Number(mo) - 1, Number(d), Number(h), Number(mi), Number(s));
  return Number.isNaN(local.getTime()) ? null : local.toISOString();
}
