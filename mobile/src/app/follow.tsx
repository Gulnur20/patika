import { useKeepAwake } from 'expo-keep-awake';
import * as Location from 'expo-location';
import { router, useLocalSearchParams } from 'expo-router';
import { useEffect, useMemo, useRef, useState } from 'react';
import { ActivityIndicator, Alert, Pressable, StyleSheet, Text, Vibration, View } from 'react-native';
import type MapView from 'react-native-maps';
import { Marker, Polyline } from 'react-native-maps';
import { useSafeAreaInsets } from 'react-native-safe-area-context';

import { MAP_ATTRIBUTION_HEIGHT, OsmMap } from '@/components/OsmMap';
import { PointMarkers } from '@/components/PointMarkers';
import {
  BACK_ON_ROUTE_M,
  FINISH_RADIUS_M,
  INITIAL_FOLLOW_STATE,
  buildRoute,
  directionName,
  locateOnRoute,
  reminderDue,
  spokenDistance,
  updateFollowState,
  type LatLon,
  type Progress,
  type Route,
} from '@/features/follow/routeProgress';
import { followVoice, useFollowVoice } from '@/features/follow/voice';
import { offlineTrails } from '@/features/offline/store';
import { usePaceFactor } from '@/features/pace/store';
import { metersToNextWater, waterAlong } from '@/features/points/pointText';
import { useTrailPoints } from '@/features/points/store';
import { useRecording } from '@/features/recording/store';
import { startTracking } from '@/features/recording/tracker';
import { api, type TrailDetails } from '@/lib/api';
import { formatDistance, formatMinutes } from '@/lib/format';
import { t, useLanguage } from '@/lib/i18n';
import { colors, ROUTE_COLOR, shadow, themed, useThemeScheme } from '@/lib/theme';
import { conditionEmoji, groupConditions, isSerious, timeAgo } from '@/features/conditions/conditionText';
import { useConditions } from '@/features/conditions/store';

/** Bundan kötü doğruluktaki konum sapma hesabına katılmaz (binada, vadide GPS 100 m sapabiliyor). */
const MAX_ACCURACY_M = 40;

/**
 * Rotayı takip et: konumun rotanın üstünde gösterilir, kalan mesafe ve süre yazar, rotadan
 * saparsan telefon titreyip uyarır. Ekran açık kalır. (Bu ekran kayıt yapmaz; istenirse kayıt da başlatılır.)
 */
export default function FollowScreen() {
  const look = useThemeScheme(); // tema değişince bu ekran yeniden çizilsin (bkz. lib/theme.ts)
  useLanguage(); // dil değişince de (bkz. lib/i18n.ts)
  const { trailId } = useLocalSearchParams<{ trailId: string }>();
  const insets = useSafeAreaInsets();
  const mapRef = useRef<MapView>(null);
  useKeepAwake('patika-follow');

  const [trail, setTrail] = useState<TrailDetails | null>(null);
  const [route, setRoute] = useState<Route | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [progress, setProgress] = useState<Progress | null>(null);
  const [here, setHere] = useState<LatLon | null>(null);
  const [onRouteOnce, setOnRouteOnce] = useState(false); // rotaya bir kez ulaştı mı (uyarılar o zaman başlar)
  const [offRoute, setOffRoute] = useState(false);
  const [finished, setFinished] = useState(false);
  const [following, setFollowing] = useState(true); // harita konumu takip ediyor mu
  const followingRef = useRef(true);
  const rec = useRecording();
  const voiceOn = useFollowVoice();
  const pace = usePaceFactor();
  const points = useTrailPoints(trailId);

  // Rota ve çizgisi. Telefona indirildiyse oradan: dağda internet olmayabilir, beklemeden açılır.
  useEffect(() => {
    let cancelled = false;
    offlineTrails
      .get(trailId)
      .then(
        (saved) =>
          saved ??
          Promise.all([api.getTrail(trailId), api.getTrailPath(trailId)]).then(([details, path]) => ({ details, path })),
      )
      .then(({ details, path }) => {
        if (cancelled) return;
        const points = path.geometry.coordinates.map(([lon, lat]) => ({ latitude: lat, longitude: lon }));
        setTrail(details);
        setRoute(buildRoute(points));
        const [west, south, east, north] = path.bbox;
        mapRef.current?.fitToCoordinates(
          [
            { latitude: south, longitude: west },
            { latitude: north, longitude: east },
          ],
          { edgePadding: { top: 160, right: 40, bottom: 260, left: 40 }, animated: false },
        );
      })
      .catch((e: Error) => !cancelled && setError(e.message));
    return () => {
      cancelled = true;
    };
  }, [trailId]);

  // Konumu dinle. Her yeni konumda rotadaki yerimizi ve sapmayı hesapla.
  useEffect(() => {
    if (!route) return;
    let subscription: Location.LocationSubscription | null = null;
    let stopped = false;
    let followState = INITIAL_FOLLOW_STATE;
    let armed = false; // rotaya hiç yaklaşmadan (ör. otoparkta) "saptın" denmesin
    let previousAlong: number | undefined;
    let done = false;
    let lastAlertAt = 0; // son sapma uyarısının zamanı (hatırlatmalar bundan 45 sn sonra)

    // "Rota kuzeydoğu yönünde, 60 metre uzakta": o anki dilde, birimler yazıyla.
    const where = (p: Progress, from: LatLon) =>
      [
        spokenDistance(p.distanceToRoute, t.follow.voice, t.format.decimal),
        directionName(from, p.nearest, t.follow.directions),
      ] as const;

    (async () => {
      const permission = await Location.requestForegroundPermissionsAsync();
      if (permission.status !== 'granted') {
        setError(t.follow.permissionNeeded);
        return;
      }
      if (stopped) return;
      subscription = await Location.watchPositionAsync(
        { accuracy: Location.Accuracy.BestForNavigation, timeInterval: 2000, distanceInterval: 3 },
        (loc) => {
          const position = { latitude: loc.coords.latitude, longitude: loc.coords.longitude };
          setHere(position);
          if (followingRef.current) {
            mapRef.current?.animateCamera({ center: position }, { duration: 500 });
          }
          if ((loc.coords.accuracy ?? 0) > MAX_ACCURACY_M) return;

          const p = locateOnRoute(route, position, previousAlong);
          previousAlong = p.alongMeters;
          setProgress(p);

          if (!armed && p.distanceToRoute <= BACK_ON_ROUTE_M) {
            armed = true;
            setOnRouteOnce(true);
          }
          if (!armed) return;

          const next = updateFollowState(followState, p.distanceToRoute);
          followState = next;
          setOffRoute(next.offRoute);
          const now = Date.now();
          if (next.justLeft) {
            Vibration.vibrate([0, 500, 250, 500]); // uzun-kısa-uzun: fark edilsin
            followVoice.say(t.follow.voice.left(...where(p, position)));
            lastAlertAt = now;
          } else if (reminderDue(next.offRoute, lastAlertAt, now)) {
            // Hâlâ dışarıdaysan tekrar hatırlat: ilk uyarı cepte duyulmamış olabilir.
            Vibration.vibrate([0, 400]);
            followVoice.say(t.follow.voice.stillOff(...where(p, position)));
            lastAlertAt = now;
          } else if (next.justBack) {
            Vibration.vibrate(150);
            followVoice.say(t.follow.voice.back);
          }

          // Bitiş: rotada ve sona 30 m'den yakın. (Döngü rotada başlangıç da sona yakın; ilerleme yarıyı
          // geçmeden sayılmaz.)
          if (!done && !followState.offRoute && p.remainingMeters <= FINISH_RADIUS_M && p.alongMeters > route.totalMeters / 2) {
            done = true;
            setFinished(true);
            Vibration.vibrate(400);
            followVoice.say(t.follow.voice.finished);
          }
        },
      );
      if (stopped) subscription.remove();
    })().catch((e: Error) => setError(e.message));

    return () => {
      stopped = true;
      subscription?.remove();
      followVoice.stop();
    };
  }, [route]);

  function setFollow(value: boolean) {
    followingRef.current = value;
    setFollowing(value);
    if (value && here) mapRef.current?.animateCamera({ center: here, zoom: 16 }, { duration: 500 });
  }

  async function startRecording() {
    try {
      const result = await startTracking();
      if (!result.ok) Alert.alert(t.record.startFailed, result.reason);
    } catch (e) {
      Alert.alert(t.record.startFailed, e instanceof Error ? e.message : String(e));
    }
  }

  // Yürünen kısım açık, kalan kısım koyu renk.
  const lines = useMemo(() => splitAt(route, progress), [route, progress]);

  const remainingMinutes =
    trail && route && progress && route.totalMeters > 0
      ? Math.round((trail.estimatedMinutes * (pace ?? 1) * progress.remainingMeters) / route.totalMeters)
      : null;

  const waters = useMemo(
    () => (route && route.points.length > 0 ? waterAlong(points, (p) => locateOnRoute(route, p).alongMeters) : []),
    [route, points],
  );
  const nextWater = progress ? metersToNextWater(waters, progress.alongMeters) : null;

  return (
    <View style={styles.container}>
      <OsmMap
        ref={mapRef}
        initialRegion={{ latitude: 37.2153, longitude: 28.3636, latitudeDelta: 0.05, longitudeDelta: 0.05 }}
        onPanDrag={() => following && setFollow(false)}
      >
        {lines.done.length > 1 && <Polyline coordinates={lines.done} strokeColor={colors.muted} strokeWidth={5} />}
        {lines.rest.length > 1 && <Polyline coordinates={lines.rest} strokeColor={ROUTE_COLOR} strokeWidth={6} />}
        <PointMarkers points={points} look={look} />
        {route && route.points.length > 0 && (
          <>
            <Marker coordinate={route.points[0]} pinColor="green" title={t.follow.start} />
            <Marker coordinate={route.points[route.points.length - 1]} pinColor="red" title={t.follow.end} />
          </>
        )}
      </OsmMap>

      <View style={[styles.top, { top: insets.top + 8 }]}>
        <View style={styles.header}>
          <Text style={styles.title} numberOfLines={1}>
            🧭 {trail?.title ?? t.follow.loading}
          </Text>
          <Pressable
            onPress={() => followVoice.set(!voiceOn)}
            hitSlop={12}
            accessibilityRole="switch"
            accessibilityState={{ checked: voiceOn }}
            accessibilityLabel={voiceOn ? t.follow.voiceOnA11y : t.follow.voiceOffA11y}
          >
            <Text style={styles.voice}>{voiceOn ? '🔊' : '🔇'}</Text>
          </Pressable>
          <Pressable onPress={() => router.back()} hitSlop={12} accessibilityRole="button" accessibilityLabel={t.follow.stopA11y}>
            <Text style={styles.close}>✕</Text>
          </Pressable>
        </View>
        <StatusBanner
          error={error}
          progress={progress}
          here={here}
          onRouteOnce={onRouteOnce}
          offRoute={offRoute}
          finished={finished}
        />
        <SeriousConditions trailId={trailId} />
      </View>

      <View style={styles.panel}>
        {!route && !error ? (
          <ActivityIndicator color={colors.primary} />
        ) : (
          <>
            <View style={styles.stats}>
              <Stat label={t.follow.walked} value={progress ? formatDistance(progress.alongMeters) : '—'} />
              <Stat label={t.follow.remaining} value={progress ? formatDistance(progress.remainingMeters) : '—'} />
              <Stat label={t.follow.remainingTime} value={remainingMinutes != null ? formatMinutes(remainingMinutes) : '—'} />
            </View>
            {nextWater != null && <Text style={styles.nextWater}>{t.points.nextWater(formatDistance(nextWater))}</Text>}
            <View style={styles.row}>
              {!following && (
                <Pressable style={[styles.button, styles.secondary]} onPress={() => setFollow(true)}>
                  <Text style={styles.secondaryText}>{t.follow.showMe}</Text>
                </Pressable>
              )}
              {rec.status === 'idle' ? (
                <Pressable style={[styles.button, styles.secondary]} onPress={startRecording}>
                  <Text style={styles.secondaryText}>{t.follow.alsoRecord}</Text>
                </Pressable>
              ) : (
                rec.status === 'recording' && <Text style={styles.recording}>{t.follow.recording}</Text>
              )}
              <Pressable style={[styles.button, styles.primary]} onPress={() => router.back()}>
                <Text style={styles.primaryText}>{t.common.finish}</Text>
              </Pressable>
            </View>
          </>
        )}
      </View>
    </View>
  );
}

/** "⛔ Yol kapalı bildirildi (2 gün önce)": yolu kullanılmaz yapan uyarılar, yürümeye başlamadan görülsün. */
function SeriousConditions({ trailId }: { trailId: string }) {
  const state = useConditions(trailId);
  if (state?.status !== 'done') return null; // internetsiz takipte gösterilmez
  const serious = groupConditions(state.items).filter((g) => isSerious(g.type));
  if (serious.length === 0) return null;
  const now = state.loadedAt;
  return (
    <View style={[styles.banner, styles.bannerDanger]} accessibilityRole="alert">
      {serious.map((g) => (
        <Text key={g.type} style={[styles.bannerText, styles.bannerTextStrong, styles.bannerDangerText]}>
          {conditionEmoji(g.type)}{' '}
          {t.conditions.followWarning(t.conditions.types[g.type], timeAgo(g.latest.createdAt, now, t.conditions))}
          {g.latest.note ? ` · “${g.latest.note}”` : ''}
        </Text>
      ))}
    </View>
  );
}

function StatusBanner(props: {
  error: string | null;
  progress: Progress | null;
  here: LatLon | null;
  onRouteOnce: boolean;
  offRoute: boolean;
  finished: boolean;
}) {
  const { error, progress, here } = props;
  let text: string;
  let tone: 'info' | 'ok' | 'warn' = 'info';

  if (error) {
    text = error;
    tone = 'warn';
  } else if (!progress || !here) {
    text = t.follow.waitingForLocation;
  } else if (props.finished) {
    text = t.follow.completed;
    tone = 'ok';
  } else if (props.offRoute) {
    text = t.follow.offRoute(
      formatDistance(progress.distanceToRoute),
      directionName(here, progress.nearest, t.follow.directions),
    );
    tone = 'warn';
  } else if (!props.onRouteOnce) {
    text = t.follow.toRoute(
      formatDistance(progress.distanceToRoute),
      directionName(here, progress.nearest, t.follow.directions),
    );
  } else {
    text = t.follow.onRoute;
    tone = 'ok';
  }

  return (
    <View
      style={[styles.banner, tone === 'ok' && styles.bannerOk, tone === 'warn' && styles.bannerWarn]}
      accessibilityLiveRegion="polite"
    >
      <Text style={[styles.bannerText, tone !== 'info' && styles.bannerTextStrong]}>{text}</Text>
    </View>
  );
}

/** Çizgiyi bulunduğum yerden ikiye böler: yürünen ve kalan. */
function splitAt(route: Route | null, progress: Progress | null) {
  if (!route) return { done: [], rest: [] };
  if (!progress) return { done: [], rest: route.points };
  const index = route.cumulative.findIndex((d) => d > progress.alongMeters);
  if (index === -1) return { done: route.points, rest: [] };
  return {
    done: [...route.points.slice(0, index), progress.nearest],
    rest: [progress.nearest, ...route.points.slice(index)],
  };
}

function Stat({ label, value }: { label: string; value: string }) {
  return (
    <View style={styles.stat}>
      <Text style={styles.statValue}>{value}</Text>
      <Text style={styles.statLabel}>{label}</Text>
    </View>
  );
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
  voice: { fontSize: 20, paddingLeft: 12 },
  banner: { backgroundColor: colors.card, borderRadius: 14, padding: 12, ...shadow(4) },
  bannerOk: { backgroundColor: colors.successBackground },
  bannerWarn: { backgroundColor: colors.dangerBackground },
  bannerDanger: { backgroundColor: colors.dangerBackground, marginTop: 8 },
  bannerDangerText: { color: colors.danger },
  bannerText: { fontSize: 15, color: colors.text },
  bannerTextStrong: { fontWeight: '700' },
  panel: {
    position: 'absolute',
    left: 12,
    right: 12,
    bottom: MAP_ATTRIBUTION_HEIGHT + 4,
    backgroundColor: colors.card,
    borderRadius: 16,
    padding: 16,
    gap: 12,
    ...shadow(6),
  },
  stats: { flexDirection: 'row' },
  stat: { flex: 1, alignItems: 'center' },
  statValue: { fontSize: 20, fontWeight: '700', color: colors.text, fontVariant: ['tabular-nums'] },
  statLabel: { fontSize: 12, color: colors.muted, marginTop: 2, textAlign: 'center' },
  nextWater: { fontSize: 14, color: colors.text, textAlign: 'center' },
  row: { flexDirection: 'row', alignItems: 'center', gap: 8, justifyContent: 'flex-end' },
  button: { height: 44, borderRadius: 22, paddingHorizontal: 16, alignItems: 'center', justifyContent: 'center' },
  primary: { backgroundColor: colors.primary, minWidth: 96 },
  primaryText: { color: '#fff', fontSize: 16, fontWeight: '700' },
  secondary: { borderWidth: 1, borderColor: colors.border },
  secondaryText: { color: colors.primaryDark, fontSize: 14, fontWeight: '600' },
  recording: { flex: 1, color: colors.danger, fontWeight: '700' },
}));
