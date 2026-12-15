import { forwardRef, type ReactNode } from 'react';
import { Platform, StyleSheet, Text, View } from 'react-native';
import MapView, { UrlTile, type Region } from 'react-native-maps';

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

type Props = {
  initialRegion: Region;
  showsUserLocation?: boolean;
  onRegionChangeComplete?: (region: Region) => void;
  onPress?: () => void;
  children?: ReactNode;
};

export const OsmMap = forwardRef<MapView, Props>(function OsmMap(
  { initialRegion, showsUserLocation = true, onRegionChangeComplete, onPress, children },
  ref,
) {
  return (
    <View style={StyleSheet.absoluteFill}>
      <MapView
        ref={ref}
        style={StyleSheet.absoluteFill}
        initialRegion={initialRegion}
        // Android'de alttaki Google haritasını kapatıp sadece OSM karelerini gösteriyoruz.
        mapType={Platform.OS === 'android' ? 'none' : 'standard'}
        showsUserLocation={showsUserLocation}
        showsMyLocationButton
        rotateEnabled={false}
        toolbarEnabled={false}
        onRegionChangeComplete={onRegionChangeComplete}
        onPress={onPress}
      >
        <UrlTile
          urlTemplate={TILE_URL}
          maximumNativeZ={TILE_MAX_ZOOM}
          maximumZ={19}
          shouldReplaceMapContent
        />
        {children}
      </MapView>

      <View style={styles.attribution} pointerEvents="none">
        <Text style={styles.attributionText}>
          Harita verisi © OpenStreetMap katkıcıları, SRTM · Görünüm © OpenTopoMap (CC-BY-SA)
        </Text>
      </View>
    </View>
  );
});

const styles = StyleSheet.create({
  attribution: {
    position: 'absolute',
    right: 4,
    bottom: 4,
    backgroundColor: 'rgba(255,255,255,0.8)',
    paddingHorizontal: 6,
    paddingVertical: 2,
    borderRadius: 4,
  },
  attributionText: { fontSize: 10, color: colors.muted },
});
