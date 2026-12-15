import { forwardRef, type ReactNode } from 'react';
import { Platform, StyleSheet, Text, View } from 'react-native';
import MapView, { UrlTile, type Region } from 'react-native-maps';

import { colors } from '@/lib/theme';

// OpenStreetMap harita kareleri (tile). Ücretsiz, API anahtarı gerektirmez.
// Kullanım koşulu: haritada "© OpenStreetMap" yazısı görünmeli (aşağıda var).
// Not: Yayına çıkarken çok kullanıcı olursa MapTiler gibi bir tile sağlayıcıya geçmeliyiz;
// OSM'nin kendi sunucuları yoğun ticari kullanım için değil.
const OSM_TILES = 'https://tile.openstreetmap.org/{z}/{x}/{y}.png';

type Props = {
  initialRegion: Region;
  showsUserLocation?: boolean;
  children?: ReactNode;
};

export const OsmMap = forwardRef<MapView, Props>(function OsmMap(
  { initialRegion, showsUserLocation = true, children },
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
      >
        <UrlTile urlTemplate={OSM_TILES} maximumZ={19} shouldReplaceMapContent />
        {children}
      </MapView>

      <View style={styles.attribution} pointerEvents="none">
        <Text style={styles.attributionText}>© OpenStreetMap katkıcıları</Text>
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
