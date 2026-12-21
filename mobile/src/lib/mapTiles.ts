// Harita kareleri (tile): OpenTopoMap. OpenStreetMap verisinden üretilir; eş yükselti
// eğrileri ve patikalar gösterdiği için yürüyüşe çok uygun. Ücretsiz, API anahtarı yok.
//
// Neden tile.openstreetmap.org değil? OSM'nin gönüllü sunucuları, kendini tanıtmayan
// Android isteklerini engelliyor ve haritada "403 Access blocked" kareleri gösteriyor.
// react-native-maps istek kimliğini (User-Agent) değiştirmeye izin vermiyor.
//
// Yayına çıkarken MapTiler gibi anahtarlı bir sağlayıcıya geçmeliyiz; bu sunucular
// gönüllülerce işletiliyor ve yoğun kullanım için değil. (Çevrimdışı indirme de bu yüzden
// sadece rotanın çevresiyle sınırlı.)
export const TILE_URL = 'https://tile.opentopomap.org/{z}/{x}/{y}.png';

/** OpenTopoMap 17'den yakın kare üretmiyor; ötesini büyüterek gösteriyoruz. */
export const TILE_MAX_ZOOM = 17;

/** Kareleri kendimiz indirirken kendimizi tanıtıyoruz (harita sunucularının kullanım koşulu). */
export const TILE_USER_AGENT = 'Patika/1.0 (Android hiking app)';

export function tileUrl(z: number | string, x: number | string, y: number | string) {
  return TILE_URL.replace('{z}', String(z)).replace('{x}', String(x)).replace('{y}', String(y));
}
