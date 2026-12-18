import { forwardRef, type ReactNode } from 'react';
import { StyleSheet, Text, View } from 'react-native';
import MapView, { UrlTile, type MapStyleElement, type Region } from 'react-native-maps';

import { colors } from '@/lib/theme';

// Harita kareleri (tile): OpenTopoMap. OpenStreetMap verisinden üretilir; eş yükselti
// eğrileri ve patikalar gösterdiği için yürüyüşe çok uygun. Ücretsiz, API anahtarı yok.
//
// Neden tile.openstreetmap.org değil? OSM'nin gönüllü sunucuları, kendini tanıtmayan
// Android isteklerini engelliyor ve haritada "403 Access blocked" kareleri gösteriyor.
// react-native-maps istek kimliğini (User-Agent) değiştirmeye izin vermiyor.
//
// Kullanım koşulu: haritada kaynak yazısı görünmeli (aşağıda var).
// Yayına çıkarken MapTiler gibi anahtarlı bir sağlayıcıya geçmeliyiz; bu sunucular
// gönüllülerce işletiliyor ve yoğun kullanım için değil.
const TILE_URL = 'https://tile.opentopomap.org/{z}/{x}/{y}.png';
const TILE_MAX_ZOOM = 17; // OpenTopoMap 17'den yakın kare üretmiyor; ötesini büyüterek gösteriyoruz.

// Haritanın kendisi Google Maps; biz üstüne OpenTopoMap karelerini seriyoruz. Google'ın yer adları
// ve yol tabelaları karelerin ÜSTÜNDE çizildiği için aynı köy adı iki kez görünüyordu.
// mapType="none" bunu çözmedi (yeni harita motorunda yazılar kalıyor, stil de uygulanmıyor).
// Çözüm: normal Google haritası + her şeyi görünmez yapan stil. Geriye sadece bizim kareler kalır.
const HIDE_GOOGLE_MAP: MapStyleElement[] = [{ stylers: [{ visibility: 'off' }] }];

type Props = {
  initialRegion: Region;
  showsUserLocation?: boolean;
  onRegionChangeComplete?: (region: Region) => void;
  onPress?: () => void;
  /** Kullanıcı haritayı parmağıyla kaydırdı (ör. konumu takip etmeyi bırakmak için). */
  onPanDrag?: () => void;
  children?: ReactNode;
};

export const OsmMap = forwardRef<MapView, Props>(function OsmMap(
  { initialRegion, showsUserLocation = true, onRegionChangeComplete, onPress, onPanDrag, children },
  ref,
) {
  return (
    <View style={StyleSheet.absoluteFill}>
      <MapView
        ref={ref}
        style={StyleSheet.absoluteFill}
        initialRegion={initialRegion}
        mapType="standard"
        customMapStyle={HIDE_GOOGLE_MAP}
        showsBuildings={false}
        showsIndoors={false}
        showsUserLocation={showsUserLocation}
        showsMyLocationButton
        rotateEnabled={false}
        toolbarEnabled={false}
        onRegionChangeComplete={onRegionChangeComplete}
        onPress={onPress}
        onPanDrag={onPanDrag}
      >
        <UrlTile
          urlTemplate={TILE_URL}
          maximumNativeZ={TILE_MAX_ZOOM}
          maximumZ={19}
          shouldReplaceMapContent
        />
        {children}
      </MapView>

      {/* Kaynak yazısı her zaman görünmeli (lisans koşulu): ekranlar alttaki kartlarını
          bunun üstünde tutar (MAP_ATTRIBUTION_HEIGHT). */}
      <View style={styles.attribution} pointerEvents="none">
        <Text style={styles.attributionText} numberOfLines={1}>
          © OpenStreetMap · SRTM · OpenTopoMap (CC-BY-SA)
        </Text>
      </View>
    </View>
  );
});

/** Alttaki kartlar haritanın altından en az bu kadar yukarıda durmalı ki kaynak yazısı görünsün. */
export const MAP_ATTRIBUTION_HEIGHT = 24;

const styles = StyleSheet.create({
  // Sağda: sol alttaki Google logosu da görünür kalmalı (Google'ın kullanım koşulu).
  attribution: { position: 'absolute', right: 4, bottom: 4 },
  attributionText: {
    fontSize: 10,
    color: colors.muted,
    backgroundColor: 'rgba(255,255,255,0.8)',
    paddingHorizontal: 6,
    paddingVertical: 2,
    borderRadius: 4,
    overflow: 'hidden', // Android'de köşe yuvarlaması metinde ancak böyle görünür
  },
});
