import { forwardRef, type ReactNode } from 'react';
import { StyleSheet, Text, View } from 'react-native';
import MapView, { UrlTile, type MapPressEvent, type MapStyleElement, type Region } from 'react-native-maps';

import { offlineTileTemplate, useOfflineTrails } from '@/features/offline/store';
import { OFFLINE_MAX_ZOOM, OFFLINE_MIN_ZOOM } from '@/features/offline/tiles';
import { TILE_MAX_ZOOM, TILE_URL } from '@/lib/mapTiles';
import { colors, themed } from '@/lib/theme';

// Kareler OpenTopoMap'ten (bkz. lib/mapTiles.ts). Kullanım koşulu: haritada kaynak yazısı görünmeli (aşağıda var).

// Haritanın kendisi Google Maps; biz üstüne OpenTopoMap karelerini seriyoruz. Google'ın yer adları
// ve yol tabelaları karelerin ÜSTÜNDE çizildiği için aynı köy adı iki kez görünüyordu.
// mapType="none" bunu çözmedi (yeni harita motorunda yazılar kalıyor, stil de uygulanmıyor).
// Çözüm: normal Google haritası + her şeyi görünmez yapan stil. Geriye sadece bizim kareler kalır.
const HIDE_GOOGLE_MAP: MapStyleElement[] = [{ stylers: [{ visibility: 'off' }] }];

type Props = {
  initialRegion: Region;
  showsUserLocation?: boolean;
  onRegionChangeComplete?: (region: Region) => void;
  onPress?: (event: MapPressEvent) => void;
  /** Kullanıcı haritayı parmağıyla kaydırdı (ör. konumu takip etmeyi bırakmak için). */
  onPanDrag?: () => void;
  children?: ReactNode;
};

export const OsmMap = forwardRef<MapView, Props>(function OsmMap(
  { initialRegion, showsUserLocation = true, onRegionChangeComplete, onPress, onPanDrag, children },
  ref,
) {
  const hasOfflineTiles = useOfflineTrails().trails.length > 0;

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
        {/* İndirilmiş rotaların çevresi: telefondaki kareler (file://). İnternet varken üstteki katmanla aynı
            görüntü, yokken sadece bu görünür. Dosyası olmayan kare saydam kalır, alttaki katman görünür.
            Kütüphanenin LocalTile bileşeni yeni mimaride (Fabric) yok; UrlTile file:// adresini de okuyabiliyor.
            16'dan yakını 16'nın büyütülmüşü (indirmeyi küçük tutmak için 17 indirilmiyor). */}
        {hasOfflineTiles && (
          <UrlTile
            urlTemplate={offlineTileTemplate()}
            minimumZ={OFFLINE_MIN_ZOOM}
            maximumNativeZ={OFFLINE_MAX_ZOOM}
            maximumZ={19}
          />
        )}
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

const styles = themed(() => StyleSheet.create({
  // Sağda: sol alttaki Google logosu da görünür kalmalı (Google'ın kullanım koşulu).
  attribution: { position: 'absolute', right: 4, bottom: 4 },
  attributionText: {
    fontSize: 10,
    color: colors.muted,
    backgroundColor: colors.mapLabelBackground,
    paddingHorizontal: 6,
    paddingVertical: 2,
    borderRadius: 4,
    overflow: 'hidden', // Android'de köşe yuvarlaması metinde ancak böyle görünür
  },
}));
