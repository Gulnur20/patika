# Patika 🥾

[![CI](https://github.com/Gulnur20/patika/actions/workflows/ci.yml/badge.svg)](https://github.com/Gulnur20/patika/actions/workflows/ci.yml)

Yürüyüş rotalarını kaydeden, haritada gösteren ve **konuma göre yakındaki rotaları bulan** bir Android uygulaması.

- **Kaydet:** “Başlat”a bas, yürü, “Bitir”e bas. Uygulama yolu GPS ile kaydeder; mesafeyi, yokuşu ve süreyi hesaplar.
- **Gör:** Rota, eş yükselti eğrili bir topografik haritada çizgi olarak görünür.
- **Keşfet:** “Bana 10 km yakın, 3–7 km uzunlukta, kolay rotalar” gibi aramalar yapılır.

## Teknolojiler

| Katman | Teknoloji |
|---|---|
| Mobil | React Native (Expo SDK 58), TypeScript, Expo Router, react-native-maps, expo-location |
| API | ASP.NET Core (.NET 10, Minimal API), Clean Architecture |
| Veritabanı | PostgreSQL 16 + **PostGIS 3.4**, EF Core 10 + NetTopologySuite |
| Kimlik doğrulama | JWT (HS256), PBKDF2 şifre özeti, istek sınırı (rate limiting); mobilde token `expo-secure-store` ile şifreli depoda |
| Test | xUnit, WebApplicationFactory + Testcontainers (Docker'da geçici PostGIS) |
| Altyapı | Docker (çok aşamalı imaj), Docker Compose, GitHub Actions (her push'ta test + lint + imaj) |
| Harita | OpenTopoMap (OpenStreetMap verisi) |

## Öne çıkanlar

**Konuma göre arama (PostGIS):** Rotaların başlangıç noktaları `geography` tipinde tutuluyor ve **GiST indeksi** ile aranıyor. Sorgu `ST_DWithin` ile yarıçap içindekileri bulup `ST_Distance` ile en yakından uzağa sıralıyor. 100.000 rotalık test verisinde:

| | Sorgu süresi |
|---|---|
| GiST indeksiyle | **~10 ms** |
| İndekssiz (tam tablo taraması) | ~415 ms |

**Sunucu tarafında rota analizi:** Telefondan gelen GPS noktalarından
- mesafe **Haversine** formülüyle,
- yokuş GPS titremesini (3 m altı) yok sayan bir eşik algoritmasıyla,
- tahmini süre **Naismith kuralıyla** (5 km/sa + her 100 m tırmanışa 10 dk)

hesaplanıyor ve zorluk otomatik öneriliyor. Hepsi birim testleriyle kapsanıyor.

**Güvenli giriş:** Şifreler asla düz metin saklanmıyor (ASP.NET Core Identity'nin PBKDF2 özetleyicisi, rastgele tuz). Giriş başarılı olunca 30 gün geçerli, imzalı bir JWT veriliyor; rota kaydetmek ve "benim rotalarım" giriş istiyor, haritada keşif herkese açık. Gizli rotalar sahibi dışında kimseye görünmüyor (yabancıya 404). Kayıt/girişte IP başına dakikada 10 deneme sınırı var. Kullanıcı adı ve e-posta büyük/küçük harf duyarsız benzersiz. Bunların hepsi gerçek bir PostGIS'e karşı çalışan entegrasyon testleriyle doğrulanıyor.

**Gerçek rotalarla başlangıç (OpenStreetMap):** Uygulamayı ilk açan kişi boş bir harita görmesin diye OSM'deki yürüyüş rotaları Overpass API ile içe aktarılıyor. Gerçek OSM verisi dağınık olduğu için:
- rota parçaları karışık sırada/yönde olsa da uç uca zincirleniyor, 500 m'ye kadar boşluklar köprüleniyor,
- Türkiye'deki rotaların çoğu çok günlük parkur olduğundan, 20 km'den uzunlar ~10 km'lik **günlük etaplara** bölünüyor; her etap kendi başlangıç noktasıyla "yakınımdaki rotalar"da çıkıyor,
- zorluk OSM'nin `sac_scale` etiketinden, yoksa mesafeden belirleniyor; OSM'de irtifa olmadığı için yokuş "bilinmiyor" olarak gösteriliyor,
- aynı rota ikinci kez aktarılmıyor; Overpass yoğunsa üstel bekleyerek yeniden deneniyor.

Örnek: Muğla çevresindeki 3 OSM rotası (Karia Yolu'nun 107 ve 250 km'lik bölümleri dahil) → 37 rota.

**Saat dilimine duyarlı istatistikler:** "Bu ay 12,4 km yürüdün" ve son 6 ayın grafiği, ay sınırı kullanıcının kendi saatine göre hesaplanıyor (İstanbul'da 1 Aralık 00:30'daki yürüyüş, UTC'de hâlâ Kasım olsa da Aralık'a sayılır). Toplamlar veritabanında tek bir `COUNT/SUM` sorgusuyla hesaplanıyor; rotaların çizgileri hiç okunmuyor.

**Arka planda kayıt:** Uygulama, ekran kapalıyken de kayda devam edebilmek için Android ön plan servisi (bildirimli) kullanıyor. Kayıt her noktada telefona da yazıldığı için uygulama kapansa bile yürüyüş kaybolmuyor.

## Proje yapısı

```
backend/
  src/
    Patika.Domain/          Varlıklar: User, Trail (rota)
    Patika.Application/     İş kuralları: hesaplamalar, doğrulama, servisler
    Patika.Infrastructure/  EF Core + PostGIS, repository'ler, migration'lar
    Patika.Api/             HTTP uç noktaları
  tests/
    Patika.Application.Tests/   Birim testleri
    Patika.Infrastructure.Tests/ Overpass okuma, yeniden deneme
    Patika.Api.Tests/           Entegrasyon testleri (HTTP + gerçek veritabanı)
mobile/
  src/app/                  Ekranlar: (tabs)/ Keşfet, Kaydet, Geçmiş · login (giriş/kayıt)
  src/features/auth/        Oturum: token saklama, giriş/çıkış
  src/features/history/     Geçmiş: istatistikler, sayfalı rota listesi
  src/features/recording/   GPS kaydı, arka plan görevi, canlı hesaplar
  src/components/           Harita vb.
```

## API

| Metot | Adres | Açıklama |
|---|---|---|
| `GET` | `/health` | API ve veritabanı durumu |
| `POST` | `/api/auth/register` | Kayıt ol, token al |
| `POST` | `/api/auth/login` | Kullanıcı adı ya da e-postayla giriş |
| `GET` | `/api/auth/me` 🔒 | Giriş yapan kullanıcı |
| `POST` | `/api/trails` 🔒 | GPS noktalarından yeni rota oluştur |
| `GET` | `/api/trails` | Herkese açık rotalar (sayfalı) |
| `GET` | `/api/trails/mine` 🔒 | Kullanıcının rotaları (gizliler dahil) |
| `GET` | `/api/trails/mine/stats?tz=Europe/Istanbul` 🔒 | Bu ay, son 6 ay, tüm zamanlar, en uzun yürüyüş |
| `GET` | `/api/trails/{id}` | Rota detayı |
| `DELETE` | `/api/trails/{id}` 🔒 | Kendi rotanı sil (başkasınınsa 404) |
| `GET` | `/api/trails/{id}/path` | Rotanın yolu (GeoJSON) |
| `GET` | `/api/trails/nearby?lat=&lon=&radiusKm=&minLengthKm=&maxLengthKm=&difficulty=` | Yakındaki rotalar |

🔒 = `Authorization: Bearer <token>` başlığı gerekir. Örnek istekler: [`backend/src/Patika.Api/Patika.Api.http`](backend/src/Patika.Api/Patika.Api.http)

## Çalıştırma

### En kısa yol: Docker ile (veritabanı + API)

Sadece Docker Desktop gerekir; .NET kurmaya gerek yok.

```powershell
copy .env.example .env                       # içindeki şifre ve JWT anahtarını değiştir
docker compose up -d --build                 # http://localhost:5083/health
docker compose run --rm api import-osm 36.9,28.0,37.4,28.7   # haritayı gerçek rotalarla doldur
```

API imajı çok aşamalı derleniyor (SDK ile derle → sadece çalışma zamanı içeren küçük imaj), root olmayan kullanıcıyla çalışıyor, veritabanı dışarıya port açmıyor ve şifreler sadece `.env`'den okunuyor (eksikse compose başlamıyor).

### Geliştirme ortamı

**Gerekenler:** .NET 10 SDK, Node.js 22+, Docker Desktop, telefonda Expo Go

```powershell
# 1) Veritabanı
docker run --name patika-db -e POSTGRES_USER=patika -e POSTGRES_PASSWORD=patika123 -e POSTGRES_DB=patikadb -p 5432:5432 -d postgis/postgis:16-3.4

# 2) API (ilk çalıştırmada tabloları kendisi oluşturur)
cd backend
dotnet run --project src/Patika.Api        # http://localhost:5083/health

# 3) Haritayı gerçek rotalarla doldur (OpenStreetMap; alan: güney,batı,kuzey,doğu)
dotnet run --project src/Patika.Api -- import-osm 36.9,28.0,37.4,28.7
#    Overpass yoğunsa overpass-turbo.eu'dan indirilen JSON ile:
#    dotnet run --project src/Patika.Api -- import-osm --file overpass.json

# 4) Testler (entegrasyon testleri için Docker açık olmalı)
dotnet test

# 5) Mobil uygulama
cd ../mobile
npm install
npx expo start                              # QR kodu Expo Go ile okut
```

> Gerçek sunucuda JWT imza anahtarı `Jwt__SigningKey` ortam değişkeniyle verilmeli (en az 32 karakter); verilmezse API açılmaz. Geliştirme anahtarı sadece `appsettings.Development.json`'da.
>
> Expo Go'da kayıt sadece uygulama açıkken çalışır. Ekran kapalıyken kayıt için uygulamanın kendi kurulumu (development build) gerekir.

---

Harita verisi © [OpenStreetMap](https://www.openstreetmap.org/copyright) katkıcıları · Harita görünümü © [OpenTopoMap](https://opentopomap.org) (CC-BY-SA)
