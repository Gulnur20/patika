# Patika 🥾

[![CI](https://github.com/Gulnur20/patika/actions/workflows/ci.yml/badge.svg)](https://github.com/Gulnur20/patika/actions/workflows/ci.yml)

Yürüyüşleri GPS ile kaydeden, topografik haritada gösteren ve **konuma göre yakındaki rotaları bulan** bir Android ve iPhone uygulaması.

Android · iOS · Expo · TypeScript · .NET 10 · PostgreSQL + PostGIS

<p align="center">
  <img src="docs/ekranlar/rota.jpg" width="250" alt="Rota kartı ve yükseklik profili">
  <img src="docs/ekranlar/arama.jpg" width="250" alt="İsimle rota arama">
  <img src="docs/ekranlar/harita.jpg" width="250" alt="Yakındaki rotalar">
</p>

## Teknolojiler

| | |
|---|---|
| Mobil | React Native (Expo), TypeScript, Expo Router, react-native-maps |
| API | ASP.NET Core (.NET 10), Clean Architecture, JWT |
| Veritabanı | PostgreSQL + PostGIS, EF Core |
| Test & altyapı | xUnit, Testcontainers, Docker Compose, GitHub Actions |

## Öne çıkanlar

- **PostGIS ile yakınlık araması:** GiST indeksiyle 100.000 rotada ~10 ms (indekssiz ~415 ms).
- **Harita kümeleme:** Yakın başlangıçlar uzaktan tek "12" balonu; dünyaya sabit, 2'nin kuvvetine yuvarlanan ızgara sayesinde kaydırırken ve hafif yakınlaştırırken kümeler zıplamıyor. Aynı noktadan başlayan etaplar listeden seçiliyor.
- **İsimle arama:** pg_trgm + unaccent; "mugla" → "Muğla", "karya" → "Karia". Trigram GIN indeksiyle 100.000 rotada ~1 ms (indekssiz ~1 sn).
- **Sunucuda rota analizi:** Haversine mesafe, GPS titremesine dayanıklı yokuş hesabı, Naismith süre tahmini, otomatik zorluk.
- **Gerçek rotalarla başlangıç:** OpenStreetMap rotaları içe aktarılıyor; parçalar birleştiriliyor, uzun parkurlar günlük etaplara bölünüyor, irtifa uydu verisinden (SRTM) ekleniyor.
- **Güvenlik:** PBKDF2 şifre özeti, JWT, istek sınırı; gizli rotalar sahibine özel. Token telefonda şifreli depoda.
- **GPX:** Rotalar GPX olarak paylaşılıyor; başka uygulamaların GPX dosyaları güvenli biçimde (XXE korumalı) içe aktarılıyor.
- **Rota fotoğrafları:** Herkes gördüğü rotaya ekleyebiliyor (ekleyen ya da rotanın sahibi silebiliyor). Yürürken çekilen fotoğraf o anki GPS konumuyla sıraya alınıp rota kaydedilince yükleniyor; galeriden eklenenin yeri çekilme saatinden bulunuyor (Android konumu gizliyor). Sunucu SkiaSharp ile dik çeviriyor, küçültüyor ve EXIF'i siliyor.
- **Arka planda kayıt:** Ekran kapalıyken de kayıt sürüyor, uygulama kapansa bile yürüyüş kaybolmuyor.
- **İstatistikler:** Kullanıcının saat dilimine göre aylık özet ve grafik.
- **Kişisel rekor:** Kaydedilen yürüyüş, aynı rotadaki önceki yürüyüşlerle karşılaştırılıyor (başı-sonu 150 m, uzunluk ±%15, iki çizgi birbirine her yerde 100 m'den yakın); "geçen seferden 6 dk hızlısın 🏆".
- **Sana göre süre:** Son 20 yürüyüşte gerçek sürenin Naismith tahminine oranının ortancası; süre tahminleri kişiye göre düzeltiliyor.
- **Isı haritası:** Bütün yürüyüşler yarı saydam çizgilerle tek haritada, sık yürünen yol koyulaşıyor; sunucu çizgileri Douglas-Peucker ile 15.000 noktanın altına sadeleştiriyor.
- **Rota planlama:** Haritaya dokunarak çizilen rota sunucuda ~30 m'de bir sıklaştırılıp yüksekliği uydu verisinden (SRTM) alınıyor; yokuş, süre ve zorluk hesaplanıyor, istatistiklere sayılmıyor. Yükseklik servisi cevap vermezse rota yüksekliksiz kaydediliyor.
- **Rotayı takip et:** Konum rotaya izdüşürülüp kalan mesafe ve süre hesaplanıyor; 50 m sapınca telefon titriyor ve sesli uyarıyor ("rota kuzeyde, 60 metre uzakta"), dışarıda kaldıkça 45 sn'de bir hatırlatıyor, dönünce "rotaya döndün" diyor (iki GPS konumu şartı, döngü rotalarda önceki ilerlemeye göre eşleşme). Hesaplar Node'un yerleşik test aracıyla test ediliyor.
- **Çevrimdışı rota:** Rota ve sadece çizginin 300 m çevresindeki harita kareleri (z12–16) telefona iniyor; harita ve takip internetsiz çalışıyor, ortak kareler rotalar arasında paylaşılıp silerken korunuyor.
- **Hava durumu ve gün batımı:** Open-Meteo sunucu üzerinden, ~1 km'lik karelerle 30 dk önbellekli; "şimdi başlarsan karanlıkta kalırsın" uyarısı rotanın yerel saatiyle.
- **Su ve mola noktaları:** OpenStreetMap'teki çeşme, kamp, barınak, piknik ve manzara noktalarından rotaya 300 m'den yakın olanlar (ST_DWithin) haritada; takipte "sıradaki su 1,2 km sonra". İndirilen rotada internetsiz de var.
- **Rota yorumları:** 1–5 yıldız ve isteğe bağlı not; kullanıcı başına tek yorum (`ON CONFLICT DO UPDATE` + benzersiz indeks + CHECK kısıtı), kendi rotasını puanlayamaz, gizli rotada yorumlar da gizli.
- **Yol durumu:** "Yol kapalı", "çamurlu", "devrilmiş ağaç" gibi uyarılar türüne göre 3–30 gün sonra kendiliğinden kalkıyor; aynı türden tekrar bildirim tazeleniyor (`ON CONFLICT`), konumlu olanlar rotaya 200 m'den yakınsa (ST_DWithin) haritada görünüyor, ciddi olanlar takip ekranında uyarı veriyor.
- **Bildirimler:** Rotana yorum, fotoğraf ya da yol uyarısı gelince, favori rotanda yol kapanınca uygulama içi kutuya düşüyor (sekmede rozet). İzin verilirse telefona da gidiyor: istek bildirimi bellekteki kuyruğa bırakıp dönüyor, arka plan servisi Expo push'a 100'lük gruplarla gönderiyor, silinmiş uygulamaların adreslerini temizliyor. Art arda eklenen fotoğraflar tek bildirimde toplanıyor, yorum düzenlemek tekrar bildirim göndermiyor.
- **E-posta doğrulama ve şifre sıfırlama:** 6 haneli tek kullanımlık kod (sadece SHA-256 özeti saklanıyor, 15 dk, 5 yanlış denemede iptal, sabit süreli karşılaştırma); şifre değişince token sürümü artıp eski oturumlar kapanıyor; cevaplar kimin kayıtlı olduğunu ele vermiyor. E-posta MailKit ile SMTP üzerinden gidiyor.
- **İlk açılış rehberi:** Üç kısa sayfa (keşfet, kaydet, takip et) ve son sayfada görünüm, renk ve dil seçimi; bir kez gösteriliyor, Ayarlar'daki "Tanıtım" ile tekrar açılıyor.
- **Karanlık tema ve renkler:** Sistem / Açık / Koyu ve dört vurgu rengi (yeşil, mavi, turuncu, mor; her biri iki temada da beyaz yazıya yeterli kontrastlı); renkler okunduğu anda temadan geliyor, stiller tema başına bir kez hesaplanıyor (Proxy), tema değişince uygulama yeniden başlamıyor.
- **Türkçe / English:** Telefonun diline göre açılıyor, elle değiştirilebiliyor; metinler tipli sözlüklerde (eksik çeviri derlemede yakalanıyor), sunucu hata mesajlarını `Accept-Language`'a göre veriyor.
- **Kullanıcı profili:** Ada dokununca herkese açık rotalar, son yorumlar ve fotoğraflar; sonradan gizlenen rotadaki yorum ve fotoğraf profilden de düşüyor, e-posta hiç görünmüyor.
- **Favoriler:** Rota kartında ☆ ile kaydediliyor; çift dokunuşa dayanıklı (`ON CONFLICT DO NOTHING`), sonradan gizlenen rota listeden düşüyor.
- **Rota önerileri ("Senin için"):** Son 20 yürüyüşün ortanca uzunluğu ve yokuşundan %15 fazlası hedefleniyor; yakındaki (GiST) açık rotalar uzunluk (oran olarak), yokuş, yakınlık ve yorumlarla (az yorumda etkisi zayıf) puanlanıyor, kendi ve yorum yaptığın rotalar çıkıyor. Konum yoksa son yürüyüşün başladığı yer, geçmiş yoksa yakındaki beğenilen rotalar.
- **Paylaşım kartı:** Yürüyüş, tema renginde kare bir resim olarak paylaşılıyor (rotanın şekli SVG ile, enleme göre düzeltilmiş; ölçüler, tarih); görünüm react-native-view-shot ile 1080 px PNG'ye çevriliyor.
- **Uzun parkurlar:** Likya Yolu, Efeler Yolu gibi yollar etap etap, ilerleme çubuğuyla. Kaydedilen yürüyüş bir etabın en az %80'ini 100 m yakından geçtiyse (PostGIS) etap kendiliğinden işaretleniyor; eskiden yürünenler elle işaretlenebiliyor.
- **Yürüyüş planı:** Rotaya gün ve saat seçiliyor; telefon bir gün önce akşam internetsiz hatırlatıyor, seçilen saat gün batımına sığmıyorsa uyarıyor.
- **Aylık hedef:** "Bu ay 50 km" gibi hedef; ilerleme çubuğu, ayın gününe göre önde/geride bilgisi ve günde kaç km gerektiği.
- **Yıl özeti:** Yılın toplamları, art arda yürünen en uzun gün serisi, en sevilen gün ve ay, yılın en uzun ve en çok tırmanılan yürüyüşü kaydırmalı kartlarda; mesafe ve tırmanış Likya Yolu, maraton, Everest gibi ölçülerle karşılaştırılıyor, son kart resim olarak paylaşılıyor. Gün ve yıl sınırı kullanıcının saat dilimine göre.
- **Rota listeleri:** "Yaz rotaları" gibi listeler; herkese açık olanlar profilde görünüyor. Başkasının gizli rotası listeye eklenemiyor, sonradan gizlenen rota başkalarına sayılmıyor ve gösterilmiyor; liste ya da rota silinince kayıtlar cascade ile gidiyor.

## Çalıştırma

**Docker ile (en kısa yol):**

```powershell
copy .env.example .env          # şifreleri değiştir
docker compose up -d --build    # http://localhost:5083/health
docker compose run --rm api import-osm 36.9,28.0,37.4,28.7   # Muğla çevresindeki rotaları ekle
docker compose run --rm api enrich-elevation                  # rotalara irtifa ekle
docker compose run --rm api import-points                     # su ve mola noktaları (rota geçen kareler)
```

**Geliştirme:** .NET 10, Node.js 22+, Docker ve telefonda Expo Go gerekir.

```powershell
cd backend; dotnet run --project src/Patika.Api   # API (Docker'da patika-db çalışıyor olmalı)
dotnet test                                       # testler
cd ../mobile; npm install; npx expo start         # QR kodu Expo Go ile okut
```

API dokümantasyonu: http://localhost:5083/docs (Scalar, denenebilir; JSON: `/openapi/v1.json`) · API örnekleri: [`Patika.Api.http`](backend/src/Patika.Api/Patika.Api.http) · Yayına alma (Render + Neon + APK): [`docs/yayin.md`](docs/yayin.md)

---

Harita verisi © [OpenStreetMap](https://www.openstreetmap.org/copyright) katkıcıları · Harita görünümü © [OpenTopoMap](https://opentopomap.org) (CC-BY-SA) · Yükseklik: SRTM ([OpenTopoData](https://www.opentopodata.org))
