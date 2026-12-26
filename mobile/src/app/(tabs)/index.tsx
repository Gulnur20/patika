import { router, useFocusEffect, useLocalSearchParams } from 'expo-router';
import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { ActivityIndicator, Pressable, ScrollView, StyleSheet, Text, View } from 'react-native';
import type MapView from 'react-native-maps';
import { Marker, Polyline, type Region } from 'react-native-maps';
import { useSafeAreaInsets } from 'react-native-safe-area-context';

import { MAP_ATTRIBUTION_HEIGHT, OsmMap } from '@/components/OsmMap';
import { PointMarkers } from '@/components/PointMarkers';
import { SnapshotMarker } from '@/components/SnapshotMarker';
import { TrailSearch } from '@/components/TrailSearch';
import { TrailCard } from '@/components/trailCard/TrailCard';
import { openConditions } from '@/components/trailCard/TrailCardSummaries';
import { useAuth } from '@/features/auth/store';
import { offlineTrails, useOfflineTrails } from '@/features/offline/store';
import { useTrailPhotos } from '@/features/photos/store';
import { useTrailPoints } from '@/features/points/store';
import { conditionEmoji, isSerious } from '@/features/conditions/conditionText';
import { useConditions } from '@/features/conditions/store';
import { distanceMeters } from '@/features/recording/metrics';
import { clusterLabel, clusterPoints, isSameSpot, NO_CLUSTER_BELOW_DELTA } from '@/features/trails/clusters';
import { buildElevationProfile, type ProfilePoint } from '@/features/trails/elevationProfile';
import { api, type Difficulty, type TrailFeature, type TrailSummary } from '@/lib/api';
import { DIFFICULTIES, difficultyColor, difficultyLabel } from '@/lib/difficulty';
import { t, useLanguage } from '@/lib/i18n';
import { colors, ROUTE_COLOR, shadow, themed, useAccent, useThemeScheme } from '@/lib/theme';
import { useCurrentLocation, type Coords } from '@/lib/useCurrentLocation';

// Konum izni verilmezse haritayı Muğla merkezde açıyoruz.
const MUGLA: Coords = { latitude: 37.2153, longitude: 28.3636 };
const ZOOM = { latitudeDelta: 0.18, longitudeDelta: 0.18 }; // ~20 km'lik alan
const RADIUS_KM = 10;

type Search =
  | { status: 'loading' }
  | { status: 'error'; message: string }
  | { status: 'done'; trails: TrailSummary[]; total: number };

/** Haritadaki bir rota işareti: yakındaki aramadan ya da (internet yokken) telefondaki rotalardan. */
type MapTrail = { id: string; title: string; difficulty: Difficulty; latitude: number; longitude: number; pick: () => void };

/** Hangi arama için gelen sonuç olduğunu bilmek için cevabı arama anahtarıyla saklıyoruz. */
type SearchResult = { key: string; search: Search };

export default function ExploreScreen() {
  // Tema değişince bu ekran yeniden çizilsin (bkz. lib/theme.ts). Yazılı işaretler dondurulduğu için
  // anahtarlarına temayı katıyoruz: renk değişince yeni renkle yeniden çizilirler.
  const look = `${useThemeScheme()}:${useAccent()}`;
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
  const [zoom, setZoom] = useState(ZOOM); // kümeleme için haritanın ne kadar alanı gösterdiği
  const [spot, setSpot] = useState<MapTrail[] | null>(null); // aynı noktadan başlayan rotalar listesi

  const session = useAuth();
  const offline = useOfflineTrails();
  const photos = useTrailPhotos(selected?.id ?? null);
  const trailConditions = useConditions(selected?.id ?? null);
  const points = useTrailPoints(selected?.id ?? null);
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
      .searchNearby({ ...center, radiusKm: RADIUS_KM, difficulties: difficulty ? [difficulty] : undefined, pageSize: 200 })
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
    setSpot(null);
    setSelected(null);
    setPath(null);
    setScrubPoint(null);
  }

  // İşaretler: internet varsa yakındaki arama, yoksa telefona indirilmiş rotalar.
  const mapTrails: MapTrail[] = useMemo(() => {
    if (search.status === 'done')
      return search.trails.map((trail) => ({
        id: trail.id,
        title: trail.title,
        difficulty: trail.difficulty,
        latitude: trail.startLatitude,
        longitude: trail.startLongitude,
        pick: () => void select(trail),
      }));
    if (search.status === 'error')
      return offline.trails.map((trail) => ({
        id: `offline-${trail.id}`,
        title: trail.title,
        difficulty: trail.difficulty,
        latitude: trail.startLatitude,
        longitude: trail.startLongitude,
        pick: () => void selectOffline(trail.id),
      }));
    return [];
    // select/selectOffline her çizimde yeni ama aynı işi yapıyor; sadece veriler değişince yeniden hesapla.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [search, offline.trails]);

  // Uzaktan bakınca yakın başlangıçlar tek balon olur (bkz. features/trails/clusters.ts).
  const markers = useMemo(
    () => clusterPoints(mapTrails, (m) => m, (m) => m.id, zoom),
    [mapTrails, zoom],
  );

  /** Kümeye dokununca: yaklaş; rotalar aynı noktadansa (ya da zaten çok yakındaysak) liste göster. */
  function openCluster(items: MapTrail[], bounds: { south: number; west: number; north: number; east: number }) {
    if (isSameSpot(bounds) || zoom.latitudeDelta < NO_CLUSTER_BELOW_DELTA * 2) {
      setSpot(items);
      return;
    }
    mapRef.current?.fitToCoordinates(
      [
        { latitude: bounds.south, longitude: bounds.west },
        { latitude: bounds.north, longitude: bounds.east },
      ],
      { edgePadding: { top: 260, right: 60, bottom: 160, left: 60 }, animated: true },
    );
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
          setZoom({ latitudeDelta: r.latitudeDelta, longitudeDelta: r.longitudeDelta });
        }}
        onPress={clearSelection}
      >
        {markers.map((m) =>
          m.kind === 'single' ? (
            <Marker
              key={m.key}
              coordinate={{ latitude: m.latitude, longitude: m.longitude }}
              pinColor={difficultyColor[m.item.difficulty]}
              onPress={(e) => {
                e.stopPropagation();
                setSpot(null);
                m.item.pick();
              }}
            />
          ) : (
            <SnapshotMarker
              key={`${m.key}-${m.items.length}-${look}`} // sayı ya da renk değişince balon yeniden çizilsin
              coordinate={{ latitude: m.latitude, longitude: m.longitude }}
              anchor={{ x: 0.5, y: 0.5 }}
              accessibilityLabel={t.map.clusterA11y(m.items.length)}
              onPress={(e) => {
                e.stopPropagation();
                openCluster(m.items, m.bounds);
              }}
            >
              <View style={[styles.cluster, m.items.length >= 10 && styles.clusterLarge]}>
                <Text style={styles.clusterText}>{clusterLabel(m.items.length)}</Text>
              </View>
            </SnapshotMarker>
          ),
        )}
        {line.length > 1 && <Polyline coordinates={line} strokeColor={ROUTE_COLOR} strokeWidth={5} />}
        <PointMarkers points={points} look={look} />
        {/* Fotoğrafın çekildiği yer (konumu bilinenler). Dokununca tam ekran açılır. */}
        {photos?.status === 'done' &&
          photos.photos.map((photo, index) =>
            photo.latitude != null && photo.longitude != null ? (
              <SnapshotMarker
                key={`${photo.id}-${look}`}
                coordinate={{ latitude: photo.latitude, longitude: photo.longitude }}
                anchor={{ x: 0.5, y: 0.5 }}
                zIndex={5}
                onPress={(e) => {
                  e.stopPropagation();
                  openPhoto(index);
                }}
              >
                <View style={styles.photoMarker}>
                  <Text style={styles.photoMarkerText}>📷</Text>
                </View>
              </SnapshotMarker>
            ) : null,
          )}
        {/* Yol uyarısının bildirildiği yer (konumlu olanlar). Dokununca yol durumu ekranı açılır. */}
        {selected &&
          trailConditions?.status === 'done' &&
          trailConditions.items.map((c) =>
            c.latitude != null && c.longitude != null ? (
              <SnapshotMarker
                key={`${c.id}-${look}`}
                coordinate={{ latitude: c.latitude, longitude: c.longitude }}
                anchor={{ x: 0.5, y: 0.5 }}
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
              </SnapshotMarker>
            ) : null,
          )}
        {scrubPoint && (
          <Marker coordinate={scrubPoint} anchor={{ x: 0.5, y: 0.5 }} zIndex={10}>
            <View style={styles.scrubDot} />
          </Marker>
        )}
      </OsmMap>

      {/* Üstte sadece arama, zorluk seçimi ve küçük bir durum etiketi: harita görünsün. */}
      <View style={[styles.top, { top: insets.top + 12 }]}>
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

        {/* Durum etiketi ("23 rota · 10 km içinde"); harita başka yere kaydırılınca "Bu bölgede ara" olur. */}
        {!searchOpen &&
          (movedAway ? (
            <Pressable style={styles.pill} onPress={() => mapCenter && setChosenCenter(mapCenter)}>
              <Text style={styles.searchHereText}>{t.map.searchHere}</Text>
            </Pressable>
          ) : (
            <SearchStatus search={search} onRetry={() => setReloadKey((k) => k + 1)} />
          ))}
      </View>

      {spot && !selected && <SpotList trails={spot} onClose={() => setSpot(null)} />}

      {!selected && !spot && !searchOpen && (
        <Pressable
          style={({ pressed }) => [styles.planButton, styles.longTrailsButton, pressed && { opacity: 0.85 }]}
          onPress={() => router.push('/long-trails')}
          accessibilityRole="button"
        >
          <Text style={styles.planText}>{t.longTrails.open}</Text>
        </Pressable>
      )}

      {!selected && !spot && !searchOpen && (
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
          points={points}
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

/** Aynı noktadan başlayan rotalar (ör. bir parkurun etapları): yaklaşmak ayırmadığı için listeden seçilir. */
function SpotList({ trails, onClose }: { trails: MapTrail[]; onClose: () => void }) {
  return (
    <View style={styles.spotCard}>
      <View style={styles.row}>
        <Text style={styles.spotTitle}>{t.map.spotTitle(trails.length)}</Text>
        <Pressable onPress={onClose} hitSlop={12} accessibilityRole="button" accessibilityLabel={t.common.close}>
          <Text style={styles.spotClose}>✕</Text>
        </Pressable>
      </View>
      <ScrollView style={styles.spotList}>
        {trails.map((trail) => (
          <Pressable
            key={trail.id}
            onPress={() => {
              onClose();
              trail.pick();
            }}
            style={({ pressed }) => [styles.spotRow, pressed && { opacity: 0.6 }]}
            accessibilityRole="button"
          >
            <View style={[styles.spotDot, { backgroundColor: difficultyColor[trail.difficulty] }]} />
            <Text style={styles.spotName} numberOfLines={1}>
              {trail.title}
            </Text>
            <Text style={styles.spotChevron}>›</Text>
          </Pressable>
        ))}
      </ScrollView>
    </View>
  );
}

function SearchStatus({ search, onRetry }: { search: Search; onRetry: () => void }) {
  if (search.status === 'loading') {
    return (
      <View style={[styles.pill, styles.row]}>
        <ActivityIndicator size="small" color={colors.primary} />
        <Text style={styles.pillText}>  {t.map.searching}</Text>
      </View>
    );
  }
  if (search.status === 'error') {
    return (
      <Pressable onPress={onRetry} style={[styles.pill, styles.pillError]}>
        <Text style={[styles.pillText, { color: colors.warning }]} numberOfLines={2}>
          {search.message}
        </Text>
        <Text style={[styles.pillText, { color: colors.primaryDark, fontWeight: '700' }]}>{t.common.retry}</Text>
      </Pressable>
    );
  }
  return (
    <View style={styles.pill}>
      <Text style={styles.pillText}>
        {search.total === 0 ? t.map.noneNearby(RADIUS_KM) : t.map.found(RADIUS_KM, search.total)}
      </Text>
    </View>
  );
}

function Chip({ label, active, onPress }: { label: string; active: boolean; onPress: () => void }) {
  return (
    <Pressable onPress={onPress} style={[styles.chip, active && styles.chipActive]}>
      <Text style={[styles.chipText, active && styles.chipTextActive]}>{label}</Text>
    </Pressable>
  );
}

const floating = shadow(4); // haritanın üstündeki kutular

const styles = themed(() => StyleSheet.create({
  container: { flex: 1, backgroundColor: colors.background },
  top: { position: 'absolute', left: 12, right: 12, gap: 8 },
  row: { flexDirection: 'row', alignItems: 'center' },
  // Küçük yuvarlak etiket: durum ya da "Bu bölgede ara".
  pill: {
    alignSelf: 'center',
    backgroundColor: colors.card,
    borderRadius: 16,
    paddingHorizontal: 14,
    paddingVertical: 6,
    ...floating,
  },
  pillError: { alignItems: 'center', maxWidth: '90%' },
  pillText: { fontSize: 13, color: colors.muted },
  chips: { flexDirection: 'row', gap: 8 },
  chip: { backgroundColor: colors.card, borderRadius: 18, paddingHorizontal: 14, paddingVertical: 7, ...floating },
  chipActive: { backgroundColor: colors.primary },
  chipText: { fontSize: 14, color: colors.text, fontWeight: '600' },
  chipTextActive: { color: '#fff' },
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
    ...floating,
  },
  longTrailsButton: { left: 16, right: undefined },
  planText: { fontSize: 15, fontWeight: '700', color: colors.primaryDark },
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
  cluster: {
    minWidth: 34,
    height: 34,
    borderRadius: 17,
    paddingHorizontal: 6,
    backgroundColor: colors.primary,
    borderWidth: 3,
    borderColor: '#fff',
    alignItems: 'center',
    justifyContent: 'center',
  },
  clusterLarge: { minWidth: 42, height: 42, borderRadius: 21 },
  clusterText: { color: '#fff', fontSize: 14, fontWeight: '700' },
  spotCard: {
    position: 'absolute',
    left: 12,
    right: 12,
    bottom: MAP_ATTRIBUTION_HEIGHT + 4,
    backgroundColor: colors.card,
    borderRadius: 16,
    padding: 16,
    gap: 8,
    ...shadow(6),
  },
  spotTitle: { flex: 1, fontSize: 17, fontWeight: '700', color: colors.text },
  spotClose: { fontSize: 18, color: colors.muted, paddingLeft: 12 },
  spotList: { maxHeight: 260 },
  spotRow: { flexDirection: 'row', alignItems: 'center', gap: 10, paddingVertical: 10 },
  spotDot: { width: 12, height: 12, borderRadius: 6 },
  spotName: { flex: 1, fontSize: 15, color: colors.text },
  spotChevron: { fontSize: 22, color: colors.muted },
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
