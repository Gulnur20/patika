import { useEffect, useRef } from 'react';
import { ActivityIndicator, StyleSheet, Text, View } from 'react-native';
import type MapView from 'react-native-maps';
import { useSafeAreaInsets } from 'react-native-safe-area-context';

import { OsmMap } from '@/components/OsmMap';
import { useCurrentLocation } from '@/lib/useCurrentLocation';
import { colors } from '@/lib/theme';

// Konum izni verilmezse haritayı Muğla merkezde açıyoruz.
const MUGLA = { latitude: 37.2153, longitude: 28.3636 };
const ZOOM = { latitudeDelta: 0.08, longitudeDelta: 0.08 }; // ~8-9 km'lik alan

export default function ExploreScreen() {
  const location = useCurrentLocation();
  const mapRef = useRef<MapView>(null);
  const insets = useSafeAreaInsets();

  // Konum bulununca haritayı oraya kaydır.
  useEffect(() => {
    if (location.status === 'ready') {
      mapRef.current?.animateToRegion({ ...location.coords, ...ZOOM }, 600);
    }
  }, [location]);

  return (
    <View style={styles.container}>
      <OsmMap ref={mapRef} initialRegion={{ ...MUGLA, ...ZOOM }} />

      <View style={[styles.card, { top: insets.top + 12 }]}>
        <Text style={styles.title}>Patika 🥾</Text>
        <StatusLine location={location} />
      </View>
    </View>
  );
}

function StatusLine({ location }: { location: ReturnType<typeof useCurrentLocation> }) {
  switch (location.status) {
    case 'loading':
      return (
        <View style={styles.row}>
          <ActivityIndicator size="small" color={colors.primary} />
          <Text style={styles.subtitle}>  Konumun bulunuyor…</Text>
        </View>
      );
    case 'denied':
      return (
        <Text style={[styles.subtitle, { color: colors.warning }]}>
          Konum izni verilmedi. Yakındaki rotaları görmek için ayarlardan izin verebilirsin.
        </Text>
      );
    case 'error':
      return <Text style={[styles.subtitle, { color: colors.warning }]}>Konum alınamadı: {location.message}</Text>;
    case 'ready':
      return (
        <Text style={styles.subtitle}>
          Buradasın: {location.coords.latitude.toFixed(4)}, {location.coords.longitude.toFixed(4)}
        </Text>
      );
  }
}

const styles = StyleSheet.create({
  container: { flex: 1, backgroundColor: colors.background },
  card: {
    position: 'absolute',
    left: 12,
    right: 12,
    backgroundColor: colors.card,
    borderRadius: 14,
    paddingVertical: 12,
    paddingHorizontal: 16,
    elevation: 4, // Android gölgesi
  },
  row: { flexDirection: 'row', alignItems: 'center' },
  title: { fontSize: 20, fontWeight: '700', color: colors.text },
  subtitle: { fontSize: 14, color: colors.muted, marginTop: 4 },
});
