# Yayına alma

API **Render**'da (ücretsiz), veritabanı **Neon**'da (ücretsiz, kalıcı), uygulama **EAS Build** ile APK.
Üç hesap da GitHub ile açılabilir. Google Maps anahtarı için Google Cloud hesabı gerekir.

## 1. Veritabanı (Neon)

1. [neon.tech](https://neon.tech) → yeni proje, bölge **Frankfurt (eu-central-1)**.
2. **Connect** → "Connection pooling" **kapalı** adresi kopyala: `postgresql://...?sslmode=require`.
   (Havuzlu adres arama ayarını taşıyamıyor.)

## 2. API (Render)

1. [render.com](https://render.com) → **New → Blueprint** → bu depoyu seç. Ayarlar [`render.yaml`](../render.yaml)'dan gelir.
2. `ConnectionStrings__Patika` sorulunca Neon adresini yapıştır → **Deploy**.
3. Açılınca `https://patika-api.onrender.com/health` → `"status":"ok"`. Tablolar ilk açılışta kurulur. API dokümantasyonu `https://patika-api.onrender.com/docs` adresinde (kapatmak için `Docs__Enabled=false`).

### E-posta (Brevo, ücretsiz)

Doğrulama ve şifre sıfırlama kodları için. Ayarlanmazsa uygulama çalışır ama e-posta gitmez.

1. [brevo.com](https://www.brevo.com) → hesap aç → **Senders** kısmında gönderen adresini doğrula.
2. **SMTP & API → SMTP** sayfasından sunucu, kullanıcı adı ve SMTP anahtarını al.
3. Render → servis → **Environment**: `Email__SmtpHost=smtp-relay.brevo.com`, `Email__SmtpUserName`, `Email__SmtpPassword`, `Email__FromAddress`.

Geliştirmede SMTP gerekmez: `dotnet run` ile çalışan API kodları terminale yazar.

Rotaları bilgisayardan yükle (Docker, `.env` dosyası hazır olmalı):

```powershell
$neon = "postgresql://..."   # 1. adımdaki adres
docker compose run --rm -e ConnectionStrings__Patika=$neon api import-osm turkiye ege   # bölge bölge: ege, marmara, akdeniz, ic-anadolu, karadeniz, dogu-anadolu, guneydogu (ya da sadece "turkiye": hepsi, ~1 saat)
docker compose run --rm -e ConnectionStrings__Patika=$neon api enrich-elevation --limit 200
docker compose run --rm -e ConnectionStrings__Patika=$neon api import-points   # su ve mola noktaları
```

## 3. Google Maps anahtarı

Harita kareleri OpenTopoMap'ten gelir ama Android'deki harita bileşeni Google Maps SDK'sıdır ve anahtarsız açılmaz.

1. [console.cloud.google.com](https://console.cloud.google.com) → yeni proje → **Maps SDK for Android**'i etkinleştir.
2. **Credentials → API key** oluştur. Mobil harita kullanımı ücretsiz ama Google kart bilgisi ister.
3. Anahtarı kısıtla: Android uygulaması `com.patika.app` + SHA-1 (`npx eas-cli@latest credentials` gösterir).

## 4. APK (EAS Build)

```powershell
cd mobile
npx eas-cli@latest login
npx eas-cli@latest init
npx eas-cli@latest env:create --environment preview --name EXPO_PUBLIC_API_URL --value https://patika-api.onrender.com --visibility plaintext
npx eas-cli@latest env:create --environment preview --name GOOGLE_MAPS_API_KEY --value <anahtar> --visibility sensitive
npx eas-cli@latest build --platform android --profile preview
```

Derleme bitince verilen bağlantıdan APK telefona indirilip kurulur. Değişkenlerden biri eksikse derleme baştan durur.

### Telefon bildirimleri (isteğe bağlı)

Bildirimler her durumda uygulamanın içindeki 🔔 kutusunda görünür. Telefona da gelmesi için (sadece APK'da, Expo Go'da değil):

1. `eas init`in yazdığı proje kimliğini değişken yap: `env:create --name EAS_PROJECT_ID --value <kimlik> --visibility plaintext`.
2. [Firebase](https://console.firebase.google.com) → proje → Android uygulaması ekle (`com.patika.app`) → `google-services.json`'ı indir. EAS'a dosya olarak ekle: `env:create --name GOOGLE_SERVICES_JSON --type file --value ./google-services.json`.
3. Firebase → Proje ayarları → Hizmet hesapları → yeni özel anahtar (JSON). `npx eas-cli@latest credentials` → Android → **FCM V1** → bu dosyayı yükle.
4. APK'yı yeniden derle. Uygulamada 🔔 → **Telefonuma da bildir → Aç**.

**Not:** Ücretsiz sunucu 15 dk boşta kalınca uyur. Uygulama açılışta onu uyandırır; ilk yükleme ~1 dk sürebilir.

## 4b. iPhone (EAS Build, Mac gerekmez)

Derleme Expo'nun bulut sunucusunda yapılır. Gerekenler: **Apple Developer Program** üyeliği (yılda 99 $) ve bir iPhone.
Harita iPhone'da Apple Haritalar: Google anahtarı gerekmez.

```powershell
cd mobile
npx eas-cli@latest env:create --environment production --name EXPO_PUBLIC_API_URL --value https://patika-api.onrender.com --visibility plaintext
npx eas-cli@latest build --platform ios --profile production   # Apple hesabıyla giriş ister, sertifikaları kendisi kurar
npx eas-cli@latest submit --platform ios                        # TestFlight'a yükler
```

iPhone'da **TestFlight** uygulamasından kurulur. App Store'a çıkmak için App Store Connect'te ekran görüntüleri, gizlilik adresi (aşağıda) ve hesap silme yolu (uygulamada Ayarlar → Hesabımı sil) istenir.
Bildirimler için Apple'ın push anahtarını `eas build` sorduğunda oluşturtmak yeterli; ayrıca `EAS_PROJECT_ID` (yukarıda) gerekir.
Geliştirme sırasında iPhone'da **Expo Go** ile de denenebilir: aynı QR, iPhone'un kamerasıyla okutulur.

## 5. Google Play ve App Store için bağlantılar

Play Console'daki formlarda istenen iki adres API'nin kendisinde:

- Gizlilik politikası: `https://patika-api.onrender.com/gizlilik`
- Hesap silme (uygulama olmadan): `https://patika-api.onrender.com/hesap-silme`

Arka planda konum izni istenmeden önce uygulama açıklama gösteriyor (Play'in "prominent disclosure" şartı). Play'in istediği tanıtım videosunda bu ekran görünmeli.
