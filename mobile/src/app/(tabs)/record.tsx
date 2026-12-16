import { router } from 'expo-router';
import { useEffect, useMemo, useRef, useState } from 'react';
import {
  ActivityIndicator,
  Alert,
  KeyboardAvoidingView,
  Pressable,
  StyleSheet,
  Switch,
  Text,
  TextInput,
  View,
} from 'react-native';
import type MapView from 'react-native-maps';
import { Polyline } from 'react-native-maps';

import { MAP_ATTRIBUTION_HEIGHT, OsmMap } from '@/components/OsmMap';
import { useAuth } from '@/features/auth/store';
import { summarize } from '@/features/recording/metrics';
import { recording, useRecording } from '@/features/recording/store';
import {
  isExpoGo,
  resumeTrackingIfNeeded,
  startTracking,
  stopTracking,
  type TrackingMode,
} from '@/features/recording/tracker';
import { api } from '@/lib/api';
import { difficultyLabel } from '@/lib/difficulty';
import { formatDistance, formatDuration, formatElevation } from '@/lib/format';
import { showTrailOnMap } from '@/lib/navigation';
import { colors } from '@/lib/theme';
import { useCurrentLocation } from '@/lib/useCurrentLocation';

const MUGLA = { latitude: 37.2153, longitude: 28.3636 };
const CLOSE_ZOOM = { latitudeDelta: 0.01, longitudeDelta: 0.01 }; // ~1 km'lik alan

export default function RecordScreen() {
  const rec = useRecording();
  const session = useAuth();
  const signedIn = session.status === 'signedIn';
  const here = useCurrentLocation();
  const mapRef = useRef<MapView>(null);
  const [mode, setMode] = useState<TrackingMode | null>(null);
  const [busy, setBusy] = useState(false);
  const [now, setNow] = useState(() => new Date());
  const [title, setTitle] = useState('');
  const [isPublic, setIsPublic] = useState(true);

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

  async function onSave() {
    if (rec.points.length < 2) {
      Alert.alert('Rota çok kısa', 'Kaydetmek için biraz daha yürümek gerekiyor (en az 2 GPS noktası).');
      return;
    }

    // Rota bir hesaba bağlanarak kaydedilir. Yürüyüş telefonda saklı durduğu için
    // giriş ekranına gidip dönünce hiçbir şey kaybolmaz.
    if (!signedIn) {
      router.push('/login');
      return;
    }

    setBusy(true);
    try {
      const saved = await api.createTrail({
        title: title.trim() || defaultTitle(rec.startedAt),
        isPublic,
        points: rec.points.map(({ latitude, longitude, elevation, time }) => ({ latitude, longitude, elevation, time })),
      });

      // Sunucuya ulaştı: telefondaki geçici kaydı temizle.
      await recording.discard();
      setTitle('');

      Alert.alert(
        'Rota kaydedildi 🎉',
        `${formatDistance(saved.distanceMeters)} · ${formatElevation(saved)} yokuş · ${difficultyLabel[saved.difficulty]}`,
        [
          { text: 'Tamam', style: 'cancel' },
          { text: 'Haritada göster', onPress: () => showTrailOnMap(saved.id) },
        ],
      );
    } catch (e) {
      // Kayıt telefonda duruyor; kullanıcı internet gelince tekrar deneyebilir.
      Alert.alert('Kaydedilemedi', e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }

  function onDiscard() {
    Alert.alert('Kaydı sil?', 'Bu yürüyüş kalıcı olarak silinecek.', [
      { text: 'Vazgeç', style: 'cancel' },
      { text: 'Sil', style: 'destructive', onPress: () => void recording.discard() },
    ]);
  }

  return (
    <KeyboardAvoidingView style={styles.container} behavior="padding">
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
            <Text style={styles.hint}>Yürüyüşe hazır mısın? Başlat’a bas, telefonu cebine koy.</Text>
            <BigButton label="Başlat" color={colors.primary} onPress={onStart} busy={busy} />
          </>
        )}

        {rec.status === 'recording' && (
          <BigButton label="Bitir" color={colors.danger} onPress={onFinish} busy={busy} />
        )}

        {rec.status === 'finished' && (
          <>
            <Text style={styles.done}>🎉 Tebrikler, yürüyüş bitti!</Text>
            <TextInput
              style={styles.input}
              value={title}
              onChangeText={setTitle}
              placeholder={defaultTitle(rec.startedAt)}
              placeholderTextColor={colors.muted}
              maxLength={120}
              returnKeyType="done"
            />
            <View style={[styles.row, styles.switchRow]}>
              <Text style={styles.switchLabel}>{isPublic ? '🌍 Herkes görebilir' : '🔒 Sadece ben'}</Text>
              <Switch value={isPublic} onValueChange={setIsPublic} trackColor={{ true: colors.primary }} />
            </View>
            <View style={styles.row}>
              <BigButton label="Sil" color={colors.muted} onPress={onDiscard} disabled={busy} style={{ flex: 1 }} />
              <BigButton
                label={signedIn ? 'Kaydet' : 'Giriş yap ve kaydet'}
                color={colors.primary}
                onPress={onSave}
                busy={busy}
                style={{ flex: 2 }}
              />
            </View>
            {!signedIn && <Text style={styles.meta}>Rotan bu telefonda saklı, giriş yapınca kaydedebilirsin.</Text>}
          </>
        )}
      </View>
    </KeyboardAvoidingView>
  );
}

/** "15 Aralık yürüyüşü" */
function defaultTitle(startedAt: string | null) {
  const date = startedAt ? new Date(startedAt) : new Date();
  return `${date.toLocaleDateString('tr-TR', { day: 'numeric', month: 'long' })} yürüyüşü`;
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
    bottom: MAP_ATTRIBUTION_HEIGHT + 4, // haritanın kaynak yazısı altta görünür kalsın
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
  input: {
    borderWidth: 1,
    borderColor: colors.border,
    borderRadius: 10,
    paddingHorizontal: 12,
    paddingVertical: 10,
    fontSize: 16,
    color: colors.text,
  },
  switchRow: { alignItems: 'center', justifyContent: 'space-between' },
  switchLabel: { fontSize: 15, color: colors.text },
  button: { height: 54, borderRadius: 27, alignItems: 'center', justifyContent: 'center' },
  buttonText: { color: '#fff', fontSize: 18, fontWeight: '700' },
});
