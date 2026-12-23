import { router } from 'expo-router';
import { useEffect, useMemo, useState } from 'react';
import { ActivityIndicator, Pressable, StyleSheet, Text, View } from 'react-native';
import { Polyline, type Region } from 'react-native-maps';
import { useSafeAreaInsets } from 'react-native-safe-area-context';

import { OsmMap } from '@/components/OsmMap';
import { api, type TrailHeatmap } from '@/lib/api';
import { formatDistance } from '@/lib/format';
import { t, useLanguage } from '@/lib/i18n';
import { colors, HEAT_COLOR, shadow, themed, useThemeScheme } from '@/lib/theme';

type State =
  | { status: 'loading' }
  | { status: 'error'; message: string }
  | { status: 'done'; map: TrailHeatmap };

/**
 * Isı haritam: bütün yürüyüşlerimin çizgileri tek haritada. Her çizgi yarı saydam; aynı yoldan
 * birkaç kez geçtiysem çizgiler üst üste biner ve o yol daha koyu görünür.
 */
export default function HeatmapScreen() {
  useThemeScheme(); // tema değişince bu ekran yeniden çizilsin (bkz. lib/theme.ts)
  useLanguage(); // dil değişince de (bkz. lib/i18n.ts)
  const insets = useSafeAreaInsets();
  const [state, setState] = useState<State>({ status: 'loading' });
  const [attempt, setAttempt] = useState(0); // "Tekrar dene" bunu artırır, yükleme yeniden başlar

  useEffect(() => {
    let cancelled = false;
    api
      .getMyHeatmap()
      .then((map) => !cancelled && setState({ status: 'done', map }))
      .catch((e: Error) => !cancelled && setState({ status: 'error', message: e.message }));
    return () => {
      cancelled = true;
    };
  }, [attempt]);

  function retry() {
    setState({ status: 'loading' });
    setAttempt((n) => n + 1);
  }

  const map = state.status === 'done' ? state.map : null;
  const lines = useMemo(
    () => map?.lines.map((line) => line.map(([latitude, longitude]) => ({ latitude, longitude }))) ?? [],
    [map],
  );

  return (
    <View style={styles.container}>
      {/* Harita veri gelince açılıyor: ilk görüntü doğrudan bütün yürüyüşleri kapsasın. */}
      {map?.bounds && (
        <OsmMap initialRegion={regionFor(map.bounds)} showsUserLocation={false}>
          {lines.map((coordinates, i) => (
            <Polyline key={i} coordinates={coordinates} strokeColor={HEAT_COLOR} strokeWidth={5} lineCap="round" />
          ))}
        </OsmMap>
      )}

      <View style={[styles.top, { top: insets.top + 8 }]}>
        <View style={styles.header}>
          <Text style={styles.title} numberOfLines={1}>
            🔥 {t.heatmap.title}
          </Text>
          <Pressable onPress={() => router.back()} hitSlop={12} accessibilityRole="button" accessibilityLabel={t.heatmap.closeA11y}>
            <Text style={styles.close}>✕</Text>
          </Pressable>
        </View>

        <View style={styles.banner}>
          {state.status === 'loading' && <ActivityIndicator color={colors.primary} />}
          {state.status === 'error' && (
            <>
              <Text style={styles.text}>{state.message}</Text>
              <Pressable onPress={retry} hitSlop={8} accessibilityRole="button">
                <Text style={styles.link}>{t.common.retry}</Text>
              </Pressable>
            </>
          )}
          {map && map.walkCount === 0 && <Text style={styles.text}>{t.heatmap.empty}</Text>}
          {map && map.walkCount > 0 && (
            <>
              <Text style={styles.summary}>{t.heatmap.summary(map.walkCount, formatDistance(map.totalDistanceMeters))}</Text>
              <View style={styles.legend}>
                <Swatch layers={1} />
                <Swatch layers={2} />
                <Swatch layers={4} />
                <Text style={styles.muted}>{t.heatmap.legend}</Text>
              </View>
            </>
          )}
        </View>
      </View>
    </View>
  );
}

/** Haritadaki gibi: aynı yarı saydam renk üst üste bindikçe koyulaşır (1, 2, 4 kez yürünmüş yol). */
function Swatch({ layers }: { layers: number }) {
  return (
    <View style={styles.swatch}>
      {Array.from({ length: layers }, (_, i) => (
        <View key={i} style={[StyleSheet.absoluteFill, styles.swatchLayer]} />
      ))}
    </View>
  );
}

/** [güney, batı, kuzey, doğu] kutusunu biraz boşlukla ekrana sığdırır. Tek noktalık kutuda bile yakınlaşma sınırlı. */
function regionFor([south, west, north, east]: [number, number, number, number]): Region {
  return {
    latitude: (south + north) / 2,
    longitude: (west + east) / 2,
    latitudeDelta: Math.max((north - south) * 1.6, 0.01), // üstteki kartlar haritanın bir kısmını örtüyor
    longitudeDelta: Math.max((east - west) * 1.3, 0.01),
  };
}

const styles = themed(() => StyleSheet.create({
  container: { flex: 1, backgroundColor: colors.background },
  top: { position: 'absolute', left: 12, right: 12, gap: 8 },
  header: {
    flexDirection: 'row',
    alignItems: 'center',
    backgroundColor: colors.card,
    borderRadius: 14,
    paddingHorizontal: 14,
    paddingVertical: 10,
    ...shadow(4),
  },
  title: { flex: 1, fontSize: 17, fontWeight: '700', color: colors.text },
  close: { fontSize: 20, color: colors.muted, paddingLeft: 12 },
  banner: { backgroundColor: colors.card, borderRadius: 14, padding: 12, gap: 6, ...shadow(4) },
  summary: { fontSize: 16, fontWeight: '700', color: colors.text },
  text: { fontSize: 15, color: colors.text },
  muted: { flex: 1, fontSize: 13, color: colors.muted },
  link: { fontSize: 15, fontWeight: '700', color: colors.primaryDark },
  legend: { flexDirection: 'row', alignItems: 'center', gap: 4 },
  swatch: { width: 18, height: 6, borderRadius: 3, overflow: 'hidden' },
  swatchLayer: { backgroundColor: HEAT_COLOR },
}));
