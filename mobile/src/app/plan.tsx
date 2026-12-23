import { router, useLocalSearchParams } from 'expo-router';
import { useEffect, useMemo, useState } from 'react';
import {
  ActivityIndicator,
  Alert,
  BackHandler,
  KeyboardAvoidingView,
  Pressable,
  StyleSheet,
  Switch,
  Text,
  TextInput,
  View,
} from 'react-native';
import { Marker, Polyline, type LatLng } from 'react-native-maps';
import { useSafeAreaInsets } from 'react-native-safe-area-context';

import { MAP_ATTRIBUTION_HEIGHT, OsmMap } from '@/components/OsmMap';
import { distanceMeters } from '@/features/recording/metrics';
import { api, ApiError } from '@/lib/api';
import { formatDistance } from '@/lib/format';
import { t, useLanguage } from '@/lib/i18n';
import { showTrailOnMap } from '@/lib/navigation';
import { colors, ROUTE_COLOR, shadow, themed, useThemeScheme } from '@/lib/theme';

/** Sunucunun sınırı (TrailPlanner.MaxPoints). */
const MAX_POINTS = 500;

/**
 * Rota planlama: haritaya dokundukça nokta eklenir, noktalar düz çizgiyle birleşir. Harita topoğrafik,
 * patikalar görünüyor: kullanıcı patikayı takip ederek nokta koyar. Kaydedince sunucu yüksekliği uydu
 * verisinden ekler; rota haritada açılır, oradan "Rotayı takip et" ile yürünür.
 */
export default function PlanScreen() {
  useThemeScheme(); // tema değişince bu ekran yeniden çizilsin (bkz. lib/theme.ts)
  useLanguage(); // dil değişince de (bkz. lib/i18n.ts)
  const params = useLocalSearchParams<{ lat?: string; lon?: string; latDelta?: string; lonDelta?: string }>();
  const insets = useSafeAreaInsets();

  const [points, setPoints] = useState<LatLng[]>([]);
  const [step, setStep] = useState<'draw' | 'details'>('draw');
  const [title, setTitle] = useState(t.plan.defaultName);
  const [isPublic, setIsPublic] = useState(false); // planlanan rota varsayılan gizli: henüz kimse yürümedi
  const [saving, setSaving] = useState(false);
  const [errors, setErrors] = useState<Record<string, string[]>>({});

  const totalMeters = useMemo(
    () => points.reduce((sum, p, i) => (i === 0 ? 0 : sum + distanceMeters(points[i - 1], p)), 0),
    [points],
  );

  // Ekran açılırken ilk değer: Keşfet haritası neredeyse.
  const [initialRegion] = useState(() => ({
    latitude: Number(params.lat) || 37.2153,
    longitude: Number(params.lon) || 28.3636,
    latitudeDelta: Number(params.latDelta) || 0.05,
    longitudeDelta: Number(params.lonDelta) || 0.05,
  }));

  /** Çizilmiş ama kaydedilmemiş rota varsa sormadan kapatma. */
  function close() {
    if (points.length === 0 || saving) {
      router.back();
      return;
    }
    Alert.alert(t.plan.discardTitle, t.plan.discardBody, [
      { text: t.common.cancel, style: 'cancel' },
      { text: t.common.delete, style: 'destructive', onPress: () => router.back() },
    ]);
  }

  // Android geri tuşu da aynı soruyu sorsun; ayrıntı adımındaysa önce çizime dönsün.
  useEffect(() => {
    const sub = BackHandler.addEventListener('hardwareBackPress', () => {
      if (step === 'details') setStep('draw');
      else close();
      return true;
    });
    return () => sub.remove();
  });

  function add(point: LatLng) {
    if (step !== 'draw') return;
    if (points.length >= MAX_POINTS) {
      Alert.alert(t.plan.tooMany(MAX_POINTS));
      return;
    }
    setPoints((current) => [...current, point]);
  }

  function move(index: number, point: LatLng) {
    setPoints((current) => current.map((p, i) => (i === index ? point : p)));
  }

  async function save() {
    setSaving(true);
    setErrors({});
    try {
      const created = await api.planTrail({ title, description: null, difficulty: null, isPublic, points });
      router.back();
      showTrailOnMap(created.id); // kartta yokuş, süre, profil, hava, "Rotayı takip et" ve "İndir" hazır
    } catch (e) {
      if (e instanceof ApiError && Object.keys(e.fields).length > 0) setErrors(e.fields);
      else Alert.alert(t.plan.saveFailed, e instanceof Error ? e.message : String(e));
    } finally {
      setSaving(false);
    }
  }

  return (
    <View style={styles.container}>
      <OsmMap initialRegion={initialRegion} onPress={(e) => add(e.nativeEvent.coordinate)}>
        {points.length > 1 && <Polyline coordinates={points} strokeColor={ROUTE_COLOR} strokeWidth={5} />}
        {points.map((point, i) => {
          const role = i === 0 ? 'start' : i === points.length - 1 ? 'end' : 'middle';
          return (
            <Marker
              // Rolü değişen nokta (ör. son nokta artık ortada) yeniden çizilsin: anahtar rolü de içeriyor.
              key={`${i}-${role}`}
              coordinate={point}
              anchor={{ x: 0.5, y: 0.5 }}
              draggable={step === 'draw'}
              onDragEnd={(e) => move(i, e.nativeEvent.coordinate)}
              tracksViewChanges={false}
            >
              <View style={[styles.dot, role !== 'middle' && styles.endDot, role === 'start' && styles.startDot]} />
            </Marker>
          );
        })}
      </OsmMap>

      <View style={[styles.header, { top: insets.top + 8 }]}>
        <Text style={styles.title} numberOfLines={1}>
          ✏️ {t.plan.title}
        </Text>
        <Pressable onPress={close} hitSlop={12} accessibilityRole="button" accessibilityLabel={t.plan.closeA11y}>
          <Text style={styles.close}>✕</Text>
        </Pressable>
      </View>

      <KeyboardAvoidingView behavior="height" style={styles.panelWrap} pointerEvents="box-none">
        <View style={styles.panel}>
          <View style={styles.summaryRow}>
            <Text style={styles.distance}>{formatDistance(totalMeters)}</Text>
            <Text style={styles.muted}>{t.plan.points(points.length)}</Text>
          </View>

          {step === 'draw' ? (
            <>
              {points.length < 2 && <Text style={styles.muted}>{t.plan.hint}</Text>}
              <View style={styles.row}>
                <Pressable
                  style={[styles.button, styles.secondary, points.length === 0 && styles.disabled]}
                  disabled={points.length === 0}
                  onPress={() => setPoints((current) => current.slice(0, -1))}
                  accessibilityRole="button"
                >
                  <Text style={styles.secondaryText}>{t.plan.undo}</Text>
                </Pressable>
                <Pressable
                  style={[styles.button, styles.secondary, points.length === 0 && styles.disabled]}
                  disabled={points.length === 0}
                  onPress={() => setPoints([])}
                  accessibilityRole="button"
                >
                  <Text style={styles.secondaryText}>{t.plan.clear}</Text>
                </Pressable>
                <Pressable
                  style={[styles.button, styles.primary, points.length < 2 && styles.disabled]}
                  disabled={points.length < 2}
                  onPress={() => setStep('details')}
                  accessibilityRole="button"
                >
                  <Text style={styles.primaryText}>{t.plan.next}</Text>
                </Pressable>
              </View>
            </>
          ) : (
            <>
              <Text style={styles.label}>{t.plan.name}</Text>
              <TextInput
                style={[styles.input, errors.title && styles.inputError]}
                value={title}
                onChangeText={setTitle}
                maxLength={120}
                selectTextOnFocus
              />
              {[...(errors.title ?? []), ...(errors.points ?? [])].map((message) => (
                <Text key={message} style={styles.error}>
                  {message}
                </Text>
              ))}
              <View style={styles.switchRow}>
                <Text style={styles.label}>{isPublic ? t.common.public : t.common.onlyMe}</Text>
                <Switch value={isPublic} onValueChange={setIsPublic} trackColor={{ true: colors.primary }} />
              </View>
              <Text style={styles.muted}>{t.plan.elevationNote}</Text>
              <View style={styles.row}>
                <Pressable
                  style={[styles.button, styles.secondary]}
                  disabled={saving}
                  onPress={() => setStep('draw')}
                  accessibilityRole="button"
                >
                  <Text style={styles.secondaryText}>{t.plan.back}</Text>
                </Pressable>
                <Pressable
                  style={[styles.button, styles.primary, (saving || !title.trim()) && styles.disabled]}
                  disabled={saving || !title.trim()}
                  onPress={() => void save()}
                  accessibilityRole="button"
                >
                  {saving ? <ActivityIndicator color="#fff" /> : <Text style={styles.primaryText}>{t.common.save}</Text>}
                </Pressable>
              </View>
            </>
          )}
        </View>
      </KeyboardAvoidingView>
    </View>
  );
}

const styles = themed(() => StyleSheet.create({
  container: { flex: 1, backgroundColor: colors.background },
  header: {
    position: 'absolute',
    left: 12,
    right: 12,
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
  panelWrap: { position: 'absolute', left: 0, right: 0, bottom: 0 },
  panel: {
    marginHorizontal: 12,
    marginBottom: MAP_ATTRIBUTION_HEIGHT + 4,
    backgroundColor: colors.card,
    borderRadius: 16,
    padding: 16,
    gap: 10,
    ...shadow(6),
  },
  summaryRow: { flexDirection: 'row', alignItems: 'baseline', justifyContent: 'space-between' },
  distance: { fontSize: 22, fontWeight: '700', color: colors.text, fontVariant: ['tabular-nums'] },
  muted: { fontSize: 13, color: colors.muted },
  label: { fontSize: 14, fontWeight: '600', color: colors.text },
  input: {
    borderWidth: 1,
    borderColor: colors.border,
    backgroundColor: colors.background,
    borderRadius: 10,
    paddingHorizontal: 12,
    paddingVertical: 10,
    fontSize: 16,
    color: colors.text,
  },
  inputError: { borderColor: colors.danger },
  error: { fontSize: 13, color: colors.danger },
  switchRow: { flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between' },
  row: { flexDirection: 'row', gap: 8 },
  button: { flex: 1, height: 44, borderRadius: 22, alignItems: 'center', justifyContent: 'center' },
  primary: { backgroundColor: colors.primary },
  primaryText: { color: '#fff', fontSize: 15, fontWeight: '700' },
  secondary: { borderWidth: 1, borderColor: colors.border },
  secondaryText: { color: colors.text, fontSize: 15, fontWeight: '600' },
  disabled: { opacity: 0.4 },
  // Nokta işaretleri: ara noktalar küçük beyaz, uçlar büyük (başlangıç yeşil, bitiş kırmızı).
  dot: { width: 12, height: 12, borderRadius: 6, backgroundColor: '#fff', borderWidth: 2, borderColor: ROUTE_COLOR },
  endDot: { width: 18, height: 18, borderRadius: 9, backgroundColor: '#C62828', borderColor: '#fff', borderWidth: 3 },
  startDot: { backgroundColor: '#2E7D32' },
}));
