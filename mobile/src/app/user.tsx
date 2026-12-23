import { router, Stack, useLocalSearchParams } from 'expo-router';
import { useCallback, useEffect, useState } from 'react';
import { ActivityIndicator, FlatList, Image, Pressable, ScrollView, StyleSheet, Text, View } from 'react-native';

import { Stars } from '@/components/Stars';
import { api, photoSource, type TrailList, type TrailSummary, type UserProfile } from '@/lib/api';
import { difficultyColor, difficultyLabel } from '@/lib/difficulty';
import { formatDistance } from '@/lib/format';
import { locale, t, useLanguage } from '@/lib/i18n';
import { showTrailOnMap } from '@/lib/navigation';
import { colors, shadow, themed, useThemeScheme } from '@/lib/theme';

const PAGE_SIZE = 20;

type State =
  | { status: 'loading' }
  | { status: 'error'; message: string; notFound: boolean }
  | {
      status: 'ready';
      profile: UserProfile;
      lists: TrailList[];
      trails: TrailSummary[];
      total: number;
      page: number;
      loadingMore: boolean;
    };

/** Profil ekranı modal; rotayı göstermek için hepsini kapatıp haritaya git. */
function openTrail(trailId: string) {
  router.dismissAll();
  showTrailOnMap(trailId);
}

/**
 * Bir kullanıcının herkese açık profili: toplamları, son fotoğrafları, son yorumları ve açık rotaları.
 * Sunucu sadece zaten herkese açık olanları gönderir (gizli rotalar ve e-posta hiç gelmez).
 */
export default function UserScreen() {
  useThemeScheme(); // tema değişince bu ekran yeniden çizilsin (bkz. lib/theme.ts)
  useLanguage(); // dil değişince de (bkz. lib/i18n.ts)
  const { name } = useLocalSearchParams<{ name: string }>();
  const [state, setState] = useState<State>({ status: 'loading' });
  const [attempt, setAttempt] = useState(0); // "Tekrar dene" bunu artırır

  useEffect(() => {
    let cancelled = false;
    Promise.all([
      api.getUserProfile(name),
      api.listUserTrails(name, 1, PAGE_SIZE),
      api.listUserLists(name).catch((): TrailList[] => []), // listeler açılmazsa profil yine görünsün
    ])
      .then(([profile, trails, lists]) => {
        if (cancelled) return;
        setState({
          status: 'ready',
          profile,
          lists,
          trails: trails.items,
          total: trails.totalCount,
          page: 1,
          loadingMore: false,
        });
      })
      .catch((e: unknown) => {
        if (cancelled) return;
        const notFound = typeof e === 'object' && e !== null && 'status' in e && e.status === 404;
        setState({ status: 'error', message: e instanceof Error ? e.message : String(e), notFound });
      });
    return () => {
      cancelled = true;
    };
  }, [name, attempt]);

  const loadMore = useCallback(() => {
    if (state.status !== 'ready' || state.loadingMore || state.trails.length >= state.total) return;
    const next = state.page + 1;
    setState({ ...state, loadingMore: true });
    api
      .listUserTrails(name, next, PAGE_SIZE)
      .then((page) =>
        setState((s) => {
          if (s.status !== 'ready') return s;
          const seen = new Set(s.trails.map((trail) => trail.id));
          return {
            ...s,
            trails: [...s.trails, ...page.items.filter((trail) => !seen.has(trail.id))],
            total: page.totalCount,
            page: next,
            loadingMore: false,
          };
        }),
      )
      .catch(() => setState((s) => (s.status === 'ready' ? { ...s, loadingMore: false } : s)));
  }, [name, state]);

  return (
    <>
      <Stack.Screen options={{ title: name }} />
      {state.status === 'loading' && <ActivityIndicator style={styles.loading} color={colors.primary} />}
      {state.status === 'error' && (
        <View style={styles.center}>
          <Text style={styles.text}>{state.notFound ? t.profile.notFound : state.message}</Text>
          {!state.notFound && (
            <Pressable
              onPress={() => {
                setState({ status: 'loading' });
                setAttempt((n) => n + 1);
              }}
              hitSlop={8}
            >
              <Text style={styles.link}>{t.common.retry}</Text>
            </Pressable>
          )}
        </View>
      )}
      {state.status === 'ready' && (
        <FlatList
          style={styles.container}
          contentContainerStyle={styles.content}
          data={state.trails}
          keyExtractor={(trail) => trail.id}
          renderItem={({ item }) => <TrailRow trail={item} />}
          onEndReached={loadMore}
          onEndReachedThreshold={0.5}
          ListHeaderComponent={<Header profile={state.profile} lists={state.lists} total={state.total} />}
          ListEmptyComponent={<Text style={[styles.muted, styles.padded]}>{t.profile.noTrails}</Text>}
          ListFooterComponent={
            state.loadingMore ? <ActivityIndicator style={styles.loading} color={colors.primary} /> : undefined
          }
        />
      )}
    </>
  );
}

function Header({ profile, lists, total }: { profile: UserProfile; lists: TrailList[]; total: number }) {
  const joined = new Date(profile.joinedAt).toLocaleDateString(locale(), { month: 'long', year: 'numeric' });
  return (
    <View style={styles.header}>
      <View style={styles.card}>
        <View style={styles.identity}>
          <View style={styles.avatar}>
            <Text style={styles.avatarText}>{profile.userName[0]?.toLocaleUpperCase(locale())}</Text>
          </View>
          <View style={styles.flex}>
            <Text style={styles.name}>{profile.userName}</Text>
            <Text style={styles.muted}>{t.profile.joined(joined)}</Text>
          </View>
        </View>
        <View style={styles.totals}>
          <Total label={t.profile.walks} value={String(profile.walkCount)} />
          <Total label={t.profile.distance} value={formatDistance(profile.totalDistanceMeters)} />
          <Total label={t.profile.reviews} value={String(profile.reviewCount)} />
          <Total label={t.profile.photos} value={String(profile.photoCount)} />
        </View>
      </View>

      {profile.recentPhotos.length > 0 && (
        <View style={styles.section}>
          <Text style={styles.sectionTitle}>{t.profile.recentPhotos}</Text>
          <ScrollView horizontal showsHorizontalScrollIndicator={false} contentContainerStyle={styles.photoRow}>
            {profile.recentPhotos.map((photo) => (
              <Pressable
                key={photo.id}
                onPress={() => openTrail(photo.trailId)}
                accessibilityRole="imagebutton"
                accessibilityLabel={t.common.showOnMap}
              >
                <Image source={photoSource(photo.thumbnailUrl)} style={styles.thumb} />
              </Pressable>
            ))}
          </ScrollView>
        </View>
      )}

      {profile.recentReviews.length > 0 && (
        <View style={styles.section}>
          <Text style={styles.sectionTitle}>{t.profile.recentReviews}</Text>
          {profile.recentReviews.map((review) => (
            <Pressable
              key={review.trailId}
              onPress={() => openTrail(review.trailId)}
              style={({ pressed }) => [styles.card, styles.review, pressed && { opacity: 0.7 }]}
              accessibilityRole="button"
            >
              <View style={styles.reviewTop}>
                <Text style={styles.reviewTrail} numberOfLines={1}>
                  {review.trailTitle}
                </Text>
                <Stars value={review.rating} size={14} />
              </View>
              {review.text ? (
                <Text style={styles.text} numberOfLines={3}>
                  {review.text}
                </Text>
              ) : null}
            </Pressable>
          ))}
        </View>
      )}

      {lists.length > 0 && (
        <View style={styles.section}>
          <Text style={styles.sectionTitle}>{t.lists.publicLists}</Text>
          <ScrollView horizontal showsHorizontalScrollIndicator={false} contentContainerStyle={styles.photoRow}>
            {lists.map((list) => (
              <Pressable
                key={list.id}
                onPress={() => router.push({ pathname: '/list', params: { id: list.id } })}
                style={({ pressed }) => [styles.card, styles.listCard, pressed && { opacity: 0.7 }]}
                accessibilityRole="button"
              >
                <Text style={styles.rowTitle} numberOfLines={2}>
                  📚 {list.title}
                </Text>
                <Text style={styles.muted}>{t.lists.trailCount(list.trailCount)}</Text>
              </Pressable>
            ))}
          </ScrollView>
        </View>
      )}

      <View style={styles.section}>
        <Text style={styles.sectionTitle}>{t.profile.trails(total)}</Text>
        <Text style={styles.muted}>{t.profile.onlyPublic}</Text>
      </View>
    </View>
  );
}

function Total({ label, value }: { label: string; value: string }) {
  return (
    <View style={styles.total}>
      <Text style={styles.totalValue}>{value}</Text>
      <Text style={styles.totalLabel}>{label}</Text>
    </View>
  );
}

function TrailRow({ trail }: { trail: TrailSummary }) {
  return (
    <Pressable
      onPress={() => openTrail(trail.id)}
      style={({ pressed }) => [styles.card, styles.row, pressed && { opacity: 0.7 }]}
      accessibilityRole="button"
    >
      <Text style={styles.rowTitle} numberOfLines={2}>
        {trail.isPlanned ? '📝 ' : ''}
        {trail.title}
      </Text>
      <Text style={styles.muted}>
        <Text style={{ color: difficultyColor[trail.difficulty], fontWeight: '700' }}>
          {difficultyLabel[trail.difficulty]}
        </Text>
        {` · ${formatDistance(trail.distanceMeters)}`}
        {trail.hasElevation ? ` · ↑${Math.round(trail.elevationGainMeters)} m` : ''}
      </Text>
    </Pressable>
  );
}

const styles = themed(() => StyleSheet.create({
  container: { flex: 1, backgroundColor: colors.background },
  content: { paddingBottom: 24 },
  loading: { marginTop: 32 },
  center: { flex: 1, alignItems: 'center', justifyContent: 'center', gap: 12, padding: 24, backgroundColor: colors.background },
  header: { gap: 4 },
  card: { marginHorizontal: 12, marginTop: 12, padding: 14, borderRadius: 16, backgroundColor: colors.card, ...shadow(2) },
  identity: { flexDirection: 'row', alignItems: 'center', gap: 12 },
  avatar: {
    width: 52,
    height: 52,
    borderRadius: 26,
    backgroundColor: colors.primary,
    alignItems: 'center',
    justifyContent: 'center',
  },
  avatarText: { color: '#fff', fontSize: 22, fontWeight: '700' },
  flex: { flex: 1 },
  name: { fontSize: 20, fontWeight: '700', color: colors.text },
  totals: {
    flexDirection: 'row',
    marginTop: 14,
    paddingTop: 12,
    borderTopWidth: 1,
    borderTopColor: colors.border,
  },
  total: { flex: 1, alignItems: 'center' },
  totalValue: { fontSize: 17, fontWeight: '700', color: colors.text, fontVariant: ['tabular-nums'] },
  totalLabel: { fontSize: 12, color: colors.muted, marginTop: 2 },
  section: { marginHorizontal: 16, marginTop: 20, gap: 4 },
  sectionTitle: { fontSize: 17, fontWeight: '700', color: colors.text },
  photoRow: { gap: 8, paddingVertical: 6 },
  thumb: { width: 80, height: 80, borderRadius: 10, backgroundColor: colors.border },
  review: { marginHorizontal: 0, marginTop: 8, gap: 4 },
  listCard: { width: 170, marginHorizontal: 0, marginTop: 0, padding: 12, gap: 4 },
  reviewTop: { flexDirection: 'row', alignItems: 'center', gap: 8 },
  reviewTrail: { flex: 1, fontSize: 15, fontWeight: '700', color: colors.text },
  row: { gap: 4, marginTop: 8 },
  rowTitle: { fontSize: 16, fontWeight: '700', color: colors.text },
  text: { fontSize: 15, color: colors.text },
  muted: { fontSize: 13, color: colors.muted },
  padded: { marginHorizontal: 16, marginTop: 8 },
  link: { fontSize: 15, fontWeight: '700', color: colors.primaryDark },
}));
