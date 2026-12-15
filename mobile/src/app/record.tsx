import { useEffect, useMemo, useRef, useState } from 'react';
import { ActivityIndicator, Alert, Pressable, StyleSheet, Text, View } from 'react-native';
import type MapView from 'react-native-maps';
import { Polyline } from 'react-native-maps';

import { OsmMap } from '@/components/OsmMap';
import { formatDistance, formatDuration, summarize } from '@/features/recording/metrics';
import { recording, useRecording } from '@/features/recording/store';
import {
  isExpoGo,
  resumeTrackingIfNeeded,
  startTracking,
  stopTracking,
  type TrackingMode,
} from '@/features/recording/tracker';
import { colors } from '@/lib/theme';
import { useCurrentLocation } from '@/lib/useCurrentLocation';

const MUGLA = { latitude: 37.2153, longitude: 28.3636 };
const CLOSE_ZOOM = { latitudeDelta: 0.01, longitudeDelta: 0.01 }; // ~1 km'lik alan

export default function RecordScreen() {
  const rec = useRecording();
  const here = useCurrentLocation();
  const mapRef = useRef<MapView>(null);
  const [mode, setMode] = useState<TrackingMode | null>(null);
  const [busy, setBusy] = useState(false);
  const [now, setNow] = useState(() => new Date());

  // Uygulama kapanıp açıldıysa ve yarım kayıt varsa, dinlemeye kaldığı yerden devam et.
  useEffect(() => {
    resumeTrackingIfNeeded().then((r) => r?.ok && setMode(r.mode));
  }, []);

  // Kayıt sürerken süre her saniye artsın.
  useEffect(() => {
    if (rec.status !== 'recording') return;
    const id = setInterval(() => setNow(new Date()), 1000);
    return () => clearInterval(id);
  }, [rec.status]);

  // Kayıt sürerken "şimdi"ye kadar, bitince bitiş anına kadar geçen süre.
  const endMs = rec.status === 'finished' && rec.finishedAt ? Date.parse(rec.finishedAt) : now.getTime();
  const summary = useMemo(
    () => summarize(rec.points, rec.startedAt, new Date(endMs)),
    [rec.points, rec.startedAt, endMs],
  );
  const line = useMemo(() => rec.points.map(({ latitude, longitude }) => ({ latitude, longitude })), [rec.points]);
  const lastPoint = rec.points[rec.points.length - 1];

  // Harita: kayıtta son noktayı takip et, bitince tüm rotayı ekrana sığdır, boştayken konuma git.
  useEffect(() => {
    const map = mapRef.current;
    if (!map) return;
    if (rec.status === 'recording' && lastPoint) {
      map.animateCamera({ center: { latitude: lastPoint.latitude, longitude: lastPoint.longitude } }, { duration: 500 });
    } else if (rec.status === 'finished' && line.length > 1) {
      map.fitToCoordinates(line, { edgePadding: { top: 60, right: 40, bottom: 260, left: 40 }, animated: true });
    } else if (rec.status === 'idle' && here.status === 'ready') {
      map.animateToRegion({ ...here.coords, ...CLOSE_ZOOM }, 500);
    }
  }, [rec.status, lastPoint, line, here]);

  async function onStart() {
    setBusy(true);
    try {
      const result = await startTracking();
      if (result.ok) setMode(result.mode);
      else Alert.alert('Kayıt başlatılamadı', result.reason);
    } catch (e) {
      Alert.alert('Kayıt başlatılamadı', e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }

  function onFinish() {
    Alert.alert('Yürüyüşü bitir?', 'Kayıt duracak ve özet gösterilecek.', [
      { text: 'Devam et', style: 'cancel' },
      {
        text: 'Bitir',
        style: 'destructive',
        onPress: async () => {
          setBusy(true);
          try {
            await stopTracking();
            setMode(null);
          } finally {
            setBusy(false);
          }
        },
      },
    ]);
  }

  function onDiscard() {
    Alert.alert('Kaydı sil?', 'Bu yürüyüş kalıcı olarak silinecek.', [
      { text: 'Vazgeç', style: 'cancel' },
      { text: 'Sil', style: 'destructive', onPress: () => void recording.discard() },
    ]);
  }

  return (
    <View style={styles.container}>
      <OsmMap ref={mapRef} initialRegion={{ ...MUGLA, ...CLOSE_ZOOM }}>
        {line.length > 1 && <Polyline coordinates={line} strokeColor={colors.primary} strokeWidth={5} />}
      </OsmMap>

      <View style={styles.panel}>
        {rec.status === 'recording' && mode === 'foreground' && (
          <Text style={styles.notice}>
            {isExpoGo
              ? '📱 Expo Go modu: kayıt sadece uygulama açıkken sürer, ekranı açık tutuyoruz.'
              : '📱 Arka plan izni verilmedi: kayıt sadece uygulama açıkken sürer.'}
          </Text>
        )}

        {rec.status !== 'idle' && (
          <>
            <View style={styles.stats}>
              <Stat label="Süre" value={formatDuration(summary.durationSeconds)} />
              <Stat label="Mesafe" value={formatDistance(summary.distanceMeters)} />
              <Stat label="Yokuş" value={`${Math.round(summary.elevationGainMeters)} m`} />
            </View>
            <Text style={styles.meta}>
              {rec.points.length} nokta
              {lastPoint?.accuracy != null ? ` · GPS doğruluğu ±${Math.round(lastPoint.accuracy)} m` : ''}
            </Text>
          </>
        )}

        {rec.status === 'idle' && (
          <>
            <Text style={styles.hint}>Yürüyüşe hazır mısın? Başlat'a bas, telefonu cebine koy.</Text>
            <BigButton label="Başlat" color={colors.primary} onPress={onStart} busy={busy} />
          </>
        )}

        {rec.status === 'recording' && (
          <BigButton label="Bitir" color="#C62828" onPress={onFinish} busy={busy} />
        )}

        {rec.status === 'finished' && (
          <>
            <Text style={styles.done}>🎉 Tebrikler, yürüyüş bitti!</Text>
            <View style={styles.row}>
              <BigButton label="Sil" color={colors.muted} onPress={onDiscard} style={{ flex: 1 }} />
              <BigButton label="Kaydet" color={colors.primary} disabled style={{ flex: 2 }} />
            </View>
            <Text style={styles.meta}>Rotayı kaydetme ve paylaşma çok yakında.</Text>
          </>
        )}
      </View>
    </View>
  );
}

function Stat({ label, value }: { label: string; value: string }) {
  return (
    <View style={styles.stat}>
      <Text style={styles.statValue}>{value}</Text>
      <Text style={styles.statLabel}>{label}</Text>
    </View>
  );
}

function BigButton(props: {
  label: string;
  color: string;
  onPress?: () => void;
  busy?: boolean;
  disabled?: boolean;
  style?: object;
}) {
  const inactive = props.busy || props.disabled;
  return (
    <Pressable
      onPress={props.onPress}
      disabled={inactive}
      style={({ pressed }) => [
        styles.button,
        { backgroundColor: props.color, opacity: inactive ? 0.5 : pressed ? 0.85 : 1 },
        props.style,
      ]}
    >
      {props.busy ? <ActivityIndicator color="#fff" /> : <Text style={styles.buttonText}>{props.label}</Text>}
    </Pressable>
  );
}

const styles = StyleSheet.create({
  container: { flex: 1, backgroundColor: colors.background },
  panel: {
    position: 'absolute',
    left: 12,
    right: 12,
    bottom: 16,
    backgroundColor: colors.card,
    borderRadius: 16,
    padding: 16,
    gap: 10,
    elevation: 6,
  },
  notice: { fontSize: 13, color: colors.warning },
  hint: { fontSize: 15, color: colors.muted, textAlign: 'center' },
  done: { fontSize: 17, fontWeight: '700', color: colors.text, textAlign: 'center' },
  stats: { flexDirection: 'row', justifyContent: 'space-between' },
  stat: { flex: 1, alignItems: 'center' },
  statValue: { fontSize: 24, fontWeight: '700', color: colors.text, fontVariant: ['tabular-nums'] },
  statLabel: { fontSize: 13, color: colors.muted, marginTop: 2 },
  meta: { fontSize: 12, color: colors.muted, textAlign: 'center' },
  row: { flexDirection: 'row', gap: 10 },
  button: { height: 54, borderRadius: 27, alignItems: 'center', justifyContent: 'center' },
  buttonText: { color: '#fff', fontSize: 18, fontWeight: '700' },
});
