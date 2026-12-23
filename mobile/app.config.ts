import type { ConfigContext, ExpoConfig } from 'expo/config';

// app.json'daki ayarlara, gizli ya da ortama göre değişen değerleri ekler.
// Expo Go'da (geliştirme) ikisi de gerekmez; EAS ile derlenirken zorunlu (Google anahtarı sadece Android'de).
//
//   EXPO_PUBLIC_API_URL  → yayındaki API, ör. https://patika-api.onrender.com
//   GOOGLE_MAPS_API_KEY  → Android'de harita kütüphanesi anahtarsız açılmaz (uygulama çöker).
//                          iPhone'da harita Apple Haritalar: anahtar gerekmez.
//                          Biz Google haritasını değil OpenTopoMap karelerini gösteriyoruz
//                          ama haritanın kendisi yine Google Maps SDK'sı.
//
// İsteğe bağlı (telefona anlık bildirim için, bkz. docs/yayin.md):
//   EAS_PROJECT_ID        → "eas init"in verdiği proje kimliği; Expo push adresi bununla alınır.
//   GOOGLE_SERVICES_JSON  → Firebase'in google-services.json dosyası (EAS'ta "file" türü değişken).
//   İkisi yoksa uygulama çalışır, bildirimler sadece uygulamanın içindeki bildirim kutusunda görünür.
export default ({ config }: ConfigContext): ExpoConfig => {
  const isEasBuild = process.env.EAS_BUILD === 'true';
  const platform = process.env.EAS_BUILD_PLATFORM; // 'android' | 'ios'
  const apiUrl = process.env.EXPO_PUBLIC_API_URL;
  const mapsKey = process.env.GOOGLE_MAPS_API_KEY;
  const easProjectId = process.env.EAS_PROJECT_ID;
  const googleServicesFile = process.env.GOOGLE_SERVICES_JSON;

  if (isEasBuild) {
    const missing = [
      !apiUrl && 'EXPO_PUBLIC_API_URL',
      platform !== 'ios' && !mapsKey && 'GOOGLE_MAPS_API_KEY',
    ].filter(Boolean);
    if (missing.length) {
      throw new Error(`Derleme için EAS ortam değişkeni eksik: ${missing.join(', ')} (bkz. docs/yayin.md)`);
    }
    // Android ve iPhone, yayın sürümünde şifresiz http bağlantısını engeller: adres https olmalı.
    if (!apiUrl!.startsWith('https://')) {
      throw new Error(`EXPO_PUBLIC_API_URL https ile başlamalı: ${apiUrl}`);
    }
  }

  return {
    ...config,
    name: config.name ?? 'Patika',
    slug: config.slug ?? 'patika',
    android: {
      ...config.android,
      ...(googleServicesFile ? { googleServicesFile } : {}),
    },
    extra: {
      ...config.extra,
      ...(easProjectId ? { eas: { projectId: easProjectId } } : {}),
    },
    plugins: [
      ...(config.plugins ?? []),
      ['react-native-maps', { androidGoogleMapsApiKey: mapsKey }],
    ],
  };
};
