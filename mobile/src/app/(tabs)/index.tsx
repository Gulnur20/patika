import { router, useFocusEffect, useLocalSearchParams } from 'expo-router';
import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { ActivityIndicator, Alert, Pressable, StyleSheet, Text, View } from 'react-native';
import type MapView from 'react-native-maps';
import { Marker, Polyline, type Region } from 'react-native-maps';
import { useSafeAreaInsets } from 'react-native-safe-area-context';

import { ElevationChart } from '@/components/ElevationChart';
import { MAP_ATTRIBUTION_HEIGHT, OsmMap } from '@/components/OsmMap';
import { PhotoStrip } from '@/components/PhotoStrip';
import { Stars } from '@/components/Stars';
import { TrailWeather } from '@/components/TrailWeather';
import { TrailSearch } from '@/components/TrailSearch';
import { useAuth } from '@/features/auth/store';
import { favorites, useIsFavorite } from '@/features/favorites/store';
import { offlineTrails, useOfflineStatus, useOfflineTrails, type OfflineTrail } from '@/features/offline/store';
import { useTrailPhotos, type PhotosState } from '@/features/photos/store';
import { recordLines } from '@/features/records/recordText';
import { useReviews } from '@/features/reviews/store';
import { conditionEmoji, groupConditions, isSerious, timeAgo } from '@/features/conditions/conditionText';
import { useConditions } from '@/features/conditions/store';
import { distanceMeters } from '@/features/recording/metrics';
import { buildElevationProfile, type ElevationProfile, type ProfilePoint } from '@/features/trails/elevationProfile';
import { shareTrailGpx } from '@/features/trails/shareGpx';
import { api, type Difficulty, type TrailFeature, type TrailSummary } from '@/lib/api';
import { DIFFICULTIES, difficultyColor, difficultyLabel } from '@/lib/difficulty';
import { formatBytes, formatDecimal, formatDistance, formatElevation, formatMinutes } from '@/lib/format';
import { t, useLanguage } from '@/lib/i18n';
import { openProfile } from '@/lib/navigation';
import { colors, ROUTE_COLOR, themed, useThemeScheme } from '@/lib/theme';
import { useCurrentLocation, type Coords } from '@/lib/useCurrentLocation';

// Konum izni verilmezse haritayı Muğla merkezde açıyoruz.
const MUGLA: Coords = { latitude: 37.2153, longitude: 28.3636 };
const ZOOM = { latitudeDelta: 0.18, longitudeDelta: 0.18 }; // ~20 km'lik alan
const RADIUS_KM = 10;

type Search =
  | { status: 'loading' }
  | { status: 'error'; message: string }
  | { status: 'done'; trails: TrailSummary[]; total: number };

/** Hangi arama için gelen sonuç olduğunu bilmek için cevabı arama anahtarıyla saklıyoruz. */
type SearchResult = { key: string; search: Search };

export default function ExploreScreen() {
  useThemeScheme(); // tema değişince bu ekran yeniden çizilsin (bkz. lib/theme.ts)
  useLanguage(); // dil değişince de (bkz. lib/i18n.ts)
  const location = useCurrentLocation();
  const mapRef = useRef<MapView>(null);
  const insets = useSafeAreaInsets();
  const params = useLocalSearchParams<{ trailId?: string; at?: string }>();

  const [chosenCenter, setChosenCenter] = useState<Coords | null>(null); // "Bu bölgede ara" ile seçilen
  const [mapCenter, setMapCenter] = useState<Coords | null>(null); // haritanın şu an gösterdiği yer
  const [difficulty, setDifficulty] = useState<Difficulty | null>(null);
  const [result, setResult] = useState<SearchResult | null>(null);
  const [reloadKey, setReloadKey] = useState(0);
  const [selected, setSelected] = useState<TrailSummary | null>(null);
  const [path, setPath] = useState<TrailFeature | null>(null);
  const [scrubPoint, setScrubPoint] = useState<ProfilePoint | null>(null); // profilde parmağın olduğu yer
  const [searchOpen, setSearchOpen] = useState(false); // isim aramasının sonuç listesi açık mı
  const lastRegion = useRef<Region | null>(null); // planlama ekranı aynı yerden açılsın

  const session = useAuth();
  const offline = useOfflineTrails();
  const photos = useTrailPhotos(selected?.id ?? null);
  const trailConditions = useConditions(selected?.id ?? null);
  // Kendi rotasıysa fotoğraf ekleyip silebilir.
  const isMine = session.status === 'signedIn' && selected?.ownerUserName === session.user.userName;

  // Aramanın merkezi: kullanıcı başka bölge seçtiyse orası, yoksa konumu, izin yoksa Muğla.
  const center: Coords | null =
    chosenCenter ??
    (location.status === 'ready' ? location.coords : location.status === 'loading' ? null : MUGLA);

  // Konum bulununca haritayı oraya kaydır (kullanıcı başka bölge seçmediyse).
  useEffect(() => {
    if (location.status === 'ready' && !chosenCenter) {
      mapRef.current?.animateToRegion({ ...location.coords, ...ZOOM }, 600);
    }
  }, [location, chosenCenter]);

  // Sekmeye her dönüldüğünde listeyi tazele (ör. yeni rota kaydedildiyse).
  useFocusEffect(useCallback(() => setReloadKey((k) => k + 1), []));

  // Arama: merkez, filtre veya tazeleme değişince. Sonuç gelene kadar "aranıyor" gösterilir.
  const searchKey = center ? `${center.latitude},${center.longitude}|${difficulty}|${reloadKey}` : null;
  const search: Search = useMemo(
    () => (result && result.key === searchKey ? result.search : { status: 'loading' }),
    [result, searchKey],
  );

  useEffect(() => {
    if (!center || !searchKey) return;
    let cancelled = false;
    api
      .searchNearby({ ...center, radiusKm: RADIUS_KM, difficulties: difficulty ? [difficulty] : undefined, pageSize: 50 })
      .then((r) => {
        if (!cancelled) setResult({ key: searchKey, search: { status: 'done', trails: r.items, total: r.totalCount } });
      })
      .catch((e: Error) => {
        if (!cancelled) setResult({ key: searchKey, search: { status: 'error', message: e.message } });
      });
    return () => {
      cancelled = true;
    };
    // searchKey; merkez, filtre ve tazeleme sayacını zaten içeriyor.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [searchKey]);

  // Kaydet ya da Geçmiş ekranından bir rotayla gelindiyse o rotayı bir kez seç.
  // Rotayı doğrudan id ile çekiyoruz: gizli ya da uzaktaki rotalar yakındaki aramada çıkmaz.
  // "at" aynı rotaya ikinci kez gelindiğinde de tetiklensin diye.
  const shownRequest = useRef<string | null>(null);
  useEffect(() => {
    if (!params.trailId) return;
    const request = `${params.trailId}|${params.at ?? ''}`;
    if (request === shownRequest.current) return;
    shownRequest.current = request;
    const id = params.trailId;
    api
      .getTrail(id)
      // İnternet yoksa telefondaki kopya (Geçmiş'teki "Telefondaki rotalar"dan gelindiyse).
      .catch(async (e: unknown) => (await offlineTrails.get(id))?.details ?? Promise.reject(e))
      .then((found) => select({ ...found, distanceFromYouMeters: null }))
      .catch(() => {}); // rota silinmiş olabilir; harita normal açılır
  }, [params.trailId, params.at]);

  async function select(trail: TrailSummary) {
    setSelected(trail);
    setPath(null);
    setScrubPoint(null);
    try {
      // Çizgi sonradan değişmiyor: telefonda varsa onu kullan (internetsiz de, beklemeden açılır).
      const feature = (await offlineTrails.get(trail.id))?.path ?? (await api.getTrailPath(trail.id));
      setPath(feature);
      const [west, south, east, north] = feature.bbox;
      mapRef.current?.fitToCoordinates(
        [
          { latitude: south, longitude: west },
          { latitude: north, longitude: east },
        ],
        // Alttaki kart, yükseklik profili varsa daha uzun: rota kartın arkasında kalmasın.
        // Fotoğraf şeridi için ~80 px, "Bu rotayı yürü" düğmesi için ~50 px, hava durumu için ~70 px,
        // yorum satırı için ~30 px pay.
        {
          edgePadding: { top: 220, right: 50, bottom: (trail.hasElevation ? 380 : 260) + 80 + 50 + 70 + 30, left: 50 },
          animated: true,
        },
      );
    } catch {
      // Çizgi gelmese de kart bilgileri gösterilmeye devam eder.
    }
  }

  /** İnternet yokken: rotanın bilgileri telefondaki kopyadan. */
  async function selectOffline(trailId: string) {
    const saved = await offlineTrails.get(trailId);
    if (saved) void select({ ...saved.details, distanceFromYouMeters: null });
  }

  function openPhoto(index: number) {
    if (!selected) return;
    router.push({
      pathname: '/photos',
      params: { trailId: selected.id, index: String(index) },
    });
  }

  /** Rota planlama: harita şu an neredeyse orada açılır. Kaydetmek için hesap gerekli. */
  function openPlanner() {
    if (session.status !== 'signedIn') {
      router.push('/login');
      return;
    }
    const r = lastRegion.current ?? { ...(center ?? MUGLA), ...ZOOM };
    router.push({
      pathname: '/plan',
      params: {
        lat: String(r.latitude),
        lon: String(r.longitude),
        latDelta: String(r.latitudeDelta),
        lonDelta: String(r.longitudeDelta),
      },
    });
  }

  function clearSelection() {
    setSelected(null);
    setPath(null);
    setScrubPoint(null);
  }

  // GeoJSON [boylam, enlem] → haritanın beklediği { latitude, longitude }
  const line = useMemo(
    () => path?.geometry.coordinates.map(([lon, lat]) => ({ latitude: lat, longitude: lon })) ?? [],
    [path],
  );

  // İrtifası olan rotada yükseklik profili (OSM rotaları ve telefonla kaydedilenler).
  const profile = useMemo(() => (path ? buildElevationProfile(path.geometry.coordinates) : null), [path]);

  // Harita aramanın merkezinden epey kaydırıldıysa "Bu bölgede ara" düğmesini göster.
  const movedAway = center && mapCenter && distanceMeters(center, mapCenter) > (RADIUS_KM * 1000) / 3;

  return (
    <View style={styles.container}>
      <OsmMap
        ref={mapRef}
        initialRegion={{ ...MUGLA, ...ZOOM }}
        onRegionChangeComplete={(r: Region) => {
          lastRegion.current = r;
          setMapCenter({ latitude: r.latitude, longitude: r.longitude });
        }}
        onPress={clearSelection}
      >
        {search.status === 'done' &&
          search.trails.map((trail) => (
            <Marker
              key={trail.id}
              coordinate={{ latitude: trail.startLatitude, longitude: trail.startLongitude }}
              pinColor={difficultyColor[trail.difficulty]}
              onPress={(e) => {
                e.stopPropagation();
                void select(trail);
              }}
            />
          ))}
        {/* İnternet yoksa yakındaki arama çalışmaz: telefona indirilmiş rotaları göster. */}
        {search.status === 'error' &&
          offline.trails.map((trail) => (
            <Marker
              key={`offline-${trail.id}`}
              coordinate={{ latitude: trail.startLatitude, longitude: trail.startLongitude }}
              pinColor={difficultyColor[trail.difficulty]}
              onPress={(e) => {
                e.stopPropagation();
                void selectOffline(trail.id);
              }}
            />
          ))}
        {line.length > 1 && <Polyline coordinates={line} strokeColor={ROUTE_COLOR} strokeWidth={5} />}
        {/* Fotoğrafın çekildiği yer (konumu bilinenler). Dokununca tam ekran açılır. */}
        {photos?.status === 'done' &&
          photos.photos.map((photo, index) =>
            photo.latitude != null && photo.longitude != null ? (
              <Marker
                key={photo.id}
                coordinate={{ latitude: photo.latitude, longitude: photo.longitude }}
                anchor={{ x: 0.5, y: 0.5 }}
                tracksViewChanges={false}
                zIndex={5}
                onPress={(e) => {
                  e.stopPropagation();
                  openPhoto(index);
                }}
              >
                <View style={styles.photoMarker}>
                  <Text style={styles.photoMarkerText}>📷</Text>
                </View>
              </Marker>
            ) : null,
          )}
        {/* Yol uyarısının bildirildiği yer (konumlu olanlar). Dokununca yol durumu ekranı açılır. */}
        {selected &&
          trailConditions?.status === 'done' &&
          trailConditions.items.map((c) =>
            c.latitude != null && c.longitude != null ? (
              <Marker
                key={c.id}
                coordinate={{ latitude: c.latitude, longitude: c.longitude }}
                anchor={{ x: 0.5, y: 0.5 }}
                tracksViewChanges={false}
                zIndex={6}
                accessibilityLabel={t.conditions.markerA11y(t.conditions.types[c.type])}
                onPress={(e) => {
                  e.stopPropagation();
                  openConditions(selected);
                }}
              >
                <View style={[styles.conditionMarker, isSerious(c.type) && styles.conditionMarkerSerious]}>
                  <Text style={styles.photoMarkerText}>{conditionEmoji(c.type)}</Text>
                </View>
              </Marker>
            ) : null,
          )}
        {scrubPoint && (
          <Marker coordinate={scrubPoint} anchor={{ x: 0.5, y: 0.5 }} zIndex={10}>
            <View style={styles.scrubDot} />
          </Marker>
        )}
      </OsmMap>

      <View style={[styles.top, { top: insets.top + 12 }]}>
        <View style={styles.card}>
          <Text style={styles.title}>Patika 🥾</Text>
          <SearchStatus search={search} onRetry={() => setReloadKey((k) => k + 1)} />
        </View>

        {/* İsimle arama: sonuca dokununca rota seçilir ve harita ona gider (uzakta olsa bile). */}
        <TrailSearch near={center} onPick={(picked) => void select(picked)} onOpenChange={setSearchOpen} />

        {/* Arama listesi açıkken bunlar listenin altına itilip yarım görünüyordu. */}
        {!searchOpen && (
          <View style={styles.chips}>
            <Chip label={t.map.all} active={difficulty === null} onPress={() => setDifficulty(null)} />
            {DIFFICULTIES.map((d) => (
              <Chip key={d} label={difficultyLabel[d]} active={difficulty === d} onPress={() => setDifficulty(d)} />
            ))}
          </View>
        )}

        {movedAway && !searchOpen && (
          <Pressable style={styles.searchHere} onPress={() => mapCenter && setChosenCenter(mapCenter)}>
            <Text style={styles.searchHereText}>{t.map.searchHere}</Text>
          </Pressable>
        )}
      </View>

      {!selected && !searchOpen && (
        <Pressable
          style={({ pressed }) => [styles.planButton, pressed && { opacity: 0.85 }]}
          onPress={openPlanner}
          accessibilityRole="button"
          accessibilityLabel={t.plan.openA11y}
        >
          <Text style={styles.planText}>{t.plan.open}</Text>
        </Pressable>
      )}

      {selected && (
        <TrailCard
          key={selected.id} // başka rotaya geçince profildeki seçim sıfırlansın
          trail={selected}
          profile={profile}
          photos={photos}
          isMine={isMine}
          signedIn={session.status === 'signedIn'}
          onOpenPhoto={openPhoto}
          onScrub={setScrubPoint}
          onClose={clearSelection}
        />
      )}
    </View>
  );
}

function SearchStatus({ search, onRetry }: { search: Search; onRetry: () => void }) {
  if (search.status === 'loading') {
    return (
      <View style={styles.row}>
        <ActivityIndicator size="small" color={colors.primary} />
        <Text style={styles.subtitle}>  {t.map.searching}</Text>
      </View>
    );
  }
  if (search.status === 'error') {
    return (
      <Pressable onPress={onRetry}>
        <Text style={[styles.subtitle, { color: colors.warning }]}>{search.message}</Text>
        <Text style={[styles.subtitle, { color: colors.primary, fontWeight: '600' }]}>{t.common.retry}</Text>
      </Pressable>
    );
  }
  return (
    <Text style={styles.subtitle}>
      {search.total === 0
        ? t.map.noneNearby(RADIUS_KM)
        : t.map.found(RADIUS_KM, search.total)}
    </Text>
  );
}

function Chip({ label, active, onPress }: { label: string; active: boolean; onPress: () => void }) {
  return (
    <Pressable onPress={onPress} style={[styles.chip, active && styles.chipActive]}>
      <Text style={[styles.chipText, active && styles.chipTextActive]}>{label}</Text>
    </Pressable>
  );
}

function TrailCard({
  trail,
  profile,
  photos,
  isMine,
  signedIn,
  onOpenPhoto,
  onScrub,
  onClose,
}: {
  trail: TrailSummary;
  profile: ElevationProfile | null;
  photos: PhotosState | null;
  isMine: boolean;
  /** Giriş yapılmışsa rotaya fotoğraf eklenebilir (kendi rotası olmasa da). */
  signedIn: boolean;
  onOpenPhoto: (index: number) => void;
  onScrub: (point: ProfilePoint | null) => void;
  onClose: () => void;
}) {
  return (
    <View style={styles.trailCard}>
      <View style={styles.row}>
        <Text style={styles.trailTitle} numberOfLines={2}>
          {trail.title}
        </Text>
        <FavoriteButton trailId={trail.id} />
        <GpxButton trailId={trail.id} />
        <Pressable onPress={onClose} hitSlop={12}>
          <Text style={styles.close}>✕</Text>
        </Pressable>
      </View>
      <Text style={styles.subtitle}>
        <Text style={{ color: difficultyColor[trail.difficulty], fontWeight: '700' }}>
          {difficultyLabel[trail.difficulty]}
        </Text>
        {trail.ownerUserName ? ' · ' : ''}
        {trail.ownerUserName ? (
          <Text
            style={styles.ownerLink}
            onPress={() => openProfile(trail.ownerUserName!)}
            accessibilityRole="link"
            accessibilityLabel={t.profile.openA11y(trail.ownerUserName)}
          >
            {trail.ownerUserName}
          </Text>
        ) : null}
        {trail.isPublic ? '' : ` · 🔒 ${t.common.private}`}
        {trail.distanceFromYouMeters != null ? ` · ${t.trail.away(formatDistance(trail.distanceFromYouMeters))}` : ''}
      </Text>
      {trail.isPlanned && <Text style={styles.plannedBadge}>📝 {t.plan.badge}</Text>}
      <View style={styles.stats}>
        <Stat label={t.trail.length} value={formatDistance(trail.distanceMeters)} />
        <Stat label={t.trail.climb} value={formatElevation(trail)} />
        {/* İrtifa bilinmiyorsa tahmin sadece mesafeden: yokuşlar hesaba katılmadı. */}
        <Stat
          label={trail.hasElevation ? t.trail.estimatedTime : t.trail.timeWithoutClimb}
          value={formatMinutes(trail.estimatedMinutes)}
        />
      </View>
      {isMine && !trail.isPlanned && trail.durationSeconds != null && (
        <RecordLine trailId={trail.id} durationSeconds={trail.durationSeconds} />
      )}
      <ReviewSummary trail={trail} isMine={isMine} />
      <ConditionSummary trail={trail} />
      <TrailWeather trailId={trail.id} estimatedMinutes={trail.estimatedMinutes} />
      <View style={styles.actions}>
        <Pressable
          style={({ pressed }) => [styles.followButton, pressed && { opacity: 0.85 }]}
          onPress={() => router.push({ pathname: '/follow', params: { trailId: trail.id } })}
          accessibilityRole="button"
        >
          <Text style={styles.followText}>{t.trail.walkThis}</Text>
        </Pressable>
        <OfflineButton trailId={trail.id} />
        <ListButton trail={trail} />
      </View>
      {profile && (
        <View style={styles.profile}>
          <ElevationChart profile={profile} onScrub={onScrub} />
        </View>
      )}
      <PhotoStrip trailId={trail.id} state={photos} canAdd={signedIn} onOpen={onOpenPhoto} />
    </View>
  );
}

/** Kendi yürüyüşümse ve bu rotayı daha önce de yürüdüysem: "🏁 3. kez · ⚡ 6 dk hızlı · 🏆". İlk kezse yer kaplamaz. */
function RecordLine({ trailId, durationSeconds }: { trailId: string; durationSeconds: number }) {
  const [lines, setLines] = useState<string[]>([]);

  useEffect(() => {
    let cancelled = false;
    api
      .getTrailRecord(trailId)
      .then((record) => !cancelled && setLines(recordLines(record, durationSeconds, t.personalRecord, formatMinutes)))
      .catch(() => {}); // internet yoksa göstermemek yeterli
    return () => {
      cancelled = true;
    };
  }, [trailId, durationSeconds]);

  if (lines.length === 0) return null;
  return (
    <Text style={styles.recordLine} numberOfLines={3}>
      {lines.join(' · ')}
    </Text>
  );
}

function openConditions(trail: TrailSummary) {
  router.push({ pathname: '/conditions', params: { trailId: trail.id, title: trail.title } });
}

/** Yol uyarıları: "⛔ Yol kapalı · 3 kişi · 2 gün önce" (en fazla 2 satır), yoksa "Durum bildir ›". */
function ConditionSummary({ trail }: { trail: TrailSummary }) {
  const state = useConditions(trail.id);
  if (state?.status !== 'done') return null; // yüklenirken ya da internet yokken yer kaplamasın

  const groups = groupConditions(state.items);
  const shown = groups.slice(0, 2);
  const now = state.loadedAt;

  return (
    <Pressable
      style={({ pressed }) => [styles.conditions, pressed && { opacity: 0.6 }]}
      onPress={() => openConditions(trail)}
      hitSlop={6}
      accessibilityRole="button"
    >
      {shown.map((g) => (
        <Text
          key={g.type}
          style={[styles.conditionLine, isSerious(g.type) && styles.conditionLineSerious]}
          numberOfLines={2}
        >
          {conditionEmoji(g.type)} {t.conditions.types[g.type]}
          {g.count > 1 ? ` · ${t.conditions.reporters(g.count)}` : ''} · {timeAgo(g.latest.createdAt, now, t.conditions)}
          {g.latest.note ? ` · “${g.latest.note}”` : ''}
        </Text>
      ))}
      <View style={styles.reviewRow}>
        <Text style={styles.reviewText}>{groups.length === 0 ? t.conditions.none : ''}</Text>
        <Text style={styles.reviewMore}>
          {groups.length > shown.length ? t.conditions.more(groups.length - shown.length) : t.conditions.open}
        </Text>
      </View>
    </Pressable>
  );
}

/** ★ 4,3 · 12 yorum ›: dokununca yorumlar ekranı (okuma, kendi yorumunu yazma). */
function ReviewSummary({ trail, isMine }: { trail: TrailSummary; isMine: boolean }) {
  const state = useReviews(trail.id);
  if (state?.status !== 'done') return null; // yüklenirken ya da internet yokken yer kaplamasın

  return (
    <Pressable
      style={({ pressed }) => [styles.reviewRow, pressed && { opacity: 0.6 }]}
      onPress={() =>
        router.push({ pathname: '/reviews', params: { trailId: trail.id, title: trail.title, mine: isMine ? '1' : '0' } })
      }
      hitSlop={6}
      accessibilityRole="button"
    >
      {state.averageRating != null ? (
        <>
          <Stars value={state.averageRating} size={15} />
          <Text style={styles.reviewText}>
            {t.reviews.summary(formatDecimal(state.averageRating), state.reviewCount)}
          </Text>
        </>
      ) : (
        <Text style={styles.reviewText}>{isMine ? t.reviews.none : t.reviews.noneBeFirst}</Text>
      )}
      <Text style={styles.reviewMore}>{t.reviews.more}</Text>
    </Pressable>
  );
}

/** ☆ / ★: rotayı "sonra yürürüm" diye kaydeder. Giriş yapılmamışsa önce giriş ekranı. */
function FavoriteButton({ trailId }: { trailId: string }) {
  const session = useAuth();
  const accountId = session.status === 'signedIn' ? session.user.id : null;
  const isFavorite = useIsFavorite(trailId, accountId);

  function onPress() {
    if (!accountId) {
      router.push('/login');
      return;
    }
    favorites.toggle(trailId).catch((e: Error) => Alert.alert(t.trail.favoriteFailed, e.message));
  }

  return (
    <Pressable
      onPress={onPress}
      disabled={accountId !== null && isFavorite === null} // durum sunucudan gelene kadar
      hitSlop={8}
      style={styles.favoriteButton}
      accessibilityRole="button"
      accessibilityState={{ selected: isFavorite === true }}
      accessibilityLabel={isFavorite ? t.trail.removeFavorite : t.trail.addFavorite}
    >
      <Text style={[styles.favoriteText, isFavorite && styles.favoriteTextActive]}>{isFavorite ? '★' : '☆'}</Text>
    </Pressable>
  );
}

/**
 * ⬇ İndir: rotayı ve çevresinin haritasını telefona kaydeder, dağda internetsiz de açılır.
 * İnerken yüzde gösterir; indirildiyse "✓ Telefonda" (dokununca boyutu, eksik kareleri tamamlama ve silme).
 */
function OfflineButton({ trailId }: { trailId: string }) {
  const status = useOfflineStatus(trailId);

  function download() {
    offlineTrails
      .download(trailId)
      .then((saved) => {
        if (saved.missingTiles > 0) {
          Alert.alert(
            t.offline.partialTitle,
            t.offline.partialBody(saved.missingTiles),
          );
        }
      })
      .catch((e: Error) => Alert.alert(t.offline.failed, e.message));
  }

  function showSaved(saved: OfflineTrail) {
    const missing = saved.missingTiles > 0 ? `\n\n${t.offline.missingTiles(saved.missingTiles)}` : '';
    Alert.alert(
      t.offline.savedTitle,
      t.offline.savedBody(formatBytes(saved.bytes)) + missing,
      [
        { text: t.common.delete, style: 'destructive', onPress: () => void offlineTrails.remove(trailId) },
        ...(saved.missingTiles > 0 ? [{ text: t.offline.downloadMissing, onPress: download }] : []),
        { text: t.common.ok, style: 'cancel' as const },
      ],
    );
  }

  const label =
    status.kind === 'downloading'
      ? status.progress.total > 0
        ? t.weather.percent(Math.floor((status.progress.done / status.progress.total) * 100))
        : '…'
      : status.kind === 'saved'
        ? status.trail.missingTiles > 0
          ? t.offline.incomplete
          : t.offline.saved
        : t.offline.download;

  return (
    <Pressable
      style={({ pressed }) => [styles.offlineButton, pressed && { opacity: 0.7 }]}
      onPress={() => (status.kind === 'saved' ? showSaved(status.trail) : download())}
      disabled={status.kind === 'downloading'}
      accessibilityRole="button"
      accessibilityLabel={
        status.kind === 'saved' ? t.offline.savedA11y : t.offline.downloadA11y
      }
    >
      {status.kind === 'downloading' && <ActivityIndicator size="small" color={colors.primary} />}
      <Text style={styles.offlineText}>{label}</Text>
    </Pressable>
  );
}

/** ＋ Liste: rotayı kendi listelerimden birine ekler ("Yaz rotaları"). Giriş yapılmamışsa önce giriş ekranı. */
function ListButton({ trail }: { trail: TrailSummary }) {
  const signedIn = useAuth().status === 'signedIn';
  return (
    <Pressable
      style={({ pressed }) => [styles.offlineButton, pressed && { opacity: 0.7 }]}
      onPress={() =>
        signedIn
          ? router.push({ pathname: '/add-to-list', params: { trailId: trail.id, title: trail.title } })
          : router.push('/login')
      }
      accessibilityRole="button"
      accessibilityLabel={t.lists.addA11y}
    >
      <Text style={styles.offlineText}>{t.lists.addButton}</Text>
    </Pressable>
  );
}

/** Rotayı GPX dosyası olarak paylaşır (başka yürüyüş uygulamalarında, GPS cihazlarında açılabilir). */
function GpxButton({ trailId }: { trailId: string }) {
  const [busy, setBusy] = useState(false);

  async function share() {
    setBusy(true);
    try {
      await shareTrailGpx(trailId);
    } catch (e) {
      Alert.alert(t.trail.gpxFailed, e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Pressable
      onPress={share}
      disabled={busy}
      hitSlop={8}
      style={styles.gpxButton}
      accessibilityRole="button"
      accessibilityLabel={t.trail.gpxShare}
    >
      {busy ? <ActivityIndicator size="small" color={colors.primary} /> : <Text style={styles.gpxText}>GPX ↗</Text>}
    </Pressable>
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

const shadow = { elevation: 4 }; // Android gölgesi

const styles = themed(() => StyleSheet.create({
  container: { flex: 1, backgroundColor: colors.background },
  top: { position: 'absolute', left: 12, right: 12, gap: 8 },
  card: { backgroundColor: colors.card, borderRadius: 14, paddingVertical: 12, paddingHorizontal: 16, ...shadow },
  row: { flexDirection: 'row', alignItems: 'center' },
  title: { fontSize: 20, fontWeight: '700', color: colors.text },
  subtitle: { fontSize: 14, color: colors.muted, marginTop: 4 },
  chips: { flexDirection: 'row', gap: 8 },
  chip: { backgroundColor: colors.card, borderRadius: 18, paddingHorizontal: 14, paddingVertical: 7, ...shadow },
  chipActive: { backgroundColor: colors.primary },
  chipText: { fontSize: 14, color: colors.text, fontWeight: '600' },
  chipTextActive: { color: '#fff' },
  searchHere: {
    alignSelf: 'center',
    backgroundColor: colors.card,
    borderRadius: 18,
    paddingHorizontal: 16,
    paddingVertical: 8,
    ...shadow,
  },
  searchHereText: { fontSize: 14, fontWeight: '600', color: colors.primaryDark },
  planButton: {
    position: 'absolute',
    right: 16,
    bottom: MAP_ATTRIBUTION_HEIGHT + 16,
    backgroundColor: colors.card,
    borderRadius: 22,
    paddingHorizontal: 18,
    height: 44,
    justifyContent: 'center',
    ...shadow,
  },
  planText: { fontSize: 15, fontWeight: '700', color: colors.primaryDark },
  ownerLink: { color: colors.primaryDark, fontWeight: '600' },
  recordLine: { fontSize: 13, color: colors.text, marginTop: 6 },
  plannedBadge: { fontSize: 13, color: colors.muted, marginTop: 4 },
  trailCard: {
    position: 'absolute',
    left: 12,
    right: 12,
    bottom: MAP_ATTRIBUTION_HEIGHT + 4, // haritanın kaynak yazısı altta görünür kalsın
    backgroundColor: colors.card,
    borderRadius: 16,
    padding: 16,
    gap: 6,
    elevation: 6,
  },
  trailTitle: { flex: 1, fontSize: 18, fontWeight: '700', color: colors.text },
  close: { fontSize: 18, color: colors.muted, paddingLeft: 12 },
  stats: { flexDirection: 'row', marginTop: 8 },
  stat: { flex: 1, alignItems: 'center' },
  statValue: { fontSize: 18, fontWeight: '700', color: colors.text },
  statLabel: { fontSize: 12, color: colors.muted, marginTop: 2 },
  profile: { marginTop: 10 },
  actions: { flexDirection: 'row', gap: 8, marginTop: 10 },
  followButton: {
    flex: 1,
    height: 40,
    borderRadius: 20,
    backgroundColor: colors.primary,
    alignItems: 'center',
    justifyContent: 'center',
  },
  followText: { color: '#fff', fontSize: 15, fontWeight: '700' },
  offlineButton: {
    minWidth: 104,
    height: 40,
    borderRadius: 20,
    borderWidth: 1,
    borderColor: colors.primary,
    flexDirection: 'row',
    gap: 6,
    alignItems: 'center',
    justifyContent: 'center',
    paddingHorizontal: 12,
  },
  offlineText: { color: colors.primaryDark, fontSize: 14, fontWeight: '700' },
  gpxButton: {
    minWidth: 64,
    alignItems: 'center',
    borderWidth: 1,
    borderColor: colors.border,
    borderRadius: 14,
    paddingHorizontal: 10,
    paddingVertical: 5,
    marginLeft: 8,
  },
  gpxText: { fontSize: 13, fontWeight: '700', color: colors.primaryDark },
  reviewRow: { flexDirection: 'row', alignItems: 'center', gap: 6, marginTop: 8 },
  reviewText: { flex: 1, fontSize: 14, color: colors.muted },
  reviewMore: { fontSize: 14, fontWeight: '700', color: colors.primaryDark },
  favoriteButton: { marginLeft: 8, paddingHorizontal: 4 },
  favoriteText: { fontSize: 24, lineHeight: 28, color: colors.muted },
  favoriteTextActive: { color: colors.warning },
  conditions: { marginTop: 4, gap: 4 },
  conditionLine: {
    fontSize: 14,
    fontWeight: '600',
    color: colors.warning,
    backgroundColor: colors.warningBackground,
    borderRadius: 8,
    paddingHorizontal: 8,
    paddingVertical: 5,
    overflow: 'hidden',
  },
  conditionLineSerious: { color: colors.danger, backgroundColor: colors.dangerBackground },
  conditionMarker: {
    width: 30,
    height: 30,
    borderRadius: 15,
    alignItems: 'center',
    justifyContent: 'center',
    backgroundColor: colors.warningBackground,
    borderWidth: 2,
    borderColor: colors.warning,
  },
  conditionMarkerSerious: { backgroundColor: colors.dangerBackground, borderColor: colors.danger },
  photoMarker: {
    width: 30,
    height: 30,
    borderRadius: 15,
    backgroundColor: '#fff',
    borderWidth: 2,
    borderColor: colors.primaryDark,
    alignItems: 'center',
    justifyContent: 'center',
  },
  photoMarkerText: { fontSize: 14 },
  // Haritada profildeki noktayı gösteren işaret (beyaz halkalı, ≥ 8 px).
  scrubDot: {
    width: 16,
    height: 16,
    borderRadius: 8,
    backgroundColor: colors.primaryDark,
    borderWidth: 3,
    borderColor: '#fff',
  },
}));
