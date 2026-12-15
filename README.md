# Patika 🥾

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
| Test | xUnit |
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
    Patika.Application.Tests/
mobile/
  src/app/                  Ekranlar (Keşfet, Kaydet, Geçmiş)
  src/features/recording/   GPS kaydı, arka plan görevi, canlı hesaplar
  src/components/           Harita vb.
```

## API

| Metot | Adres | Açıklama |
|---|---|---|
| `GET` | `/health` | API ve veritabanı durumu |
| `POST` | `/api/trails` | GPS noktalarından yeni rota oluştur |
| `GET` | `/api/trails` | Herkese açık rotalar (sayfalı) |
| `GET` | `/api/trails/mine` | Kullanıcının rotaları |
| `GET` | `/api/trails/{id}` | Rota detayı |
| `GET` | `/api/trails/{id}/path` | Rotanın yolu (GeoJSON) |
| `GET` | `/api/trails/nearby?lat=&lon=&radiusKm=&minLengthKm=&maxLengthKm=&difficulty=` | Yakındaki rotalar |

Örnek istekler: [`backend/src/Patika.Api/Patika.Api.http`](backend/src/Patika.Api/Patika.Api.http)

## Çalıştırma

**Gerekenler:** .NET 10 SDK, Node.js 20+, Docker Desktop, telefonda Expo Go

```powershell
# 1) Veritabanı
docker run --name patika-db -e POSTGRES_USER=patika -e POSTGRES_PASSWORD=patika123 -e POSTGRES_DB=patikadb -p 5432:5432 -d postgis/postgis:16-3.4

# 2) API (ilk çalıştırmada tabloları kendisi oluşturur)
cd backend
dotnet run --project src/Patika.Api        # http://localhost:5083/health

# 3) Testler
dotnet test

# 4) Mobil uygulama
cd ../mobile
npm install
npx expo start                              # QR kodu Expo Go ile okut
```

> Expo Go'da kayıt sadece uygulama açıkken çalışır. Ekran kapalıyken kayıt için uygulamanın kendi kurulumu (development build) gerekir.

## Yol haritası

- [x] Rota kaydetme API'si ve mesafe/yokuş/süre hesabı
- [x] Rota listeleme, GeoJSON çıktısı
- [x] Yakındaki rotalar araması (PostGIS)
- [x] Mobil uygulama: harita ve canlı GPS kaydı
- [ ] Uygulamayı API'ye bağlama
- [ ] Kayıt ve giriş (JWT)
- [ ] Geçmiş yürüyüşler ve istatistikler
- [ ] OpenStreetMap'ten hazır patikaların aktarılması
- [ ] Fotoğraf, yorum ve “Bu rotayı yürü”
- [ ] Yayına alma

---

Harita verisi © [OpenStreetMap](https://www.openstreetmap.org/copyright) katkıcıları · Harita görünümü © [OpenTopoMap](https://opentopomap.org) (CC-BY-SA)
